using Niobium.Channel;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.FluentUI.AspNetCore.Components;
using Niobium.Invoicing.Portal;
using Microsoft.JSInterop;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

PortalSettings settings = PortalSettings.Read(builder.Configuration);
builder.Services
    .AddFluentUIComponents()
    .AddPortal(settings);

WebAssemblyHost app = builder.Build();
// Prevent an old unscoped Portal cache (including former PROD sign-ins) from
// reaching the new tier or application. This is local cache migration only;
// shared Channel continues to own token and SAS handling.
var js = app.Services.GetRequiredService<IJSRuntime>();
await using (var cache = await js.InvokeAsync<IJSObjectReference>("import", "./js/identity-cache.js"))
{
    string[] context = ["portal-v5", settings.Application.ToString("D"), settings.IdentityHost, settings.ClientId,
        settings.Resource, settings.AssertionIssuer, settings.AccessTokenIssuer, settings.AccessTokenAudience];
    await cache.InvokeVoidAsync("prepareIdentityCache", String.Join("|", context.Select(Uri.EscapeDataString)));
}
await app.Services.InitializeAsync();
await app.RunAsync();
