using Niobium.Channel.Identity.Blazor;
using Niobium.Invoicing.UI;

namespace Niobium.Invoicing.Portal;

public static class DependencyModule
{
    public static IServiceCollection AddPortal(this IServiceCollection services, PortalSettings settings)
    {
        services.AddSingleton(settings);
        return services.AddCore(settings.IdentityHost)
            .AddIdentityBlazor(options =>
            {
                options.App = settings.Application;
                options.IDTokenHost = settings.IdentityHost;
                options.IDTokenAudience = settings.Application.ToString("D");
                options.IDTokenIssuer = settings.AssertionIssuer;
                options.AccessTokenHost = settings.PlatformHost;
                options.AccessTokenAudience = settings.AccessTokenAudience;
                options.TokenExchangeResource = settings.Resource;
                options.TokenExchangeApplicationHeader = "X-Invoicing-Application";
                options.AccessTokenIssuer = settings.AccessTokenIssuer;
                options.TokenExchangeClientId = settings.ClientId;
                options.ResourceTokenHost = settings.PlatformHost;
                options.PlatformAPIEndpoint = settings.PlatformHost;
            })
            .AddUI();
    }
}
