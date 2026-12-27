using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using Zorbo.Chat.Client;
using Zorbo.Chat.Messages;
using Zorbo.Collections;
using Zorbo.UI.Shared.Services;

namespace Zorbo.UI.Client.Shared.Services
{
    public class ZorboApp : Observable, IDisposable
    {
        Task loadTask = null;

        bool initialized = false;
        string currentPage = string.Empty;

        ZorboChat activeChat = null;

        readonly ChatClientSettings config;
        readonly ObservableList<ZorboChat> chats;
        readonly ReadOnlyObservableList<ZorboChat> chatsRO;

        internal readonly LocalStorage LocalStorage;
        internal readonly NavigationManager Navigation;

        public bool IsInitialized {
            get { return initialized; }
            private set { SetProperty(ref initialized, value); }
        }

        public string CurrentPage {
            get { return currentPage; }
            private set { SetProperty(ref currentPage, value); }
        }

        public ChatClientSettings Settings {
            get { return config; }
        }

        public ZorboChat ActiveChat {
            get { return activeChat; }
            private set { SetProperty(ref activeChat, value); }
        }

        public ReadOnlyObservableList<ZorboChat> Chats {
            get { return chatsRO; }
        }

        public ZorboApp() {
            this.config = new();
            this.chats = [];
            this.chatsRO = new(chats);
        }

        public ZorboApp(LocalStorage storage, NavigationManager navigation)
            : this() {
            LocalStorage = storage;
            Navigation = navigation;
            Navigation.LocationChanged += OnNavigationChanged;
            SetCurrentPage(Navigation.Uri);
        }

        private void SetCurrentPage(string location) {
            Uri uri = new Uri(location);
            CurrentPage = uri.Segments.Length > 1 ?
                uri.Segments[1].TrimEnd('/') : 
                string.Empty;
        }

        public Task LoadAsync() {
            if (loadTask is not null)
                return loadTask;
            else
                return loadTask = LoadAsyncInternal();
        }

        public Task ReloadAsync() {
            return LoadAsyncInternal();
        }

        private async Task LoadAsyncInternal() {
            var tmp = await LocalStorage.GetItemAsync<ChatClientSettings>("ZorboApp.Settings");

            if (tmp.Profile.Guid == Guid.Empty)
                tmp.Profile.Guid = Guid.NewGuid();

            Settings.Profile.CopyFrom(tmp.Profile);
            Settings.ShowUserlist = tmp.ShowUserlist;
            Settings.ShowJoinPart = tmp.ShowJoinPart;

            OnPropertyChanged(nameof(Settings));
            IsInitialized = true;
        }

        public ValueTask SaveAsync() {
            return LocalStorage.SetItemAsync("ZorboApp.Settings", Settings);
        }

        public ZorboChat OpenChat(string hashlink) {
            return OpenChat(ServerHashlinks.FromHashlink(hashlink));
        }

        public ZorboChat OpenChat(ServerDetails server) {
            // just a simple check for now
            var ret = chatsRO.Find((s) => 
                s.Server.HostName == server.HostName && 
                s.Server.HostPort == server.HostPort);
            if (ret is null)
                chats.Add(ret = new ZorboChat(this, server));
            ActiveChat = ret;
            return ret;
        }

        private void OnNavigationChanged(object sender, LocationChangedEventArgs e) {
            SetCurrentPage(e.Location);
        }

        public void Dispose() {
            chats.Clear();
            Navigation.LocationChanged -= OnNavigationChanged;
            GC.SuppressFinalize(this);
        }
    }
}
