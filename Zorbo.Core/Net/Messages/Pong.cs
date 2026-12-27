namespace Zorbo.Net.Messages
{
    public sealed class Pong : ControlMessage
    {
        public Pong() { }
        public Pong(byte[] bytes) : base(bytes) { }

        public static explicit operator Pong(byte[] bytes) 
            => new(bytes);

        public static explicit operator Ping(Pong pong) {
            ArgumentNullException.ThrowIfNull(pong, nameof(pong));
            return new Ping(pong.Data);
        }
    }
}