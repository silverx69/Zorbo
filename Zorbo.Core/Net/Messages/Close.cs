namespace Zorbo.Net.Messages
{
    public sealed class Close : ControlMessage
    {
        public CloseStatus Status { get; private set; }

        public Close() { }

        public Close(CloseStatus status) { Status = status; }
    }
}