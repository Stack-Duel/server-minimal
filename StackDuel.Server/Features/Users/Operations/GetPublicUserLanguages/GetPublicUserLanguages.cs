using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.GetPublicUserLanguages;

public sealed record GetPublicUserLanguagesQuery(string Username) : IQuery<Result<IReadOnlyList<LanguageSummary>>>;

internal sealed class GetPublicUserLanguagesHandler(UserLanguageRepository languages)
    : Mediator.IQueryHandler<GetPublicUserLanguagesQuery, Result<IReadOnlyList<LanguageSummary>>>
{
    public async ValueTask<Result<IReadOnlyList<LanguageSummary>>> Handle(
        GetPublicUserLanguagesQuery query,
        CancellationToken cancellationToken
    ) =>
        Result<IReadOnlyList<LanguageSummary>>.Success(
            await languages.FindPublicByUsernameAsync(query.Username, cancellationToken)
        );
}
