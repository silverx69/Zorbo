using System.Net;
using System.Net.NetworkInformation;

namespace Zorbo.Net
{
    public static class Network
    {
        public static List<IPAddress> GetLocalAddresses() {
            var ips = new List<IPAddress>();
            try {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) {
                    if (n.OperationalStatus != OperationalStatus.Up)
                        continue;
                    foreach (var u in n.GetIPProperties().UnicastAddresses)
                        ips.Add(u.Address);
                }
            }
            catch { }
            return ips;
        }

        public static Task<List<IPAddress>> GetLocalAddressesAsync() {
            return Task.Run(() => GetLocalAddresses());
        }
    }
}
