using Zorbo.Chat;
using Zorbo.Chat.Server;
using Zorbo.UI.Server.Web.Components;

internal class Program
{
    private static void Main(string[] args) {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services
            .AddRazorComponents(o => o.DetailedErrors = true)
            .AddInteractiveServerComponents();
        // Add device-specific services used by the Zorbo.UI.Server.Shared project

        //builder.Services.AddChatServer();
        builder.Services.AddChatServer(Path.Combine(Directories.BaseDirectory, "wwwroot"));

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (!app.Environment.IsDevelopment()) {
            app.UseExceptionHandler("/Error", createScopeForErrors: true);
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
        }
        app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
        app.UseHttpsRedirection();
        app.UseAntiforgery();
        app.MapStaticAssets();
        app.MapRazorComponents<App>()
            .AddInteractiveServerRenderMode()
            .AddAdditionalAssemblies(
                typeof(Zorbo.UI.Server.Shared._Imports).Assembly,
                typeof(Zorbo.UI.Shared._Imports).Assembly);
        app.Run();
    }
}