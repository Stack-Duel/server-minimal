namespace StackDuel.Server.Features.Execution.Engines.Judge0;

internal sealed record Judge0Options(Uri? BaseUrl, string? ApiKey, string? RapidApiHost)
{
    public const string SectionName = "Execution:Judge0";

    public static Judge0Options FromConfiguration(IConfiguration configuration)
    {
        string? baseUrl = Read(configuration, nameof(BaseUrl));

        if (baseUrl is null)
            return new Judge0Options(null, null, null);

        if (
            !Uri.TryCreate($"{baseUrl.TrimEnd('/')}/", UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
        )
        {
            throw new InvalidOperationException(
                $"Configuration value '{SectionName}:{nameof(BaseUrl)}' must be an absolute HTTP or HTTPS URL."
            );
        }

        return new Judge0Options(uri, Read(configuration, nameof(ApiKey)), Read(configuration, nameof(RapidApiHost)));
    }

    private static string? Read(IConfiguration configuration, string name)
    {
        string? value = configuration[$"{SectionName}:{name}"]?.Trim();

        return string.IsNullOrEmpty(value) ? null : value;
    }
}
