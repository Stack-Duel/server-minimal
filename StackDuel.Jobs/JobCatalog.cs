using Microsoft.Extensions.DependencyInjection;
using StackDuel.Jobs.Jobs;

namespace StackDuel.Jobs;

internal static class JobCatalog
{
    public static void Register(IServiceCollection services)
    {
        services.AddSingleton<IJob, DatabaseCheckJob>();
    }
}
