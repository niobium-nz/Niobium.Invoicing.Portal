using Microsoft.Extensions.Configuration;

namespace Niobium.Invoicing.Portal;

/// <summary>Public deployment configuration for one registered application and one service tier.</summary>
public sealed record PortalSettings(Guid Application, string ClientId, string IdentityHost, string PlatformHost,
    string Resource, string AssertionIssuer, string AccessTokenIssuer, string AccessTokenAudience)
{
    public static PortalSettings Read(IConfiguration configuration)
    {
        var section = configuration.GetSection("Portal");
        string Required(string name) => !string.IsNullOrWhiteSpace(section[name])
            ? section[name]! : throw new InvalidOperationException($"Missing Portal:{name} deployment setting.");
        string prefix = Required("Tier") switch
        {
            "test" => "test.",
            "prod" => "",
            _ => throw new InvalidOperationException("Portal tier must be test or prod.")
        };
        if (!Guid.TryParseExact(Required("Application"), "D", out Guid app) || app == Guid.Empty)
            throw new InvalidOperationException("Portal application must be a registered nonempty GUID.");
        string identityHost = $"https://{prefix}api.identity.niobium.co.nz";
        string platformHost = $"https://{prefix}api.invoicing.niobium.co.nz";
        string resource = Required("Resource");
        if (!String.Equals(resource, platformHost, StringComparison.Ordinal))
            throw new InvalidOperationException("Portal exchange resource must match the selected Invoicing tier.");
        string clientId = Required("ClientId");
        if (clientId.Any(char.IsWhiteSpace))
            throw new InvalidOperationException("Portal exchange client identifier must not contain whitespace.");
        return new(app, clientId, identityHost, platformHost, resource, Required("AssertionIssuer"),
            Required("AccessTokenIssuer"), Required("AccessTokenAudience"));
    }
}
