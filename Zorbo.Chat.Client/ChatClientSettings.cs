using Zorbo.Chat.Messages;

namespace Zorbo.Chat.Client
{
    public class ChatClientSettings : Observable
    {
        bool showusers = true;
        bool joinpart = true;

        ClientProfile profile = new();

        public ClientProfile Profile {
            get { return profile; }
            set { SetProperty(ref profile, value); }
        }

        public bool ShowUserlist {
            get { return showusers; }
            set { SetProperty(ref showusers, value); }
        }

        public bool ShowJoinPart {
            get { return joinpart; }
            set { SetProperty(ref joinpart, value); }
        }
    }
}