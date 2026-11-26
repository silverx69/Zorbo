namespace Zorbo.Net.Messages
{
    public sealed class Ping : ControlMessage
    {
        public Ping() { }
        public Ping(byte[] bytes) : base(bytes) { }

        public static explicit operator Ping(byte[] bytes) => new(bytes);

        public static explicit operator Pong(Ping ping) => new(ping?.Data ?? []);
    }
}