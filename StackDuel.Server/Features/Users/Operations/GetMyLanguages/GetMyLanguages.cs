using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.GetMyLanguages;

public sealed record GetMyLanguagesQuery(string Sub) : IQuery<Result<IReadOnlyList<LanguageSummary>>>;

internal sealed class GetMyLanguagesHandler(UserLanguageRepository languages)
    : Mediator.IQueryHandler<GetMyLanguagesQuery, Result<IReadOnlyList<LanguageSummary>>>
{
    public async ValueTask<Result<IReadOnlyList<LanguageSummary>>> Handle(
        GetMyLanguagesQuery query,
        CancellationToken cancellationToken
    ) => Result<IReadOnlyList<LanguageSummary>>.Success(await languages.FindBySubAsync(query.Sub, cancellationToken));
}
