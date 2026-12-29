using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Languages.Persistence;

namespace StackDuel.Server.Features.Languages.Operations.GetLanguages;

public sealed record GetLanguagesQuery : IQuery<Result<IReadOnlyList<LanguageDetail>>>;

internal sealed class GetLanguagesHandler(LanguageReadRepository languages)
    : Mediator.IQueryHandler<GetLanguagesQuery, Result<IReadOnlyList<LanguageDetail>>>
{
    public async ValueTask<Result<IReadOnlyList<LanguageDetail>>> Handle(
        GetLanguagesQuery query,
        CancellationToken cancellationToken
    ) => Result<IReadOnlyList<LanguageDetail>>.Success(await languages.GetAllAsync(cancellationToken));
}
