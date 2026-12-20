namespace StackDuel.Kernel.Results;

public sealed record Result<T>
{
    private Result(
        ResultStatus status,
        T? value,
        string? message,
        IReadOnlyDictionary<string, string[]>? validationErrors
    )
    {
        Status = status;
        Value = value;
        Message = message;
        ValidationErrors = validationErrors ?? EmptyErrors;
    }

    private static IReadOnlyDictionary<string, string[]> EmptyErrors { get; } =
        new Dictionary<string, string[]>();

    public ResultStatus Status { get; }

    public T? Value { get; }

    public string? Message { get; }

    public IReadOnlyDictionary<string, string[]> ValidationErrors { get; }

    public bool IsSuccess => Status is ResultStatus.Success;

    public static Result<T> Success(T value) => new(ResultStatus.Success, value, null, null);

    public static Result<T> Invalid(IReadOnlyDictionary<string, string[]> errors) =>
        new(ResultStatus.Invalid, default, "Request validation failed.", errors);

    public static Result<T> NotFound(string message = "Resource not found.") =>
        new(ResultStatus.NotFound, default, message, null);

    public static Result<T> Unauthorized(string message = "Authentication is required.") =>
        new(ResultStatus.Unauthorized, default, message, null);

    public static Result<T> Forbidden(string message = "Access is forbidden.") =>
        new(ResultStatus.Forbidden, default, message, null);

    public static Result<T> Conflict(string message) => new(ResultStatus.Conflict, default, message, null);

    public static Result<T> NotImplemented(string message = "This operation is not implemented yet.") =>
        new(ResultStatus.NotImplemented, default, message, null);

    public static Result<T> Failure(string message = "The operation failed.") =>
        new(ResultStatus.Failure, default, message, null);
}
