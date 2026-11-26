using Microsoft.JSInterop;
using Zorbo.Data;

namespace Zorbo.UI.Shared.Services
{
    public class LocalStorage(IJSRuntime jsRuntime)
    {
        private readonly IJSRuntime JSRuntime = jsRuntime;

        public ValueTask<string> GetKeyAsync(int index) {
            return JSRuntime.InvokeAsync<string>("localStorage.key", index);
        }

        public ValueTask<string> GetItemAsync(string key) {
            return JSRuntime.InvokeAsync<string>("localStorage.getItem", key);
        }

        public async Task<T> GetItemAsync<T>(string key) where T : class, new() {
            string json = await JSRuntime.InvokeAsync<string>("localStorage.getItem", key);
            if (!string.IsNullOrEmpty(json))
                return JsonSerializer.Deserialize<T>(json);
            return new();
        }

        public ValueTask SetItemAsync(string key, string value) {
            return JSRuntime.InvokeVoidAsync("localStorage.setItem", key, value);
        }

        public ValueTask SetItemAsync<T>(string key, T value) where T : class, new() {
            return JSRuntime.InvokeVoidAsync("localStorage.setItem", key, JsonSerializer.Serialize(value));
        }

        public ValueTask RemoveItemAsync(string key) {
            return JSRuntime.InvokeVoidAsync("localStorage.removeItem", key);
        }

        public ValueTask ClearAsync() {
            return JSRuntime.InvokeVoidAsync("localStorage.clear");
        }
    }
}
