using Niobium.Channel.Identity.Blazor;
using Niobium.Invoicing.UI;

namespace Niobium.Invoicing.Portal
{
    public static class DependencyModule
    {
        private static volatile bool loaded;

        private static readonly Guid appID = Guid.Parse("95b52e52-dc79-4ac0-a53f-1acb10238888");
        private static string idTokenEndpoint = "https://api.identity.niobium.co.nz";
        private static string profileServiceEndpoint = "https://api.identity.niobium.co.nz";
        private static string accessTokenEndpoint = "https://api.invoicing.niobium.co.nz";
        private static string resourceTokenEndpoint = "https://api.invoicing.niobium.co.nz";
        private static string platformAPIEndpoint = "https://api.invoicing.niobium.co.nz";

        public static IServiceCollection AddPortal(this IServiceCollection services)
        {
            if (loaded)
            {
                return services;
            }

            loaded = true;

            var testMode = false;
#if DEBUG
            //idTokenEndpoint = "http://localhost:7295";
            //profileServiceEndpoint = "http://localhost:7295";
            //resourceTokenEndpoint = "http://localhost:7297";
            //platformAPIEndpoint = "http://localhost:7297";
            //accessTokenEndpoint = "http://localhost:7297";
            testMode = true;
#endif

            services.AddCore(profileServiceEndpoint, testMode: testMode)
                .AddIdentityBlazor(options =>
                {
                    options.App = appID;
                    options.IDTokenHost = idTokenEndpoint;
                    options.AccessTokenHost = accessTokenEndpoint;
                    options.ResourceTokenHost = resourceTokenEndpoint;
                    options.PlatformAPIEndpoint = platformAPIEndpoint;
                },
                testMode: testMode)
                .AddUI();

            return services;
        }
    }
}
