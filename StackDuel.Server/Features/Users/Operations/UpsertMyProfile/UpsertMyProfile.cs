using System.Security.Cryptography;
using System.Text;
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
    IAdvisoryLockService advisoryLocks
) : Mediator.ICommandHandler<UpsertMyProfileCommand, Result<MyUserProfile>>
{
    private const string UpsertLockNamespace = "user-profile-upsert";
    private const string UsernameUniqueIndex = "ux_users_username_lower";

    public async ValueTask<Result<MyUserProfile>> Handle(
        UpsertMyProfileCommand command,
        CancellationToken cancellationToken
    )
    {
        if (string.IsNullOrWhiteSpace(command.Sub))
            return Result<MyUserProfile>.Unauthorized();

        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        await advisoryLocks.AcquireLockAsync(UpsertLockNamespace, LockKeyFor(command.Sub), cancellationToken);

        User? user = await users.FindBySubAsync(command.Sub, cancellationToken);

        try
        {
            if (user is null)
            {
                user = factory.Create(
                    new CreateUserParams(command.Profile.Username, command.Sub, command.Profile.ImageUrl)
                );
                user.UpdateBio(command.Profile.Bio is null ? null : new Bio(command.Profile.Bio));
                await users.AddAsync(user, cancellationToken);
            }
            else
            {
                if (!string.Equals(user.Username.Value, command.Profile.Username, StringComparison.Ordinal))
                    user.ChangeUsername(new Username(command.Profile.Username));

                user.UpdateBio(command.Profile.Bio is null ? null : new Bio(command.Profile.Bio));
                user.UpdateImageUrl(command.Profile.ImageUrl is null ? null : new ImageUrl(command.Profile.ImageUrl));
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

    private static Guid LockKeyFor(string sub) => new(SHA256.HashData(Encoding.UTF8.GetBytes(sub)).AsSpan(0, 16));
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
        string.IsNullOrEmpty(imageUrl)
        || (
            Uri.TryCreate(imageUrl, UriKind.Absolute, out Uri? uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        );
}
