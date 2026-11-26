namespace Zorbo.UI.Server
{
    public partial class App : Application
    {
        public App() {
            InitializeComponent();
        }

        protected override Window CreateWindow(IActivationState activationState) {
            var window = new Window(new MainPage()) { Title = AppInfo.Current.Name };
#if WINDOWS
            var displayInfo = DeviceDisplay.Current.MainDisplayInfo;

            double displayW = displayInfo.Width / displayInfo.Density;
            double displayH = displayInfo.Height / displayInfo.Density;
            
            double defaultW = 1000d;
            double defaultH = 700d;

            double defaultX = (displayW - defaultW) * 0.5d;
            double defaultY = (displayH - defaultH) * 0.5d;
            
            double winX = Preferences.Get("WindowX", defaultX);
            window.X = winX < displayW ? winX : defaultX;

            double winY = Preferences.Get("WindowY", defaultY);
            window.Y = winY < displayH ? winY : defaultY;

            window.Width = Preferences.Get("WindowWidth", defaultW);
            window.Height = Preferences.Get("WindowHeight", defaultH);

            window.Destroying += (sender, e) => {
                if (window.X > 0d) Preferences.Set("WindowX", window.X);
                if (window.Y > 0d) Preferences.Set("WindowY", window.Y);
                if (window.Width > 0d) Preferences.Set("WindowWidth", window.Width);
                if (window.Height > 0d) Preferences.Set("WindowHeight", window.Height);
            };
#endif
            return window;
        }
    }
}