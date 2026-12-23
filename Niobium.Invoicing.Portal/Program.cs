using Niobium.Channel;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.FluentUI.AspNetCore.Components;
using Niobium.Invoicing.Portal;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services
    .AddFluentUIComponents()
    .AddPortal(PortalSettings.Read(builder.Configuration));

WebAssemblyHost app = builder.Build();
await app.Services.InitializeAsync();
await app.RunAsync();
