using Microsoft.Extensions.Logging;
using Zorbo.Chat.Server;

namespace Zorbo.UI.Server
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp() {
            var builder = MauiApp.CreateBuilder();
            builder.UseMauiApp<App>();
            // Add device-specific services used by the Zorbo.UI.Server.Shared project
            builder.Services.AddChatServer();
            builder.Services.AddMauiBlazorWebView();
#if DEBUG
            builder.Services.AddBlazorWebViewDeveloperTools();
            builder.Logging.AddDebug();
#endif
            return builder.Build();
        }
    }
}
