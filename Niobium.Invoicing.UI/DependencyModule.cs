using Cod.Channel;
using Cod.Channel.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Niobium.Invoicing.UI
{
    public static class DependencyModule
    {
        private static volatile bool loaded;

        public static IServiceCollection AddUI(this IServiceCollection services)
        {
            if (loaded)
            {
                return services;
            }

            loaded = true;

            services.AddViewModel<UserPartitionedListViewModel<BilleeViewModel, BilleeDomain, Billee>>();
            services.AddViewModel<BilleeViewModel>();
            services.AddViewModel<UserPartitionedListViewModel<InvoiceViewModel, InvoiceDomain, Invoice>>();
            services.AddViewModel<InvoiceViewModel>();
            services.AddViewModel<InvoiceEditViewModel>();
            services.AddEditModeValueProvider<InvoicePeriodCalendarKindValueProvider, InvoiceEditViewModel>();

            return services;
        }
    }
}
