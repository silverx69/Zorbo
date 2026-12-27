using System.Net;
using System.Text.Json.Serialization;
using Zorbo.Chat.Messages;
using Zorbo.Data;

namespace Zorbo.Chat.Server.Database
{
    public class Profile : ClientProfile, IEquatable<Profile>
    {
        [BinaryIgnore, JsonIgnore]
        public ulong Id { get; set; }

        [BinaryIgnore, JsonIgnore]
        public IPAddress Address { get; set; }

        [BinaryIgnore, JsonIgnore]
        public bool Banned { get; set; }

        [BinaryIgnore, JsonIgnore]
        public bool Muzzled { get; set; }

        [BinaryIgnore, JsonIgnore]
        public DateTime Created { get; set; }

        [BinaryIgnore, JsonIgnore]
        public DateTime Updated { get; set; }

        [BinaryIgnore, JsonIgnore]
        public ICollection<Message> SentMessages { get; set; }

        [BinaryIgnore, JsonIgnore]
        public ICollection<Message> ReceivedMessages { get; set; }

        public Profile() { }

        public Profile(IClientProfile profile) : base(profile) { }

        public bool Equals(Profile other) {
            if (other is null)
                return false;
            return other.Id == Id;
        }

        public override bool Equals(object obj) {
            return Equals(obj as Profile);
        }

        public override int GetHashCode() {
            return Id.GetHashCode();
        }

        public static bool operator ==(Profile a, Profile b) {
            if (a is null)
                return b is null;
            return a.Equals(b);
        }

        public static bool operator !=(Profile a, Profile b) {
            if (a is null)
                return b is not null;
            return !a.Equals(b);
        }
    }
}