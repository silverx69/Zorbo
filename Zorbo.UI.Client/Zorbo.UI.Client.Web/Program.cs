using Zorbo.UI.Client.Web.Components;

internal class Program
{
    private static void Main(string[] args) {
        var builder = WebApplication.CreateBuilder(args);

        // Add services to the container.
        builder.Services
            .AddRazorComponents()
            .AddInteractiveWebAssemblyComponents();
        // Add device-specific services used by the Zorbo.UI.Client.Shared project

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
            .AddInteractiveWebAssemblyRenderMode()
            .AddAdditionalAssemblies(
                typeof(Zorbo.UI.Client.Shared._Imports).Assembly,
                typeof(Zorbo.UI.Client.Web.Client._Imports).Assembly,
                typeof(Zorbo.UI.Shared._Imports).Assembly);
        app.Run();
    }
}