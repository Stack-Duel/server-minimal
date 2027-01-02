using Ardalis.Result;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.GetMyPermissions;

public sealed record GetMyPermissionsQuery(string Sub) : IQuery<Result<IReadOnlyList<string>>>;

internal sealed class GetMyPermissionsHandler(PermissionRepository permissions)
    : Mediator.IQueryHandler<GetMyPermissionsQuery, Result<IReadOnlyList<string>>>
{
    public async ValueTask<Result<IReadOnlyList<string>>> Handle(
        GetMyPermissionsQuery query,
        CancellationToken cancellationToken
    ) => Result<IReadOnlyList<string>>.Success(await permissions.GetAsync(query.Sub, cancellationToken));
}
