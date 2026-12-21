using StackDuel.Kernel.Results;

namespace StackDuel.Server.Http;

public static class ResultHttpExtensions
{
    public static IResult ToHttpResult<T>(this Result<T> result) =>
        result.Status switch
        {
            ResultStatus.Success when result.Value is not null => Results.Ok(result.Value),
            ResultStatus.Invalid => Results.ValidationProblem(result.ValidationErrors),
            ResultStatus.NotFound => Results.Problem(statusCode: StatusCodes.Status404NotFound, title: result.Message),
            ResultStatus.Unauthorized => Results.Problem(
                statusCode: StatusCodes.Status401Unauthorized,
                title: result.Message
            ),
            ResultStatus.Forbidden => Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: result.Message
            ),
            ResultStatus.Conflict => Results.Problem(statusCode: StatusCodes.Status409Conflict, title: result.Message),
            ResultStatus.NotImplemented => Results.Problem(
                statusCode: StatusCodes.Status501NotImplemented,
                title: result.Message
            ),
            _ => Results.Problem(statusCode: StatusCodes.Status500InternalServerError, title: "The operation failed."),
        };
}
