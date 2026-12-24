using Ardalis.Result;
using FluentValidation;
using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Domain.Entities;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.UpdateMyVisibility;

public sealed record UpdateMyVisibilityCommand(string? Sub, UpdateMyVisibilityRequest Visibility)
    : ICommand<Result<MyUserProfile>>;

internal sealed class UpdateMyVisibilityHandler(
    UserWriteRepository users,
    IUnitOfWork unitOfWork,
    IAdvisoryLockService advisoryLocks
) : Mediator.ICommandHandler<UpdateMyVisibilityCommand, Result<MyUserProfile>>
{
    public async ValueTask<Result<MyUserProfile>> Handle(
        UpdateMyVisibilityCommand command,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(command.Sub))
            return Result<MyUserProfile>.Unauthorized();

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        await advisoryLocks.AcquireLockAsync(
            ProfileWriteLock.Namespace,
            ProfileWriteLock.KeyFor(command.Sub),
            cancellationToken
        );

        var user = await users.FindBySubAsync(command.Sub, cancellationToken);

        if (user is null)
            return Result<MyUserProfile>.NotFound();

        user.SetPrivate(command.Visibility.IsPrivate!.Value);
        await users.UpdateAsync(user, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Result<MyUserProfile>.Success(
            new MyUserProfile(
                user.Username.Value,
                user.Bio?.Value,
                user.ImageUrl?.Value,
                user.IsPrivate,
                user.CreatedAt
            )
        );
    }
}

internal sealed class UpdateMyVisibilityValidator : AbstractValidator<UpdateMyVisibilityCommand>
{
    public UpdateMyVisibilityValidator()
    {
        RuleFor(command => command.Visibility.IsPrivate)
            .NotNull()
            .WithMessage("IsPrivate is required.")
            .OverridePropertyName("IsPrivate");
    }
}
