using System.Data.Common;
using Dapper;
using StackDuel.Server.Features.Users.Domain.ValueObjects;

namespace StackDuel.Server.Features.Users.Persistence;

internal sealed class UsernameHandler : DbValueHandler<Username>
{
    protected override Username Parse(object? value) => new((string)value!);

    protected override void SetValueCore(DbParameter parameter, Username value) => parameter.Value = value.Value;
}

internal sealed class BioHandler : DbValueHandler<Bio>
{
    protected override Bio Parse(object? value) => new((string)value!);

    protected override void SetValueCore(DbParameter parameter, Bio value) => parameter.Value = value.Value;
}

internal sealed class ImageUrlHandler : DbValueHandler<ImageUrl>
{
    protected override ImageUrl Parse(object? value) => new((string)value!);

    protected override void SetValueCore(DbParameter parameter, ImageUrl value) => parameter.Value = value.Value;
}
