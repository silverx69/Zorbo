using System.Text.Json.Serialization;

namespace Zorbo.Chat
{
    public class Directories : Observable, IDirectories
    {
        string appData;

        public string AppData {
            get { return appData; }
            set {
                if (appData != value) {
                    appData = value;
                    EnsureExists();
                    OnPropertyChanged(nameof(AppData));
                    OnPropertyChanged(nameof(Certificates));
                    OnPropertyChanged(nameof(Logs));
                    OnPropertyChanged(nameof(Plugins));
                    OnPropertyChanged(nameof(Uploads));
                }
            }
        }

        [JsonPropertyName("certs")]
        public string Certificates {
            get { return Path.Combine(AppData, "Certs"); }
        }

        public string Logs {
            get { return Path.Combine(AppData, "Logs"); }
        }

        public string Plugins {
            get { return Path.Combine(AppData, "Plugins"); }
        }

        public string Uploads {
            get { return Path.Combine(AppData, "Uploads"); }
        }

        public static string BaseDirectory {
            get { return AppDomain.CurrentDomain.BaseDirectory; }
        }

        public Directories(string appDataDirectory = null) {
            if (appDataDirectory == ".")
                appDataDirectory = BaseDirectory;
            AppData = !string.IsNullOrWhiteSpace(appDataDirectory)
                ? appDataDirectory
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Zorbo");
        }

        private void EnsureExists() {
            if (!Directory.Exists(AppData)) Directory.CreateDirectory(AppData);
            if (!Directory.Exists(Certificates)) Directory.CreateDirectory(Certificates);
            if (!Directory.Exists(Logs)) Directory.CreateDirectory(Logs);
            if (!Directory.Exists(Plugins)) Directory.CreateDirectory(Plugins);
            if (!Directory.Exists(Uploads)) Directory.CreateDirectory(Uploads);
        }
    }
}
