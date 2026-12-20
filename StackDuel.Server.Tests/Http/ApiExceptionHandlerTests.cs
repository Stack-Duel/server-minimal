using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using StackDuel.Server.Http;
using StackDuel.TestCommon.AutoFixture;

namespace StackDuel.Server.Tests.Http;

public sealed class ApiExceptionHandlerTests
{
    [Fact]
    public async Task TryHandleAsync_ReturnsGenericProblemDetailsWithoutLeakingException()
    {
        var sutProvider = new SutProvider<ApiExceptionHandler>().Create();
        ServiceCollection serviceCollection = new();
        serviceCollection.AddLogging();
        serviceCollection.AddProblemDetails();
        serviceCollection.ConfigureHttpJsonOptions(static options =>
            options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default)
        );
        using var services = serviceCollection.BuildServiceProvider();
        using MemoryStream responseBody = new();
        DefaultHttpContext context = new()
        {
            RequestServices = services,
        };
        context.Response.Body = responseBody;
        context.Request.Path = "/test";

        bool handled = await sutProvider.Sut.TryHandleAsync(
            context,
            new InvalidOperationException("sensitive internal detail"),
            TestContext.Current.CancellationToken
        );

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        responseBody.Position = 0;
        using var problem = await JsonDocument.ParseAsync(
            responseBody,
            cancellationToken: TestContext.Current.CancellationToken
        );
        Assert.Equal("An unexpected error occurred.", problem.RootElement.GetProperty("title").GetString());
        Assert.DoesNotContain("sensitive internal detail", problem.RootElement.ToString());
    }
}
