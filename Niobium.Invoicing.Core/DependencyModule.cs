using Niobium;
using Niobium.Channel;
using Niobium.Channel.Profile;
using Niobium.Database.StorageTable;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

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

            services.AddDatabase();
            // This browser has exactly three repository entity types. The shared open
            // registration uses a new() constraint absent from IRepository<T>, which
            // .NET 10 WASM DI rejects during startup. Keep the shared implementation
            // and table client factory, registering only the closed types used here.
            // Use the existing CLR activation contract: the DTOs have C# required members,
            // while the table repository fills those values during deserialization.
            services.RemoveAll(typeof(IRepository<>));
            services.AddTransient(typeof(IRepository<Billee>), typeof(CloudTableRepository<>).MakeGenericType(typeof(Billee)));
            services.AddTransient(typeof(IRepository<Invoice>), typeof(CloudTableRepository<>).MakeGenericType(typeof(Invoice)));
            services.AddTransient(typeof(IRepository<InvoiceItem>), typeof(CloudTableRepository<>).MakeGenericType(typeof(InvoiceItem)));

            return services.Configure<BillingOptions>(o => options?.Invoke(o))
                .AddProfile(options => options.ProfileServiceHost = profileServiceEndpoint, testMode: testMode)
                .AddChannelDomain<InvoiceDomain, Invoice>()
                .AddChannelDomain<BilleeDomain, Billee>()
                .AddDomainEventHandler<InvoiceBuiltNavigator, Billee>()
                .AddDomainEventHandler<InvoiceIssuedNavigator, Invoice>()
                .AddTransient<IInvoicingPlatformService, InvoicingPlatformService>();
        }
    }
}
