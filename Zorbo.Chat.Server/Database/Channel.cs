namespace Zorbo.Chat.Server.Database
{
    public class Channel : IEquatable<Channel>
    {
        public ulong Id { get; set; }

        public string Name { get; set; }

        public bool Default { get; set; }

        public DateTime Created { get; set; }

        public ICollection<Message> Messages { get; set; }

        public Channel() { }

        public Channel(string name, bool @default = false) {
            Name = name;
            Default = @default;
        }

        public bool Equals(Channel other) {
            if (other is null)
                return false;
            return other.Id == Id;
        }

        public override bool Equals(object obj) {
            return Equals(obj as Channel);
        }

        public override int GetHashCode() {
            return Id.GetHashCode();
        }

        public static bool operator ==(Channel a, Channel b) {
            if (a is null)
                return b is null;
            return a.Equals(b);
        }

        public static bool operator !=(Channel a, Channel b) {
            if (a is null)
                return b is not null;
            return !a.Equals(b);
        }
    }
}
