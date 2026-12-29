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

    public enum ShareError : byte
    { 
        Expired,
        InvalidToken,
        InvalidHash
    }

    [ChatMessage(MessageId.SERVER_SHARE_ERROR)]
    public class ServerShareError
    {
        [GuidNotEmpty]
        public Guid Token { get; set; }

        public ShareError Error { get; set; }

        public ServerShareError() { }

        public ServerShareError(Guid token, ShareError error) {
            Token = token;
            Error = error;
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