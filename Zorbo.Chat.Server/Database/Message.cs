using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection.Metadata.Ecma335;

namespace Zorbo.Chat.Server.Database
{
    public enum DbMessageType 
    {
        Announce,
        Public,
        Emote,
        Private
    }

    public class Message : IEquatable<Message>
    {
        public ulong Id { get; set; }

        public ulong? ChannelId { get; set; }

        [ForeignKey(nameof(ChannelId))]
        public Channel Channel { get; set; }

        public DbMessageType Type { get; set; }

        public ulong? SenderId { get; set; }

        [ForeignKey(nameof(SenderId))]
        public Profile Sender { get; set; }

        public ulong? ReceiverId { get; set; }

        [ForeignKey(nameof(ReceiverId))]
        public Profile Receiver { get; set; }

        public string Content { get; set; }

        public DateTime Created { get; set; }

        public DateTime Updated { get; set; }

        public bool Equals(Message other) {
            if (other is null)
                return false;
            return other.Id == Id;
        }

        public override bool Equals(object obj) {
            return Equals(obj as Message);
        }

        public override int GetHashCode() {
            return Id.GetHashCode();
        }

        public static bool operator ==(Message a, Message b) {
            if (a is null)
                return b is null;
            return a.Equals(b);
        }

        public static bool operator !=(Message a, Message b) {
            if (a is null)
                return b is not null;
            return !a.Equals(b);
        }
    }
}