using AxiomPlayground.Web;
using AxiomPlayground.Web.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
builder.Services.AddScoped<PlaygroundClient>();
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
builder.Services.AddScoped<ExampleBodies>();
var host = builder.Build();
Address.Versions = await host.Services.GetRequiredService<IJSRuntime>().InvokeAsync<Dictionary<string, string>>("axiomVersionMap");
await host.RunAsync();
