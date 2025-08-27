using Niobium.Channel;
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
            return services.ScanAssemblyForViewModel(typeof(DependencyModule));
        }
    }
}
