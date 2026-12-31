using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace StackDuel.IntegrationTests.Submissions;

internal sealed record FakeRun(string Stdin, string? Marker, string SourceCode, int LanguageId);

internal sealed record FakeResult(int StatusId = 3, string? Stdout = null, string? Stderr = null)
{
    public string? CompileOutput { get; init; }
}

public sealed partial class FakeJudge0 : HttpMessageHandler
{
    private readonly Dictionary<string, FakeRun> _runs = [];

    internal Func<FakeRun, FakeResult> Run { get; set; } = _ => new FakeResult();

    internal Queue<HttpStatusCode> Failures { get; } = [];

    internal List<HttpRequestMessage> Requests { get; } = [];

    internal IReadOnlyCollection<FakeRun> Runs => _runs.Values;

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        Requests.Add(request);

        if (Failures.TryDequeue(out HttpStatusCode failure))
            return new HttpResponseMessage(failure) { Content = new StringContent("judge0 says no") };

        JsonNode response =
            request.Method == HttpMethod.Post
                ? Create(JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!)
                : Read(request.RequestUri!);

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(response.ToJsonString(), Encoding.UTF8, "application/json"),
        };
    }

    private JsonArray Create(JsonNode batch)
    {
        JsonArray tokens = [];

        foreach (JsonNode? item in batch["submissions"]!.AsArray())
        {
            string token = Guid.NewGuid().ToString();
            string source = Decode(item!["source_code"]!);
            Match plan = Plan().Match(source);
            string? marker = plan.Success
                ? JsonNode.Parse(Convert.FromBase64String(plan.Groups[1].Value))!["marker"]!.GetValue<string>()
                : null;

            _runs[token] = new FakeRun(Decode(item["stdin"]!), marker, source, item["language_id"]!.GetValue<int>());
            tokens.Add((JsonNode)new JsonObject { ["token"] = token });
        }

        return tokens;
    }

    private JsonObject Read(Uri uri)
    {
        string tokens = System.Web.HttpUtility.ParseQueryString(uri.Query)["tokens"]!;
        JsonArray results = [];

        foreach (string token in tokens.Split(','))
        {
            if (!_runs.TryGetValue(token, out FakeRun? run))
            {
                results.Add((JsonNode?)null);
                continue;
            }

            FakeResult result = Run(run);
            results.Add(
                (JsonNode)
                    new JsonObject
                    {
                        ["token"] = token,
                        ["stdout"] = Encode(result.Stdout),
                        ["stderr"] = Encode(result.Stderr),
                        ["compile_output"] = Encode(result.CompileOutput),
                        ["time"] = "0.025",
                        ["memory"] = 3200,
                        ["status"] = new JsonObject { ["id"] = result.StatusId, ["description"] = "x" },
                    }
            );
        }

        return new JsonObject { ["submissions"] = results };
    }

    private static string Decode(JsonNode value) =>
        Encoding.UTF8.GetString(Convert.FromBase64String(value.GetValue<string>()));

    private static string? Encode(string? value) =>
        value is null ? null : Convert.ToBase64String(Encoding.UTF8.GetBytes(value));

    [GeneratedRegex("b64decode\\(\"(.+?)\"\\)")]
    private static partial Regex Plan();
}
