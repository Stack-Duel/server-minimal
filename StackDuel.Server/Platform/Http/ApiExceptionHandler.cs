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
        LogUnhandledException(logger, exception, httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        ProblemDetails problem = new()
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "An unexpected error occurred.",
            Type = "https://httpstatuses.com/500",
        };

        await Results.Problem(problem).ExecuteAsync(httpContext);
        return true;
    }

    [Microsoft.Extensions.Logging.LoggerMessage(Level = LogLevel.Error, Message = "Unhandled API exception for {Path}")]
    private static partial void LogUnhandledException(
        ILogger<ApiExceptionHandler> logger,
        Exception exception,
        string path
    );
}
