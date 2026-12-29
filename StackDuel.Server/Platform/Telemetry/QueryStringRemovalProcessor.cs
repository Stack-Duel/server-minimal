using System.Diagnostics;
using OpenTelemetry;

namespace StackDuel.Server.Platform.Telemetry;

internal sealed class QueryStringRemovalProcessor : BaseProcessor<Activity>
{
    private const string QueryTag = "url.query";

    public override void OnEnd(Activity data) => data.SetTag(QueryTag, null);
}
