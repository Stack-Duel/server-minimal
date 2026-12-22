using Ardalis.Result;
using FluentValidation;
using FluentValidation.Results;
using Mediator;

namespace StackDuel.Server.Behaviors;

internal sealed class ValidationBehavior<TMessage, TValue>(IEnumerable<IValidator<TMessage>> validators)
    : IPipelineBehavior<TMessage, Result<TValue>>
    where TMessage : IMessage
{
    public async ValueTask<Result<TValue>> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, Result<TValue>> next,
        CancellationToken cancellationToken
    )
    {
        IValidator<TMessage>[] applicable = [.. validators];

        if (applicable.Length == 0)
            return await next(message, cancellationToken);

        ValidationResult[] results = await Task.WhenAll(
            applicable.Select(validator => validator.ValidateAsync(message, cancellationToken))
        );

        List<ValidationError> errors = [.. results.SelectMany(result => result.Errors).Select(ToValidationError)];

        return errors.Count == 0 ? await next(message, cancellationToken) : Result<TValue>.Invalid(errors);
    }

    private static ValidationError ToValidationError(ValidationFailure failure) =>
        new(failure.PropertyName, failure.ErrorMessage);
}
