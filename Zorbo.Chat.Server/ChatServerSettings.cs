using System.Net;
using System.Security;
using Zorbo.Chat.Messages;

namespace Zorbo.Chat.Server
{
    public class ChatServerSettings : Observable
    {
        int listenPort = 9999;
        bool autoStart = true;

        IPAddress address = null;
        ServerProfile profile = new();
        CertificateSettings certificate = new();

        public bool AutoStart {
            get { return autoStart; }
            set { SetProperty(ref autoStart, value); }
        }

        public int ListenPort {
            get { return listenPort; }
            set { SetProperty(ref listenPort, value); }
        }

        public IPAddress ListenAddress {
            get { return address; }
            set { SetProperty(ref address, value); }
        }

        public ServerProfile Profile {
            get { return profile; }
            set { SetProperty(ref profile, value); }
        }

        public CertificateSettings Certificate {
            get { return certificate; }
            set { SetProperty(ref certificate, value); }
        }
    }

    public class CertificateSettings : Observable
    {
        string hostname = null;
        string filename = null;
        SecureString password = null;
        
        public string Hostname {
            get { return hostname; }
            set { SetProperty(ref hostname, value); }
        }

        public string Filename {
            get { return filename; }
            set { SetProperty(ref filename, value); }
        }

        public SecureString Password {
            get { return password; }
            set { SetProperty(ref password, value); }
        }
    }
}