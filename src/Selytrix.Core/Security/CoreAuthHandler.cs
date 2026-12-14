using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;

namespace Selytrix.Core.Security;

/// <summary>Authentication handler for the Core API: Bearer access token.</summary>
public sealed class CoreAuthOptions : AuthenticationSchemeOptions
{
    public const string SchemeName = "CoreBearer";
}

public sealed class CoreAuthHandler(
    IOptionsMonitor<CoreAuthOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    CoreAccessToken token)
    : AuthenticationHandler<CoreAuthOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var header = Request.Headers.Authorization.ToString();
        const string prefix = "Bearer ";
        if (header.Length <= prefix.Length || !header.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var presented = header[prefix.Length..].Trim();
        var expected = token.GetToken();
        if (string.Equals(presented, expected, StringComparison.Ordinal))
        {
            var identity = new System.Security.Claims.ClaimsIdentity(CoreAuthOptions.SchemeName);
            identity.AddClaim(new System.Security.Claims.Claim("name", "selytrix-client"));
            var principal = new System.Security.Claims.ClaimsPrincipal(identity);
            var ticket = new AuthenticationTicket(principal, CoreAuthOptions.SchemeName);
            return Task.FromResult(AuthenticateResult.Success(ticket));
        }

        return Task.FromResult(AuthenticateResult.Fail("Invalid Core access token."));
    }
}

public static class CoreAuthExtensions
{
    public static IServiceCollection AddCoreAuth(this IServiceCollection services)
    {
        services.AddAuthentication(CoreAuthOptions.SchemeName)
            .AddScheme<CoreAuthOptions, CoreAuthHandler>(CoreAuthOptions.SchemeName, _ => { });
        services.AddAuthorization();
        return services;
    }
}
