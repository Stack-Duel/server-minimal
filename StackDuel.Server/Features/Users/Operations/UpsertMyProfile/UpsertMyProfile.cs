using Ardalis.Result;
using FluentValidation;
using Npgsql;
using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Domain.Entities;
using StackDuel.Server.Features.Users.Domain.Exceptions;
using StackDuel.Server.Features.Users.Domain.Factories;
using StackDuel.Server.Features.Users.Domain.ValueObjects;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.UpsertMyProfile;

public sealed record UpsertMyProfileCommand(string? Sub, UpsertMyProfileRequest Profile)
    : ICommand<Result<MyUserProfile>>;

internal sealed class UpsertMyProfileHandler(
    UserWriteRepository users,
    UserFactory factory,
    IUnitOfWork unitOfWork,
    IAdvisoryLockService advisoryLocks,
    IDomainEventDispatcher domainEvents
) : Mediator.ICommandHandler<UpsertMyProfileCommand, Result<MyUserProfile>>
{
    private const string UsernameUniqueIndex = "ux_users_username_lower";

    public async ValueTask<Result<MyUserProfile>> Handle(
        UpsertMyProfileCommand command,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(command.Sub))
            return Result<MyUserProfile>.Unauthorized();

        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        await advisoryLocks.AcquireLockAsync(
            ProfileWriteLock.Namespace,
            ProfileWriteLock.KeyFor(command.Sub),
            cancellationToken
        );

        User? user = await users.FindBySubAsync(command.Sub, cancellationToken);

        try
        {
            if (user is null)
            {
                user = factory.Create(new CreateUserParams(command.Profile.Username, command.Sub, null));
                ApplyDetails(user, command.Profile);
                await users.AddAsync(user, cancellationToken);
            }
            else
            {
                if (!string.Equals(user.Username.Value, command.Profile.Username, StringComparison.Ordinal))
                    user.ChangeUsername(new Username(command.Profile.Username));

                ApplyDetails(user, command.Profile);
                await users.UpdateAsync(user, cancellationToken);
            }
        }
        catch (UsernameCooldownException exception)
        {
            return Result<MyUserProfile>.Conflict(exception.Message);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return exception.ConstraintName == UsernameUniqueIndex
                ? Result<MyUserProfile>.Conflict("That username is already taken.")
                : Result<MyUserProfile>.Conflict("That profile conflicts with one that already exists.");
        }

        await domainEvents.DispatchAsync(user.PopDomainEvents(), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<MyUserProfile>.Success(MyUserProfile.From(user));
    }

    private static void ApplyDetails(User user, UpsertMyProfileRequest profile)
    {
        if (profile.Bio is not null)
            user.UpdateBio(string.IsNullOrWhiteSpace(profile.Bio) ? null : new Bio(profile.Bio));

        if (profile.ImageUrl is not null)
            user.UpdateImageUrl(string.IsNullOrWhiteSpace(profile.ImageUrl) ? null : new ImageUrl(profile.ImageUrl));
    }
}

internal sealed class UpsertMyProfileValidator : AbstractValidator<UpsertMyProfileCommand>
{
    private const int UsernameMaxLength = 20;
    private const int BioMaxLength = 500;
    private const int ImageUrlMaxLength = 2048;

    public UpsertMyProfileValidator()
    {
        RuleFor(command => command.Profile.Username)
            .NotEmpty()
            .MaximumLength(UsernameMaxLength)
            .Must(ContainOnlyUsernameCharacters)
            .WithMessage("Username can contain letters, digits, underscores, and hyphens.")
            .OverridePropertyName("Username");

        RuleFor(command => command.Profile.Bio).MaximumLength(BioMaxLength).OverridePropertyName("Bio");

        RuleFor(command => command.Profile.ImageUrl)
            .MaximumLength(ImageUrlMaxLength)
            .Must(BeAnAbsoluteHttpUrl)
            .WithMessage("ImageUrl must be an absolute HTTP or HTTPS URL.")
            .OverridePropertyName("ImageUrl");
    }

    private static bool ContainOnlyUsernameCharacters(string? username) =>
        string.IsNullOrEmpty(username)
        || username.All(character => char.IsLetterOrDigit(character) || character is '_' or '-');

    private static bool BeAnAbsoluteHttpUrl(string? imageUrl) =>
        string.IsNullOrWhiteSpace(imageUrl)
        || (
            Uri.TryCreate(imageUrl, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        );
}
