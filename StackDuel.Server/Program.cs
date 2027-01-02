using System.Threading.RateLimiting;
using Ardalis.Result;
using FluentValidation;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.OpenApi;
using StackDuel.Kernel.Messaging;
using StackDuel.Server.Behaviors;
using StackDuel.Server.Features.Execution;
using StackDuel.Server.Features.Languages.Contracts;
using StackDuel.Server.Features.Languages.Endpoints;
using StackDuel.Server.Features.Problems.Contracts;
using StackDuel.Server.Features.Problems.Endpoints;
using StackDuel.Server.Features.Problems.Operations.GetProblemsPageable;
using StackDuel.Server.Features.Studio.Contracts;
using StackDuel.Server.Features.Studio.Endpoints;
using StackDuel.Server.Features.Submissions.Contracts;
using StackDuel.Server.Features.Submissions.Endpoints;
using StackDuel.Server.Features.Submissions.Operations.CreateSubmission;
using StackDuel.Server.Features.Submissions.Realtime;
using StackDuel.Server.Features.Users;
using StackDuel.Server.Features.Users.Contracts;
using StackDuel.Server.Features.Users.Endpoints;
using StackDuel.Server.Features.Users.Operations.UpdateMyLanguages;
using StackDuel.Server.Features.Users.Operations.UpdateMyVisibility;
using StackDuel.Server.Features.Users.Operations.UpsertMyProfile;
using StackDuel.Server.Messaging;
using StackDuel.Server.Platform.Http;
using StackDuel.Server.Platform.Messaging;
using StackDuel.Server.Platform.Pagination;
using StackDuel.Server.Platform.Persistence;
using StackDuel.Server.Platform.Telemetry;

var builder = WebApplication.CreateSlimBuilder(args);

builder.Services.ConfigureHttpJsonOptions(static options =>
{
    var resolvers = options.SerializerOptions.TypeInfoResolverChain;

    resolvers.Insert(0, PlatformJsonContext.Default);
    resolvers.Insert(0, UserJsonContext.Default);
    resolvers.Insert(0, ProblemJsonContext.Default);
    resolvers.Insert(0, LanguageJsonContext.Default);
    resolvers.Insert(0, SubmissionJsonContext.Default);
    resolvers.Insert(0, StudioJsonContext.Default);
});

builder
    .Services.AddSignalR()
    .AddJsonProtocol(static options =>
        options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, SubmissionJsonContext.Default)
    );
builder.Services.AddAuth0();
builder.Services.AddPersistence();
builder.Services.AddMessaging(builder.Configuration);
builder.Services.AddExecution();
builder.Services.AddTelemetry(builder.Configuration);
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
builder.Services.AddScoped<IValidator<UpdateMyVisibilityCommand>, UpdateMyVisibilityValidator>();
builder.Services.AddScoped<
    IPipelineBehavior<UpdateMyVisibilityCommand, Result<MyUserProfile>>,
    ValidationBehavior<UpdateMyVisibilityCommand, MyUserProfile>
>();
builder.Services.AddScoped<IValidator<UpdateMyLanguagesCommand>, UpdateMyLanguagesValidator>();
builder.Services.AddScoped<
    IPipelineBehavior<UpdateMyLanguagesCommand, Result<IReadOnlyList<LanguageSummary>>>,
    ValidationBehavior<UpdateMyLanguagesCommand, IReadOnlyList<LanguageSummary>>
>();
builder.Services.AddScoped<IValidator<GetProblemsPageableQuery>, GetProblemsPageableValidator>();
builder.Services.AddScoped<
    IPipelineBehavior<GetProblemsPageableQuery, Result<PageResult<ProblemListItem>>>,
    ValidationBehavior<GetProblemsPageableQuery, PageResult<ProblemListItem>>
>();
builder.Services.AddScoped<IValidator<CreateSubmissionCommand>, CreateSubmissionValidator>();
builder.Services.AddScoped<
    IPipelineBehavior<CreateSubmissionCommand, Result<SubmissionDetail>>,
    ValidationBehavior<CreateSubmissionCommand, SubmissionDetail>
>();
builder.Services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(provider => new UserContext(
    provider.GetRequiredService<IHttpContextAccessor>().HttpContext?.User
));

string[] allowedOrigins =
[
    .. builder
        .Configuration.GetSection("Cors:AllowedOrigins")
        .GetChildren()
        .Select(value => value.Value)
        .Where(value => !string.IsNullOrWhiteSpace(value))
        .Select(value => value!),
];

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod())
);

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        return ValueTask.CompletedTask;
    };
    AddPerMinutePolicy("api", int.TryParse(builder.Configuration["RateLimits:Api"], out int apiLimit) ? apiLimit : 60);
    AddPerMinutePolicy(SubmissionEndpoints.CreatePolicy, 20);
    AddPerMinutePolicy(SubmissionEndpoints.ReadPolicy, 180);

    void AddPerMinutePolicy(string name, int permitLimit) => options.AddPolicy(name, httpContext =>
        {
            string? sub = httpContext.User.FindFirst("sub")?.Value;
            string partition = !string.IsNullOrWhiteSpace(sub)
                ? $"sub:{sub}"
                : $"ip:{httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

            return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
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

app.UseForwardedHeaders();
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

app.MapApiGroup()
    .MapUserEndpoints()
    .MapProblemEndpoints()
    .MapLanguageEndpoints()
    .MapSubmissionEndpoints()
    .MapStudioEndpoints();
app.MapHub<LiveHub>(LiveHub.Path, static options =>
    {
        options.Transports = HttpTransportType.WebSockets;
        options.CloseOnAuthenticationExpiration = true;
    })
    .RequireRateLimiting(SubmissionEndpoints.ReadPolicy);

await app.RunAsync();
