using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace StackDuel.Server.Features.Execution.Engines.Judge0;

internal sealed class Judge0Engine(IHttpClientFactory clients, IConfiguration configuration) : IExecutionEngine
{
    public const string EngineName = "judge0";

    private const int BatchSize = 20;
    private const int ErrorBodyMaxLength = 500;
    private const double WallTimeFactor = 2;
    private const string ResultFields = "token,stdout,stderr,compile_output,message,time,memory,status";

    private readonly Judge0Options _options = Judge0Options.FromConfiguration(configuration);

    public string Name => EngineName;

    public bool IsConfigured => _options.BaseUrl is not null;

    public async Task<IReadOnlyList<string>> SubmitAsync(
        IReadOnlyList<EngineRun> runs,
        CancellationToken cancellationToken
    )
    {
        List<string> tokens = [];

        foreach (EngineRun[] batch in runs.Chunk(BatchSize))
        {
            using var content = JsonContent.Create(
                new Judge0Batch([.. batch.Select(ToSubmission)]),
                Judge0JsonContext.Default.Judge0Batch
            );
            using HttpRequestMessage request = new(HttpMethod.Post, "submissions/batch?base64_encoded=true")
            {
                Content = content,
            };

            var created = await SendAsync(request, Judge0JsonContext.Default.ListJudge0Token, cancellationToken);

            if (created.Count != batch.Length || created.Any(item => string.IsNullOrEmpty(item.Token)))
                throw new EngineException("Judge0 refused at least one run in the batch.", isTransient: false);

            tokens.AddRange(created.Select(item => item.Token!));
        }

        return tokens;
    }

    public async Task<IReadOnlyList<EngineRunResult>> GetResultsAsync(
        IReadOnlyList<string> tokens,
        CancellationToken cancellationToken
    )
    {
        List<EngineRunResult> results = [];

        foreach (string[] batch in tokens.Chunk(BatchSize))
        {
            string joined = Uri.EscapeDataString(string.Join(',', batch));
            using HttpRequestMessage request = new(
                HttpMethod.Get,
                $"submissions/batch?tokens={joined}&base64_encoded=true&fields={ResultFields}"
            );

            var found = await SendAsync(request, Judge0JsonContext.Default.Judge0Results, cancellationToken);
            Dictionary<string, Judge0Result> byToken = (found.Submissions ?? [])
                .OfType<Judge0Result>()
                .Where(result => result.Token is not null)
                .ToDictionary(result => result.Token!, StringComparer.Ordinal);

            results.AddRange(batch.Select(token => ToResult(token, byToken.GetValueOrDefault(token))));
        }

        return results;
    }

    private async Task<T> SendAsync<T>(
        HttpRequestMessage request,
        JsonTypeInfo<T> type,
        CancellationToken cancellationToken
    )
    {
        if (_options.BaseUrl is null)
            throw new EngineException("Judge0 is not configured.", isTransient: false);

        request.RequestUri = new Uri(_options.BaseUrl, request.RequestUri!);
        AddKey(request);

        try
        {
            using HttpClient client = clients.CreateClient(EngineName);
            using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(cancellationToken);
                throw new EngineException(
                    $"Judge0 returned {(int)response.StatusCode}: {body[..Math.Min(body.Length, ErrorBodyMaxLength)]}",
                    IsTransient(response.StatusCode)
                );
            }

            return await response.Content.ReadFromJsonAsync(type, cancellationToken)
                ?? throw new EngineException("Judge0 returned an empty response.", isTransient: true);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException)
        {
            throw new EngineException($"Judge0 could not be read: {exception.Message}", isTransient: true, exception);
        }
    }

    private void AddKey(HttpRequestMessage request)
    {
        if (_options.ApiKey is null)
            return;

        if (_options.RapidApiHost is null)
        {
            request.Headers.Add("X-Auth-Token", _options.ApiKey);
            return;
        }

        request.Headers.Add("X-RapidAPI-Key", _options.ApiKey);
        request.Headers.Add("X-RapidAPI-Host", _options.RapidApiHost);
    }

    private static bool IsTransient(HttpStatusCode status) =>
        status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests || (int)status >= 500;

    private static Judge0Submission ToSubmission(EngineRun run)
    {
        if (!int.TryParse(run.Runtime, NumberStyles.None, CultureInfo.InvariantCulture, out int languageId))
            throw new EngineException($"'{run.Runtime}' is not a Judge0 language id.", isTransient: false);

        double seconds = run.CpuTimeLimitMs / 1000d;

        return new Judge0Submission(
            languageId,
            Encode(run.SourceCode),
            Encode(run.Input),
            seconds,
            seconds * WallTimeFactor,
            run.MemoryLimitKb
        );
    }

    private static EngineRunResult ToResult(string token, Judge0Result? result)
    {
        if (result is null)
            return new EngineRunResult(
                token,
                EngineRunStatus.EngineError,
                null,
                "Judge0 no longer has this run.",
                null,
                null,
                null
            );

        string? stderr = Decode(result.Stderr);

        return new EngineRunResult(
            token,
            ToStatus(result.Status?.Id),
            Decode(result.Stdout),
            string.IsNullOrEmpty(stderr) ? Decode(result.Message) : stderr,
            Decode(result.CompileOutput),
            double.TryParse(result.Time, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds)
                ? (int)Math.Round(seconds * 1000)
                : null,
            (int?)result.Memory
        );
    }

    private static EngineRunStatus ToStatus(int? id) =>
        id switch
        {
            1 or 2 => EngineRunStatus.Pending,
            3 or 4 => EngineRunStatus.Finished,
            5 => EngineRunStatus.TimeLimitExceeded,
            6 => EngineRunStatus.CompileError,
            >= 7 and <= 12 => EngineRunStatus.RuntimeError,
            _ => EngineRunStatus.EngineError,
        };

    private static string Encode(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));

    private static string? Decode(string? value)
    {
        if (value is null)
            return null;

        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value));
        }
        catch (FormatException)
        {
            return value;
        }
    }
}
