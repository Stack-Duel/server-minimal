using Ardalis.Result;
using FluentValidation;
using StackDuel.Kernel.Domain;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Persistence;

namespace StackDuel.Server.Features.Users.Operations.UpdateMyLanguages;

public sealed record UpdateMyLanguagesCommand(string Sub, UpdateMyLanguagesRequest Request)
    : ICommand<Result<IReadOnlyList<LanguageSummary>>>;

internal sealed class UpdateMyLanguagesHandler(
    UserWriteRepository users,
    UserLanguageRepository languages,
    IUnitOfWork unitOfWork,
    IAdvisoryLockService advisoryLocks
) : Mediator.ICommandHandler<UpdateMyLanguagesCommand, Result<IReadOnlyList<LanguageSummary>>>
{
    public async ValueTask<Result<IReadOnlyList<LanguageSummary>>> Handle(
        UpdateMyLanguagesCommand command,
        CancellationToken cancellationToken
    )
    {
        string[] slugs = [.. command.Request.Languages!];

        await using ITransactionScope transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        await advisoryLocks.AcquireLockAsync(
            ProfileWriteLock.Namespace,
            ProfileWriteLock.KeyFor(command.Sub),
            cancellationToken
        );

        var user = await users.FindBySubAsync(command.Sub, cancellationToken);

        if (user is null)
            return Result<IReadOnlyList<LanguageSummary>>.NotFound();

        int saved = await languages.ReplaceAsync(user.Id, slugs, cancellationToken);

        if (saved != slugs.Length)
        {
            return Result<IReadOnlyList<LanguageSummary>>.Invalid(
                new ValidationError("Languages", "One or more languages are not supported.")
            );
        }

        user.CompleteSetup();
        await users.UpdateAsync(user, cancellationToken);

        var ordered = await languages.FindBySubAsync(command.Sub, cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<IReadOnlyList<LanguageSummary>>.Success(ordered);
    }
}

internal sealed class UpdateMyLanguagesValidator : AbstractValidator<UpdateMyLanguagesCommand>
{
    private const int MaxLanguages = 50;

    public UpdateMyLanguagesValidator()
    {
        RuleFor(command => command.Request.Languages)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(languages => languages!.Count <= MaxLanguages)
            .WithMessage($"No more than {MaxLanguages} languages can be saved.")
            .Must(languages => languages!.Distinct(StringComparer.Ordinal).Count() == languages!.Count)
            .WithMessage("Each language can only be listed once.")
            .OverridePropertyName("Languages");
    }
}
