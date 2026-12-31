using System.Text.Json;
using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Domain.Enums;
using StackDuel.Server.Features.Problems.Persistence;
using StackDuel.Server.Features.Problems.ProvidedCode;

namespace StackDuel.Server.Features.Problems.Operations.GetProblemSetup;

public sealed record GetProblemSetupQuery(string Slug, Guid SetupId) : IQuery<Result<ProblemSetupDetail>>;

internal sealed class GetProblemSetupHandler(ProblemSetupReadRepository setups)
    : Mediator.IQueryHandler<GetProblemSetupQuery, Result<ProblemSetupDetail>>
{
    public async ValueTask<Result<ProblemSetupDetail>> Handle(
        GetProblemSetupQuery query,
        CancellationToken cancellationToken
    )
    {
        ProblemSetupRow? setup = await setups.FindAsync(query.Slug, query.SetupId, cancellationToken);

        if (setup is null)
            return Result<ProblemSetupDetail>.NotFound();

        var testCases = await setups.GetSampleTestCasesAsync(setup.Id, cancellationToken);
        CodeSignature? signature = await GetSignatureAsync(setup, cancellationToken);

        return Result<ProblemSetupDetail>.Success(
            new ProblemSetupDetail(
                setup.Id,
                setup.Language,
                setup.LanguageVersion,
                setup.VersionNumber,
                setup.StarterCode,
                Enum.Parse<TestType>(setup.TestType, ignoreCase: true),
                setup.EntryPoint,
                signature,
                ProvidedCodeWriter.Write(setup.Language, signature?.Types ?? []),
                [
                    .. testCases.Select(testCase => new SampleTestCase(
                        testCase.Name,
                        JsonElement.Parse(testCase.Input),
                        JsonElement.Parse(testCase.ExpectedOutput)
                    )),
                ]
            )
        );
    }

    private async Task<CodeSignature?> GetSignatureAsync(ProblemSetupRow setup, CancellationToken cancellationToken)
    {
        if (setup is not { CodeSignatureId: { } signatureId, Signature: { } json })
            return null;

        var types = await setups.GetCustomTypesAsync(signatureId, cancellationToken);
        var stored = JsonSerializer.Deserialize(json, SignatureJsonContext.Default.StoredCodeSignature)!;

        return new CodeSignature(
            [
                .. types.Select(type => new CustomType(
                    type.Name,
                    Enum.Parse<ValueEncoding>(type.Encoding),
                    JsonSerializer.Deserialize(type.Fields, SignatureJsonContext.Default.IReadOnlyListTypedName)!,
                    JsonSerializer.Deserialize(type.Methods, SignatureJsonContext.Default.IReadOnlyListMethodSignature)!
                )),
            ],
            stored.Parameters,
            stored.ReturnType,
            stored.Methods
        );
    }
}
