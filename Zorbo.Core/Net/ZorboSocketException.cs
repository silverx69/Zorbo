namespace Zorbo.Net
{
    public class ZorboSocketException : Exception
    {
        public CloseStatus CloseStatus {
            get;
            private set;
        }

        public ZorboSocketException(CloseStatus status)
            : base() {
            CloseStatus = status;
        }

        public ZorboSocketException(CloseStatus status, string message)
            : base(message) {
            CloseStatus = status;
        }

        public ZorboSocketException(CloseStatus status, string message, Exception innerException)
            : base(message, innerException) {
            CloseStatus = status;
        }
    }
}