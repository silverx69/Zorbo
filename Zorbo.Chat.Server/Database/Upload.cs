namespace Zorbo.Chat.Server.Database
{
    public class Upload : IEquatable<Upload>
    {
        public ulong Id { get; set; }

        public string MimeType { get; set; }

        public string FileHash { get; set; }

        public string FileName { get; set; }

        public DateTime Created { get; set; }

        public bool Equals(Upload other) {
            if (other is null)
                return false;
            return other.Id == Id;
        }

        public override bool Equals(object obj) {
            return Equals(obj as Upload);
        }

        public override int GetHashCode() {
            return Id.GetHashCode();
        }

        public static bool operator ==(Upload a, Upload b) {
            if (a is null)
                return b is null;
            return a.Equals(b);
        }

        public static bool operator !=(Upload a, Upload b) {
            if (a is null)
                return b is not null;
            return !a.Equals(b);
        }
    }
}