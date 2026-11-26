using System.ComponentModel.DataAnnotations;
using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
    public enum ShareStatus : byte 
    {
        Accepted,
        NotAllowed,
        InvalidType,
        InvalidFileSize,
        AlreadyExists,
        InternalError
    }

    [ChatMessage(MessageId.SERVER_SHARE_ACCEPT)]
    public class ServerShareAccept
    {
        [GuidNotEmpty]
        public Guid Token { get; set; }

        public ShareStatus Status { get; set; }

        public ServerShareAccept() { }

        public ServerShareAccept(Guid token, ShareStatus status) {
            Token = token;
            Status = status;
        }
    }

    [ChatMessage(MessageId.SERVER_SHARE_FILE)]
    public class ServerShareFile
    {
        [GuidNotEmpty]
        public Guid Sender { get; set; }

        [Required]
        [StringLength(255)]
        public string Path { get; set; }

        public ServerShareFile() { }

        public ServerShareFile(Guid sender, string path) {
            Sender = sender;
            Path = path;
        }
    }
}