using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using SmartPdf.Playground;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
await builder.Build().RunAsync();
