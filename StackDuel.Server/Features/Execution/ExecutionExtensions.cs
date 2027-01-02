using System.Reflection;
using StackDuel.Server.Features.Execution.Engines;
using StackDuel.Server.Features.Execution.Engines.Judge0;
using StackDuel.Server.Features.Execution.Persistence;
using StackDuel.Server.Features.Execution.Processing;
using StackDuel.Server.Features.Execution.Steps;
using StackDuel.Server.Features.Submissions.Realtime;
using StackDuel.Server.Features.TestGeneration;

namespace StackDuel.Server.Features.Execution;

public static class ExecutionExtensions
{
    private const string OpenApiGenerator = "GetDocument.Insider";

    public static IServiceCollection AddExecution(this IServiceCollection services)
    {
        services.AddHttpClient(Judge0Engine.EngineName);
        services.AddSingleton<IExecutionEngine, Judge0Engine>();
        services.AddSingleton<ExecutionEngineRegistry>();
        services.AddSingleton<SubmissionMessageHandler>();
        services.AddSingleton<SubmissionNotifier>();

        services.AddScoped<ExecutionSetupRepository>();
        services.AddScoped<SubmissionJobRepository>();
        services.AddScoped<IStepHandler, SubmitStep>();
        services.AddScoped<IStepHandler, CollectStep>();
        services.AddScoped<IStepHandler, EvaluateStep>();
        services.AddScoped<ExecutionProcessor>();
        services.AddScoped<TestGenerationRepository>();
        services.AddScoped<TestGenerationService>();

        if (Assembly.GetEntryAssembly()?.GetName().Name != OpenApiGenerator)
            services.AddHostedService<SubmissionConsumer>();

        return services;
    }
}
