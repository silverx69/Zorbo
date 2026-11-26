using System.Net;

namespace Zorbo
{
    public static class EndPointExtensions
    {
        public static Uri ToUri(this EndPoint endpoint, string scheme) {
            if (endpoint is IPEndPoint)
                return new Uri(string.Format("{0}://{1}", scheme, endpoint));

            var ep = (DnsEndPoint)endpoint;
            return new Uri(string.Format("{0}://{1}:{2}", scheme, ep.Host, ep.Port));
        }

        public static Uri ToUri(this IPEndPoint endpoint, string scheme) {
            return new Uri(string.Format("{0}://{1}", scheme, endpoint));
        }

        public static Uri ToUri(this DnsEndPoint endpoint, string scheme) {
            return new Uri(string.Format("{0}://{1}:{2}", scheme, endpoint.Host, endpoint.Port));
        }
    }
}