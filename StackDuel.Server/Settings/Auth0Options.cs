namespace StackDuel.Server.Settings;

public sealed record Auth0Options(string Domain, string Audience)
{
    public const string SectionName = "Auth0";

    public string Authority => $"https://{Domain.TrimEnd('/')}/";
}
