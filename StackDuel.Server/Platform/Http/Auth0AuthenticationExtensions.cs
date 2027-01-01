using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using StackDuel.Server.Settings;

namespace StackDuel.Server.Platform.Http;

public static class Auth0AuthenticationExtensions
{
    public static IServiceCollection AddAuth0(this IServiceCollection services)
    {
        services.AddSingleton(static provider =>
            Auth0Options.FromConfiguration(provider.GetRequiredService<IConfiguration>())
        );

        services.AddHostedService<Auth0ConfigurationStartupCheck>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        services
            .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<Auth0Options>(
                static (options, auth0Options) =>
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
                    options.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = static context =>
                        {
                            if (context.Request.Path.StartsWithSegments("/hubs"))
                                context.Token = context.Request.Query["access_token"];

                            return Task.CompletedTask;
                        },
                    };
                }
            );

        services.AddAuthorization();

        return services;
    }
}

internal sealed class Auth0ConfigurationStartupCheck(IConfiguration configuration) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        Auth0Options.FromConfiguration(configuration);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
