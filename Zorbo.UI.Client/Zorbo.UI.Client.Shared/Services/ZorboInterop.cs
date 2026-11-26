using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Zorbo.Chat;
using Zorbo.Data;
using Zorbo.UI.Client.Shared.Components;
using Zorbo.UI.Shared.Services;

namespace Zorbo.UI.Client.Shared.Services
{
    public class ZorboInterop : Observable
    {
        Task loadTask = null;
        bool initialized = false;

        readonly ZorboApp ZorboApp;
        readonly LocalStorage LocalStorage;

        public readonly IJSRuntime JSRuntime;
        public readonly DotNetObjectReference<ZorboInterop> Reference;

        public bool IsInitialized {
            get { return initialized; }
            private set { SetProperty(ref initialized, value); }
        }

        public ZorboInterop(LocalStorage storage, ZorboApp app, IJSRuntime runtime) {
            LocalStorage = storage;
            ZorboApp = app;
            JSRuntime = runtime;
            Reference = DotNetObjectReference.Create(this);
        }

        public Task InitializeAsync() {
            if (loadTask is not null)
                return loadTask;
            else
                return loadTask = InitAsyncInternal();
        }

        private async Task InitAsyncInternal() {
            await JSRuntime.InvokeVoidAsync("Zorbo.init", Reference);
            IsInitialized = true;
        }

        public ValueTask ClickElementAsync(ElementReference elem) {
            return JSRuntime.InvokeVoidAsync("Zorbo.clickElement", elem);
        }

        public ValueTask<T> GetValueAsync<T>(ElementReference elem) {
            return JSRuntime.InvokeAsync<T>("Zorbo.getValue", elem);
        }

        public ValueTask SetValueAsync(ElementReference elem, object value) {
            return JSRuntime.InvokeVoidAsync("Zorbo.setValue", elem, value);
        }

        public ValueTask<string> GetInnerTextAsync(ElementReference elem) {
            return JSRuntime.InvokeAsync<string>("Zorbo.getInnerText", elem);
        }

        public ValueTask SetInnerTextAsync(ElementReference elem, string text) {
            return JSRuntime.InvokeVoidAsync("Zorbo.setInnerText", elem, text);
        }

        public ValueTask InsertTextAsync(ElementReference elem, string text) {
            return JSRuntime.InvokeVoidAsync("Zorbo.insertText", elem, text);
        }

        public ValueTask ResizeInputAsync(ElementReference elem, bool reset = false) {
            return JSRuntime.InvokeVoidAsync("Zorbo.resizeInput", elem, reset);
        }

        public ValueTask AttachFileAsync(ChatScreen screen, ElementReference input) {
            return AttachFileAsync(screen.ChatElement, input);
        }

        public ValueTask AttachFileAsync(ElementReference screen, ElementReference input) {
            return JSRuntime.InvokeVoidAsync("Zorbo.attachFile", screen, input);
        }


        public ValueTask InitScreenAsync(ElementReference element) {
            return JSRuntime.InvokeVoidAsync("Zorbo.initScreen", element);
        }

        public ValueTask ClearScreenAsync(ElementReference element) {
            return JSRuntime.InvokeVoidAsync("Zorbo.clearScreen", element);
        }

        public ValueTask InsertTimeAsync(ElementReference element, string message, string color = "gray") {
            return JSRuntime.InvokeVoidAsync("Zorbo.addTime", element, message, color);
        }

        public ValueTask AddAnnounceAsync(ChatScreen screen, string message, string color = "red") {
            return AddAnnounceAsync(screen.ChatElement, message, color);
        }

        public ValueTask AddAnnounceAsync(ElementReference element, string message, string color = "red") {
            return JSRuntime.InvokeVoidAsync("Zorbo.addAnnounce", element, message, color);
        }

        public ValueTask AddJoinedAsync(ChatScreen screen, ZorboUser user, string color = "green") {
            return AddJoinedAsync(screen.ChatElement, user, color);
        }

        public ValueTask AddJoinedAsync(ElementReference element, ZorboUser user, string color = "green") {
            return JSRuntime.InvokeVoidAsync("Zorbo.addJoined", element, JsonSerializer.Serialize(user), color);
        }

        public ValueTask AddPartedAsync(ChatScreen screen, ZorboUser user, string color = "orange") {
            return AddPartedAsync(screen.ChatElement, user, color);
        }

        public ValueTask AddPartedAsync(ElementReference element, ZorboUser user, string color = "orange") {
            return JSRuntime.InvokeVoidAsync("Zorbo.addParted", element, JsonSerializer.Serialize(user), color);
        }

        public ValueTask AddPublicAsync(ChatScreen screen, ZorboUser user, string message, string nameColor = "black", string textColor = "blue") {
            return AddPublicAsync(screen.ChatElement, user, message, nameColor, textColor);
        }

        public ValueTask AddPublicAsync(ElementReference element, ZorboUser user, string message, string nameColor = "black", string textColor = "blue") {
            return JSRuntime.InvokeVoidAsync("Zorbo.addPublic", element, user.Username, message, nameColor, textColor);
        }

        public ValueTask AddPrivateAsync(ChatScreen screen, ZorboUser user, string message, string nameColor = "black", string textColor = "blue") {
            return AddPrivateAsync(screen.ChatElement, user, message, nameColor, textColor);
        }

        public ValueTask AddPrivateAsync(ElementReference element, ZorboUser user, string message, string nameColor = "black", string textColor = "blue") {
            return JSRuntime.InvokeVoidAsync("Zorbo.addPrivate", element, user.Username, message, nameColor, textColor);
        }

        public ValueTask AddImageAsync(ChatScreen screen, ZorboUser user, string imageUri) {
            return AddImageAsync(screen.ChatElement, user, imageUri);
        }

        public ValueTask AddImageAsync(ElementReference element, ZorboUser user, string imageUri) {
            return JSRuntime.InvokeVoidAsync("Zorbo.addImage", element, user.Username, imageUri);
        }

        public ValueTask AddYouTubeAsync(ChatScreen screen, ZorboUser user, string videoUri) {
            return AddYouTubeAsync(screen.ChatElement, user, videoUri);
        }

        public ValueTask AddYouTubeAsync(ElementReference element, ZorboUser user, string videoUri) {
            var match = ColorCodes.YouTubeExpression().Match(videoUri);
            if (match.Success)
                return JSRuntime.InvokeVoidAsync("Zorbo.addYouTube", element, user.Username, match.Groups[1].Value);
            return ValueTask.CompletedTask;
        }
    }
}
