using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;

namespace Zorbo.UI.Client
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Bundle savedInstanceState) {
            base.OnCreate(savedInstanceState);

            WindowCompat.SetDecorFitsSystemWindows(Window, false);

            var controller = new WindowInsetsControllerCompat(Window, Window.DecorView);

            controller.Hide(WindowInsetsCompat.Type.NavigationBars());
            controller.SystemBarsBehavior = WindowInsetsControllerCompat.BehaviorShowTransientBarsBySwipe;
        }
    }
}
