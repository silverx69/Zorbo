using Microsoft.Extensions.Logging;
using Zorbo.UI.Client.Shared.Services;
using Zorbo.UI.Shared.Services;

namespace Zorbo.UI.Client
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp() {
            var builder = MauiApp.CreateBuilder();
            builder.UseMauiApp<App>();
            // Add device-specific services used by the Zorbo.UI.Client.Shared project
            builder.Services.AddScoped<LocalStorage>();
            builder.Services.AddScoped<ZorboApp>();
            builder.Services.AddScoped<ZorboInterop>();

            builder.Services.AddMauiBlazorWebView();
#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
            builder.Logging.AddDebug();
#endif
            return builder.Build();
        }
    }
}
