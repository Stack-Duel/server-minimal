namespace StackDuel.Server.Settings;

public sealed record Auth0Options(string Domain, string Audience)
{
    public const string SectionName = "Auth0";

    public string Authority => $"https://{Domain.TrimEnd('/')}/";

    public static Auth0Options FromConfiguration(IConfiguration configuration)
    {
        string? domain = configuration[$"{SectionName}:Domain"]?.Trim();
        string? audience = configuration[$"{SectionName}:Audience"]?.Trim();

        if (string.IsNullOrWhiteSpace(domain) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                $"Configuration values '{SectionName}:Domain' and '{SectionName}:Audience' are required."
            );
        }

        return new Auth0Options(domain, audience);
    }
}
