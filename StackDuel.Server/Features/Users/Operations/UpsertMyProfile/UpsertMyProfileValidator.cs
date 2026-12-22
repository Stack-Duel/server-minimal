using FluentValidation;

namespace StackDuel.Server.Features.Users.Operations.UpsertMyProfile;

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
