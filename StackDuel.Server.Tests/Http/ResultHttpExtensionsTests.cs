using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using StackDuel.Kernel.Results;
using StackDuel.Server.Http;

namespace StackDuel.Server.Tests.Http;

public sealed class ResultHttpExtensionsTests
{
    [Fact]
    public async Task Success_MapsToOkWithTheResultValue()
    {
        (var context, var body, var services) = HttpContextForResult();
        using (services)
        using (body)
        {
            await Result<string>.Success("value").ToHttpResult().ExecuteAsync(context);

            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
            Assert.StartsWith("application/json", context.Response.ContentType);
            body.Position = 0;
            Assert.Equal(
                "\"value\"",
                await new StreamReader(body).ReadToEndAsync(TestContext.Current.CancellationToken)
            );
        }
    }

    [Fact]
    public async Task Invalid_MapsToValidationProblemDetails()
    {
        (var context, var body, var services) = HttpContextForResult();
        using (services)
        using (body)
        {
            var result = Result<string>.Invalid(
                new Dictionary<string, string[]> { ["username"] = ["Username is invalid."] }
            );

            await result.ToHttpResult().ExecuteAsync(context);

            Assert.Equal(StatusCodes.Status400BadRequest, context.Response.StatusCode);
            Assert.StartsWith("application/problem+json", context.Response.ContentType);
            body.Position = 0;
            using var json = await JsonDocument.ParseAsync(
                body,
                cancellationToken: TestContext.Current.CancellationToken
            );
            Assert.True(json.RootElement.TryGetProperty("errors", out var errors));
            Assert.True(errors.TryGetProperty("username", out _));
        }
    }

    [Theory]
    [InlineData(ResultStatus.NotFound, StatusCodes.Status404NotFound)]
    [InlineData(ResultStatus.Unauthorized, StatusCodes.Status401Unauthorized)]
    [InlineData(ResultStatus.Forbidden, StatusCodes.Status403Forbidden)]
    [InlineData(ResultStatus.Conflict, StatusCodes.Status409Conflict)]
    [InlineData(ResultStatus.NotImplemented, StatusCodes.Status501NotImplemented)]
    [InlineData(ResultStatus.Failure, StatusCodes.Status500InternalServerError)]
    public async Task Failure_MapsToProblemDetails(ResultStatus status, int expectedStatusCode)
    {
        (var context, var body, var services) = HttpContextForResult();
        using (services)
        using (body)
        {
            var result = FailureFor(status);

            await result.ToHttpResult().ExecuteAsync(context);

            Assert.Equal(expectedStatusCode, context.Response.StatusCode);
            Assert.StartsWith("application/problem+json", context.Response.ContentType);
        }
    }

    private static (DefaultHttpContext Context, MemoryStream Body, ServiceProvider Services) HttpContextForResult()
    {
        ServiceCollection collection = new();
        collection.AddLogging();
        collection.AddProblemDetails();
        collection.ConfigureHttpJsonOptions(static options =>
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default)
        );

        var services = collection.BuildServiceProvider();
        MemoryStream body = new();
        DefaultHttpContext context = new() { RequestServices = services };
        context.Response.Body = body;
        return (context, body, services);
    }

    private static Result<string> FailureFor(ResultStatus status)
    {
        return status switch
        {
            ResultStatus.NotFound => Result<string>.NotFound(),
            ResultStatus.Unauthorized => Result<string>.Unauthorized(),
            ResultStatus.Forbidden => Result<string>.Forbidden(),
            ResultStatus.Conflict => Result<string>.Conflict("Conflict."),
            ResultStatus.NotImplemented => Result<string>.NotImplemented(),
            ResultStatus.Failure => Result<string>.Failure(),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
        };
    }
}
