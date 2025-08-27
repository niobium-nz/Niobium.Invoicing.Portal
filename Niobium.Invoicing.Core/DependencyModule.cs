using Niobium;
using Niobium.Channel;
using Niobium.Channel.Profile;
using Niobium.Database.StorageTable;
using Microsoft.Extensions.DependencyInjection;

namespace Niobium.Invoicing
{
    public static class DependencyModule
    {
        private static volatile bool loaded;

        public static IServiceCollection AddCore(
            this IServiceCollection services,
            string profileServiceEndpoint,
            Action<BillingOptions>? options = null,
            bool testMode = false)
        {
            if (loaded)
            {
                return services;
            }

            loaded = true;

            return services.Configure<BillingOptions>(o => options?.Invoke(o))
                .AddDatabase()
                .AddProfile(options => options.ProfileServiceHost = profileServiceEndpoint, testMode: testMode)
                .AddChannelDomain<InvoiceDomain, Invoice>()
                .AddChannelDomain<BilleeDomain, Billee>()
                .AddDomainEventHandler<InvoiceBuiltNavigator, Billee>()
                .AddDomainEventHandler<InvoiceIssuedNavigator, Invoice>()
                .AddTransient<IInvoicingPlatformService, InvoicingPlatformService>();
        }
    }
}
