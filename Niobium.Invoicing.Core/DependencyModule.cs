using Microsoft.Extensions.DependencyInjection;
using Niobium;
using Niobium.Channel;
using Niobium.Channel.Profile;

namespace Niobium.Invoicing;

public static class DependencyModule
{
    private sealed class CoreRegistration { }

    public static IServiceCollection AddCore(this IServiceCollection services, string profileServiceEndpoint,
        Action<BillingOptions>? options = null, bool testMode = false)
    {
        if (!services.TryBeginModuleRegistration<CoreRegistration>())
            return services;
        // All browser invoice and Billee reads use the authenticated application
        // query contract. No generic Table repository or storage grant client.
        return services.Configure<BillingOptions>(o => options?.Invoke(o))
            .AddProfile(options => options.ProfileServiceHost = profileServiceEndpoint, testMode: testMode)
            .AddTransient<IInvoicingPlatformService, InvoicingPlatformService>()
            .AddSingleton<PortalInvoiceSession>();
    }
}
