using System.Data.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace StackDuel.Server.Platform.Http;

public sealed partial class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken
    )
    {
        // Minimal APIs throw BadHttpRequestException for unreadable bodies (malformed JSON, wrong types)
        // when RouteHandlerOptions.ThrowOnBadRequest is on, which is the default in Development.
        // These are client errors, so answer with their own status code rather than a 500.
        ProblemDetails problem = exception switch
        {
            BadHttpRequestException badRequest => ClientError(httpContext, badRequest),
            DbException { IsTransient: true } => DatabaseUnavailable(httpContext, exception),
            _ => ServerError(httpContext, exception),
        };

        httpContext.Response.StatusCode = problem.Status!.Value;

        await Results.Problem(problem).ExecuteAsync(httpContext);
        return true;
    }

    private ProblemDetails ClientError(HttpContext httpContext, BadHttpRequestException exception)
    {
        LogBadRequest(logger, exception.StatusCode, httpContext.Request.Path.Value ?? string.Empty, exception.Message);

        return new ProblemDetails
        {
            Status = exception.StatusCode,
            Title = "The request could not be read.",
            Type = $"https://httpstatuses.com/{exception.StatusCode}",
        };
    }

    private ProblemDetails DatabaseUnavailable(HttpContext httpContext, Exception exception)
    {
        LogDatabaseUnavailable(logger, exception, httpContext.Request.Path);

        return new ProblemDetails
        {
            Status = StatusCodes.Status503ServiceUnavailable,
            Title = "The service is temporarily unavailable.",
            Type = "https://httpstatuses.com/503",
        };
    }

    private ProblemDetails ServerError(HttpContext httpContext, Exception exception)
    {
        LogUnhandledException(logger, exception, httpContext.Request.Path);

        return new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Type = "https://httpstatuses.com/500",
        };
    }

    [Microsoft.Extensions.Logging.LoggerMessage(Level = LogLevel.Error, Message = "Unhandled API exception for {Path}")]
    private static partial void LogUnhandledException(
        ILogger<ApiExceptionHandler> logger,
        Exception exception,
        string path
    );

    [Microsoft.Extensions.Logging.LoggerMessage(Level = LogLevel.Error, Message = "Database unavailable for {Path}")]
    private static partial void LogDatabaseUnavailable(
        ILogger<ApiExceptionHandler> logger,
        Exception exception,
        string path
    );

    [Microsoft.Extensions.Logging.LoggerMessage(
        Level = LogLevel.Information,
        Message = "Rejected unreadable request ({StatusCode}) for {Path}: {Reason}"
    )]
    private static partial void LogBadRequest(
        ILogger<ApiExceptionHandler> logger,
        int statusCode,
        string path,
        string reason
    );
}
