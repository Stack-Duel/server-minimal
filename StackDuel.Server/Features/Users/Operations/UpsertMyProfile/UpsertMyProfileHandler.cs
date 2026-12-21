using Mediator;
using StackDuel.Kernel.Results;
using StackDuel.Server.Features.Users.Endpoints;

namespace StackDuel.Server.Features.Users.Operations.UpsertMyProfile;

public sealed class UpsertMyProfileHandler : ICommandHandler<UpsertMyProfileCommand, Result<MyUserProfile>>
{
    public ValueTask<Result<MyUserProfile>> Handle(UpsertMyProfileCommand command, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(command.Sub))
            return ValueTask.FromResult(
                Result<MyUserProfile>.Unauthorized("The validated access token has no sub claim.")
            );

        IReadOnlyDictionary<string, string[]> errors = UserProfileValidation.Validate(command.Profile);
        return ValueTask.FromResult(
            errors.Count > 0 ? Result<MyUserProfile>.Invalid(errors) : Result<MyUserProfile>.NotImplemented()
        );
    }
}

internal static class UserProfileValidation
{
    public static Dictionary<string, string[]> Validate(UpsertMyProfileRequest request)
    {
        Dictionary<string, string[]> errors = new(StringComparer.Ordinal);

        if (string.IsNullOrWhiteSpace(request.Username) || request.Username.Length > 20)
            errors[nameof(request.Username)] = ["Username is required and must be at most 20 characters."];
        else if (request.Username.Any(c => !char.IsLetterOrDigit(c) && c is not '_' and not '-'))
            errors[nameof(request.Username)] = ["Username can contain letters, digits, underscores, and hyphens."];

        if (request.Bio is { Length: > 500 })
            errors[nameof(request.Bio)] = ["Bio must be 500 characters or fewer."];

        if (request.ImageUrl is { Length: > 2048 })
            errors[nameof(request.ImageUrl)] = ["ImageUrl must be 2048 characters or fewer."];
        else if (
            request.ImageUrl is { Length: > 0 } imageUrl
            && (
                !Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            )
        )
            errors[nameof(request.ImageUrl)] = ["ImageUrl must be an absolute HTTP or HTTPS URL."];

        return errors;
    }
}
