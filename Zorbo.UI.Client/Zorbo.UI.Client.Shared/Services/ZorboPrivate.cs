namespace Zorbo.UI.Client.Shared.Services
{
    public class ZorboPrivate : Observable
    {
        readonly ZorboChat chat;
        readonly ZorboUser user;

        public ZorboChat Chat {
            get { return chat; }
        }

        public ZorboUser User {
            get { return user; }
        }

        public ZorboPrivate(ZorboChat chat, ZorboUser user) {
            ArgumentNullException.ThrowIfNull(chat, nameof(chat));
            ArgumentNullException.ThrowIfNull(user, nameof(user));
            this.chat = chat;
            this.user = user;
        }

        public Task OnReceived(string message) {
            return MessageReceived?.Invoke(this, new(user, message)) ?? Task.CompletedTask;
        }

        public event PrivateEventHandler<MessageEventArgs> MessageReceived;
    }

    public delegate Task PrivateEventHandler<T>(ZorboPrivate sender, T e) where T : EventArgs;
}