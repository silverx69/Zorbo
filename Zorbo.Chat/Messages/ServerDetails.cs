namespace Zorbo.Chat.Messages
{
    public class ServerDetails : Observable
    {
        ServerProfile profile = null;

        string hostName = string.Empty;
        ushort hostPort = 9999;

        public ServerProfile Profile {
            get { return profile; }
            set { SetProperty(ref profile, value); }
        }

        public string HostName {
            get { return hostName; }
            set { SetProperty(ref hostName, value); }
        }

        public ushort HostPort {
            get { return hostPort; }
            set { SetProperty(ref hostPort, value); }
        }
    }
}