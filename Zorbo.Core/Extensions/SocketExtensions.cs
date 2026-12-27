using System.Net.Sockets;

namespace Zorbo
{
    public static partial class SocketExtensions
    {
        public static Socket CreateTcp() {
            var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            // disable nagle algorithm
            socket.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.NoDelay, true);
            return socket;
        }

        public static Socket CreateUdp() {
            return new Socket(SocketType.Dgram, ProtocolType.Udp);
        }

        public static void Destroy(this Socket socket) {
            try {
                socket?.Close(30);
                socket?.Dispose();
            }
            catch { }
        }

        public static Task DestroyAsync(this Socket socket) {
            Destroy(socket);
            return Task.CompletedTask;
        }
    }
}