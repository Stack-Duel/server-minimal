using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Ardalis.Result;
using FluentValidation;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.OpenApi;
using NetEscapades.AspNetCore.SecurityHeaders;
using StackDuel.Kernel.Messaging;
using StackDuel.Server;
using StackDuel.Server.Behaviors;
using StackDuel.Server.Features.Users;
using StackDuel.Server.Features.Users.Endpoints;
using StackDuel.Server.Features.Users.Operations.UpsertMyProfile;
using StackDuel.Server.Http;
using StackDuel.Server.Messaging;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, AppJsonSerializerContext.Default);
});

builder.Services.AddAuth0();
builder.Services.AddMediator(options =>
{
    options.Namespace = "StackDuel.Server.Generated";
    options.ServiceLifetime = ServiceLifetime.Scoped;
});
builder.Services.AddScoped<IValidator<UpsertMyProfileCommand>, UpsertMyProfileValidator>();
builder.Services.AddScoped<
    IPipelineBehavior<UpsertMyProfileCommand, Result<MyUserProfile>>,
    ValidationBehavior<UpsertMyProfileCommand, MyUserProfile>
>();
builder.Services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(provider => new UserContext(
    provider.GetRequiredService<IHttpContextAccessor>().HttpContext?.User
));

string[] allowedOrigins = builder
    .Configuration.GetSection("Cors:AllowedOrigins")
    .GetChildren()
    .Select(value => value.Value)
    .Where(value => !string.IsNullOrWhiteSpace(value))
    .Select(value => value!)
    .ToArray();

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod())
);

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        return ValueTask.CompletedTask;
    };
    options.AddPolicy("api", httpContext =>
    {
        string? sub = httpContext.User.FindFirst("sub")?.Value;
        string partition = !string.IsNullOrWhiteSpace(sub)
            ? $"sub:{sub}"
            : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
    });
});

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi(options =>
{
    options.AddDocumentTransformer(
        (document, _, _) =>
        {
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
            document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Auth0 access token for this API.",
            };
            return Task.CompletedTask;
        }
    );

    options.AddOperationTransformer(
        (operation, context, _) =>
        {
            bool requiresAuthentication =
                context.Description.ActionDescriptor.EndpointMetadata?.OfType<IAuthorizeData>().Any() == true
                && context.Description.ActionDescriptor.EndpointMetadata?.OfType<IAllowAnonymous>().Any() != true;

            if (requiresAuthentication)
            {
                operation.Security ??= [];
                operation.Security.Add(
                    new OpenApiSecurityRequirement
                    {
                        [new OpenApiSecuritySchemeReference("Bearer", context.Document)] = [],
                    }
                );
            }

            return Task.CompletedTask;
        }
    );
});

var app = builder.Build();

app.UseSecurityHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

Todo[] sampleTodos =
[
    new(1, "Walk the dog"),
    new(2, "Do the dishes", DateOnly.FromDateTime(DateTime.Now)),
    new(3, "Do the laundry", DateOnly.FromDateTime(DateTime.Now.AddDays(1))),
    new(4, "Clean the bathroom"),
    new(5, "Clean the car", DateOnly.FromDateTime(DateTime.Now.AddDays(2))),
];

app.MapUserEndpoints();

var todosApi = app.MapGroup("/todos").RequireAuthorization().RequireRateLimiting("api");
todosApi.MapGet("/", () => sampleTodos).WithName("GetTodos");

todosApi
    .MapGet("/{id}", Results<Ok<Todo>, NotFound> (int id) =>
        sampleTodos.FirstOrDefault(a => a.Id == id) is { } todo ? TypedResults.Ok(todo) : TypedResults.NotFound()
    )
    .WithName("GetTodoById");

await app.RunAsync();

namespace StackDuel.Server
{
    public record Todo(int Id, string? Title, DateOnly? DueBy = null, bool IsComplete = false);

    [JsonSerializable(typeof(Todo[]))]
    [JsonSerializable(typeof(Features.Users.Endpoints.UpsertMyProfileRequest))]
    [JsonSerializable(typeof(Features.Users.Endpoints.PublicUserProfile))]
    [JsonSerializable(typeof(Features.Users.Endpoints.MyUserProfile))]
    [JsonSerializable(typeof(ProblemDetails))]
    [JsonSerializable(typeof(ValidationProblemDetails))]
    [JsonSerializable(typeof(IEnumerable<ValidationError>))]
    internal sealed partial class AppJsonSerializerContext : JsonSerializerContext { }
}
