using System.ComponentModel.DataAnnotations;
using Zorbo.Data.Annotations;

namespace Zorbo.Chat.Messages
{
[ChatMessage(MessageId.CLIENT_SHARE_START)]
public class ClientShareStart
{
    [GuidNotEmpty]
    public Guid Token { get; set; }

    [Required]
    [StringLength(64, MinimumLength = 1)]
    public string MimeType { get; set; }

    public long FileSize { get; set; }

    [Required]
    [StringLength(64, MinimumLength = 1)]
    public string FileHash { get; set; }
}

    [ChatMessage(MessageId.CLIENT_SHARE_CHUNK)]
    public class ClientShareChunk
    {
        [GuidNotEmpty]
        public Guid Token { get; set; }

        public Memory<byte> Content { get; set; }
    
        public ClientShareChunk() { }

        public ClientShareChunk(Guid token, Memory<byte> content) {
            Token = token;
            Content = content;
        }
    }
}
