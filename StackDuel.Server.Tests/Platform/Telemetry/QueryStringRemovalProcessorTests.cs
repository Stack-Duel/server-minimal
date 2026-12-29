using System.Diagnostics;
using StackDuel.Server.Platform.Telemetry;

namespace StackDuel.Server.Tests.Platform.Telemetry;

public sealed class QueryStringRemovalProcessorTests
{
    [Fact]
    public void OnEnd_RemovesOnlyTheQueryString()
    {
        using Activity activity = new("GET");
        activity.SetTag("url.path", "/api/v1/problems");
        activity.SetTag("url.query", "search=private");
        using QueryStringRemovalProcessor processor = new();

        processor.OnEnd(activity);

        Assert.Null(activity.GetTagItem("url.query"));
        Assert.Equal("/api/v1/problems", activity.GetTagItem("url.path"));
    }
}
