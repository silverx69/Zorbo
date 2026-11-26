using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Zorbo.UI.Client.Shared;
using Zorbo.UI.Client.Shared.Services;
using Zorbo.UI.Shared.Services;

internal class Program
{
    private static async Task Main(string[] args) {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        builder.RootComponents.Add<Routes>("#app");

        // Add device-specific services used by the Zorbo.UI.Client.Shared project
        builder.Services.AddScoped<LocalStorage>();
        builder.Services.AddScoped<ZorboApp>();
        builder.Services.AddScoped<ZorboInterop>();
        
        await builder.Build().RunAsync();
    }
}