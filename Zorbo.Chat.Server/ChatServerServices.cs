using Microsoft.Extensions.DependencyInjection;

namespace Zorbo.Chat.Server
{
    public static class ChatServerServices
    {
        public static IServiceCollection AddChatServer(this IServiceCollection services, string dataDirectory = null) {
            return services
                .AddSingleton<IDirectories>(_ => new Directories(dataDirectory))
                .AddSingleton<ChatServer>();
        }
    }
}
