using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.GetMyLanguages;

public sealed record GetMyLanguagesQuery(string Sub) : IQuery<Result<IReadOnlyList<Language>>>;

internal sealed class GetMyLanguagesHandler(UserLanguageRepository languages)
    : Mediator.IQueryHandler<GetMyLanguagesQuery, Result<IReadOnlyList<Language>>>
{
    public async ValueTask<Result<IReadOnlyList<Language>>> Handle(
        GetMyLanguagesQuery query,
        CancellationToken cancellationToken
    ) => Result<IReadOnlyList<Language>>.Success(await languages.FindBySubAsync(query.Sub, cancellationToken));
}
