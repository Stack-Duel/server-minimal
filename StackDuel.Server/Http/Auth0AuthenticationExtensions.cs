using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using StackDuel.Server.Settings;

namespace StackDuel.Server.Http;

public static class Auth0AuthenticationExtensions
{
    public static IServiceCollection AddAuth0(this IServiceCollection services, IConfiguration configuration)
    {
        string? domain = configuration[$"{Auth0Options.SectionName}:Domain"]?.Trim();
        string? audience = configuration[$"{Auth0Options.SectionName}:Audience"]?.Trim();

        if (string.IsNullOrWhiteSpace(domain) || string.IsNullOrWhiteSpace(audience))
        {
            throw new InvalidOperationException(
                $"Configuration values '{Auth0Options.SectionName}:Domain' and "
                    + $"'{Auth0Options.SectionName}:Audience' are required."
            );
        }

        Auth0Options auth0Options = new(domain, audience);
        services.AddSingleton(auth0Options);

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = auth0Options.Authority;
                options.Audience = auth0Options.Audience;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    NameClaimType = "sub",
                };
                options.MapInboundClaims = false;
            });

        services.AddAuthorization();

        return services;
    }
}
