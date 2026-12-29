using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.GetPublicUserLanguages;

public sealed record GetPublicUserLanguagesQuery(string Username) : IQuery<Result<IReadOnlyList<Language>>>;

internal sealed class GetPublicUserLanguagesHandler(UserLanguageRepository languages)
    : Mediator.IQueryHandler<GetPublicUserLanguagesQuery, Result<IReadOnlyList<Language>>>
{
    public async ValueTask<Result<IReadOnlyList<Language>>> Handle(
        GetPublicUserLanguagesQuery query,
        CancellationToken cancellationToken
    ) =>
        Result<IReadOnlyList<Language>>.Success(
            await languages.FindPublicByUsernameAsync(query.Username, cancellationToken)
        );
}
