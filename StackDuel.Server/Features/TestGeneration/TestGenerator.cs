using System.Text.Json;
using System.Text.Json.Nodes;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Execution.Programs;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Generation;

namespace StackDuel.Server.Features.TestGeneration;

internal sealed class TestGenerator(IExecutionEngine engine, TestGenerationSource source)
{
    private const int MaxRounds = 5;
    private const int MaxRejectedPercent = 80;
    private const int MaxInputsPerRun = 100;
    private const int MaxReferenceInputsPerRun = 20;
    private const int MaxTextPerRun = 50_000;

    private readonly bool _isStdio = source.Inputs.TestType == TestType.Stdio;

    public async Task<IReadOnlyList<GeneratedTest>> GenerateAsync(
        long seed,
        int count,
        CancellationToken cancellationToken
    )
    {
        await CheckWrittenTestsAsync(cancellationToken);

        string[] inputs = await GenerateInputsAsync(seed, count, cancellationToken);
        string[] outputs = await RunReferenceAsync(inputs, cancellationToken);

        return [.. inputs.Zip(outputs, (input, output) => new GeneratedTest(input, output))];
    }

    private async Task CheckWrittenTestsAsync(CancellationToken cancellationToken)
    {
        if (source.WrittenTests.Count == 0)
            throw new TestGenerationException("Add at least one test to check the reference solution with.");

        if (!_isStdio)
        {
            JsonElement[] inputs = [.. source.WrittenTests.Select(test => JsonElement.Parse(test.Input))];

            foreach ((WrittenTest test, JsonElement input) in source.WrittenTests.Zip(inputs))
            {
                if (ConstraintChecker.FindProblem(source.Inputs, input) is { } problem)
                    throw new TestGenerationException($"The input of the test '{test.Name}' is not allowed. {problem}");
            }

            bool[] allowed = await CheckAsync(inputs, cancellationToken);
            int refused = Array.IndexOf(allowed, false);

            if (refused >= 0)
            {
                throw new TestGenerationException(
                    $"The input check refused the test '{source.WrittenTests[refused].Name}'."
                );
            }
        }

        string[] outputs = await RunReferenceAsync(
            [.. source.WrittenTests.Select(test => test.Input)],
            cancellationToken
        );

        foreach ((WrittenTest test, string output) in source.WrittenTests.Zip(outputs))
        {
            string? actual = _isStdio ? JsonElement.Parse(output).GetString() : output;

            if (!OutputComparer.Matches(source.Inputs.TestType, test.ExpectedOutput, actual))
            {
                throw new TestGenerationException(
                    $"The reference solution returned {output} for the test '{test.Name}', "
                        + $"which expects {test.ExpectedOutput}."
                );
            }
        }
    }

    private async Task<string[]> GenerateInputsAsync(long seed, int count, CancellationToken cancellationToken)
    {
        List<string> accepted = [];
        HashSet<string> seen = new(
            source.WrittenTests.Select(test => JsonNode.Parse(test.Input)!.ToJsonString()),
            StringComparer.Ordinal
        );
        int tried = 0;
        int refused = 0;

        for (int round = 0; round < MaxRounds && accepted.Count < count; round++)
        {
            int first = round * count;
            JsonElement[] values = await AdjustAsync(
                [
                    .. Enumerable
                        .Range(first, count)
                        .Select(index =>
                            JsonElement.Parse(InputGenerator.GenerateValues(source.Inputs, seed, index).ToJsonString())
                        ),
                ],
                seed,
                first,
                cancellationToken
            );
            bool[] allowed = await CheckAsync(values, cancellationToken);
            tried += values.Length;
            refused += allowed.Count(isAllowed => !isAllowed);

            foreach ((JsonElement value, bool isAllowed) in values.Zip(allowed))
            {
                if (!isAllowed || accepted.Count == count)
                    continue;

                string input = InputGenerator
                    .ToInput(source.Inputs, JsonNode.Parse(value.GetRawText())!)
                    .ToJsonString();

                if (seen.Add(input))
                    accepted.Add(input);
            }
        }

        if (accepted.Count < count && refused * 100 > tried * MaxRejectedPercent)
        {
            throw new TestGenerationException(
                $"The input check refused {refused} of {tried} inputs. Add or change the generator so that more fit."
            );
        }

        return [.. accepted];
    }

    private async Task<JsonElement[]> AdjustAsync(
        JsonElement[] inputs,
        long seed,
        long first,
        CancellationToken cancellationToken
    )
    {
        if (source.Generator is not { } generator)
            return inputs;

        JsonElement[] made = await RunScriptAsync(generator, inputs, seed, first, isGenerator: true, cancellationToken);

        foreach (JsonElement input in made)
        {
            if (ConstraintChecker.FindProblem(source.Inputs, input) is { } problem)
                throw new TestGenerationException($"The generator made an input that is not allowed. {problem}");
        }

        return made;
    }

    private async Task<bool[]> CheckAsync(JsonElement[] inputs, CancellationToken cancellationToken)
    {
        if (source.Check is not { } check)
            return [.. inputs.Select(_ => true)];

        var answers = await RunScriptAsync(check, inputs, 0, 0, isGenerator: false, cancellationToken);

        return [.. answers.Select(answer => answer.GetBoolean())];
    }

    private async Task<JsonElement[]> RunScriptAsync(
        InputScript script,
        JsonElement[] inputs,
        long seed,
        long first,
        bool isGenerator,
        CancellationToken cancellationToken
    )
    {
        string marker = NewMarker();
        string program = InputScriptProgram.Write(
            script.Language,
            new InputScriptPlan(
                script.SourceCode,
                marker,
                isGenerator,
                source.Inputs.TestType == TestType.Class,
                $"{seed}"
            )
        );
        InputScriptCase[][] groups =
        [
            .. Group(
                inputs.Select(
                    (input, index) => new InputScriptCase(InputScriptProgram.StreamOffset + first + index, input)
                ),
                item => item.Input.GetRawText().Length,
                MaxInputsPerRun
            ),
        ];
        EngineRun[] runs =
        [
            .. groups.Select(group => new EngineRun(
                script.EngineRuntime,
                program,
                JsonSerializer.Serialize(group, InputScriptJsonContext.Default.InputScriptCaseArray),
                script.CpuTimeLimitMs,
                script.MemoryLimitKb
            )),
        ];
        string name = isGenerator ? "generator" : "input check";
        var results = await EngineRunner.RunAsync(engine, isGenerator ? [.. runs, .. runs] : runs, cancellationToken);
        string[] outputs = [.. results.Select(result => Output(result, marker, name))];

        if (isGenerator && !outputs.Take(runs.Length).SequenceEqual(outputs.Skip(runs.Length)))
        {
            throw new TestGenerationException(
                "The generator made different inputs for the same seed. Use only the random values it is given."
            );
        }

        return [.. outputs.Take(runs.Length).SelectMany(output => Items(output, name))];
    }

    private async Task<string[]> RunReferenceAsync(string[] inputs, CancellationToken cancellationToken)
    {
        if (inputs.Length == 0)
            return [];

        ProgramSource setup = source.Setup.Program;
        bool isBatch = setup is { Language: "python", TestType: not TestType.Stdio };
        string marker = NewMarker();
        string program = isBatch
            ? ScriptProgram.WritePythonBatch(setup, source.ReferenceCode, marker)
            : ProgramWriter.Write(setup, source.ReferenceCode, marker);
        string[] texts =
            isBatch
                ?
                [
                    .. Group(inputs, input => input.Length, MaxReferenceInputsPerRun)
                        .Select(group => $"[{string.Join(',', group)}]"),
                ]
            : _isStdio ? [.. inputs.Select(input => JsonElement.Parse(input).GetString()!)]
            : inputs;

        var results = await EngineRunner.RunAsync(
            engine,
            [
                .. texts.Select(text => new EngineRun(
                    source.Setup.EngineRuntime,
                    program,
                    text,
                    source.Setup.CpuTimeLimitMs,
                    source.Setup.MemoryLimitKb
                )),
            ],
            cancellationToken
        );
        const string name = "reference solution";
        string[] outputs = [.. results.Select(result => Output(result, _isStdio ? null : marker, name))];

        if (_isStdio)
            return [.. outputs.Select(output => JsonValue.Create(output).ToJsonString())];

        return isBatch
            ? [.. outputs.SelectMany(output => Items(output, name)).Select(item => item.GetRawText())]
            : [.. outputs.Select(output => Parse(output, name).GetRawText())];
    }

    private static string Output(EngineRunResult run, string? marker, string name)
    {
        (string? result, _) = ProgramOutput.Split(run.Stdout, marker);

        return run.Status switch
        {
            EngineRunStatus.Finished when result is not null || marker is null => result ?? "",
            EngineRunStatus.Finished => throw new TestGenerationException(
                $"The {name} ended before returning a result."
            ),
            EngineRunStatus.TimeLimitExceeded => throw new TestGenerationException($"The {name} took too long."),
            EngineRunStatus.CompileError => throw new TestGenerationException(
                $"The {name} did not compile: {ProgramOutput.Log(run.CompileOutput)}"
            ),
            _ => throw new TestGenerationException($"The {name} failed: {ProgramOutput.Log(run.Stderr)}"),
        };
    }

    private static JsonElement.ArrayEnumerator Items(string output, string name) =>
        Parse(output, name).EnumerateArray();

    private static JsonElement Parse(string output, string name)
    {
        try
        {
            return JsonElement.Parse(output);
        }
        catch (JsonException)
        {
            throw new TestGenerationException($"The {name} returned more than can be stored, or a value like NaN.");
        }
    }

    private static IEnumerable<T[]> Group<T>(IEnumerable<T> items, Func<T, int> size, int maxCount)
    {
        List<T> group = [];
        int total = 0;

        foreach (T item in items)
        {
            if (group.Count == maxCount || (group.Count > 0 && total + size(item) > MaxTextPerRun))
            {
                yield return [.. group];
                group.Clear();
                total = 0;
            }

            group.Add(item);
            total += size(item);
        }

        if (group.Count > 0)
            yield return [.. group];
    }

    private static string NewMarker() => $"result-{Guid.NewGuid():N}:";
}
