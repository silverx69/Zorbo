using System.Net;
using Zorbo.Chat.Messages;

namespace Zorbo.Chat.Server
{
    public class ChatServerSettings : Observable
    {
        int listenPort = 9999;
        bool autoStart = true;

        IPAddress address = null;
        ServerProfile profile = new();

        public ServerProfile Profile {
            get { return profile; }
            set { SetProperty(ref profile, value); }
        }

        public IPAddress ListenAddress {
            get { return address; }
            set { SetProperty(ref address, value); }
        }

        public int ListenPort {
            get { return listenPort; }
            set { SetProperty(ref listenPort, value); }
        }

        public bool AutoStart {
            get { return autoStart; }
            set { SetProperty(ref autoStart, value); }
        }
    }
}
