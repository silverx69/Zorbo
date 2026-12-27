using System.ComponentModel.DataAnnotations;
using System.Net;
using Zorbo.Data;
using Zorbo.Data.Annotations;
using Zorbo.Net;
using Zorbo.Net.Messages;

namespace Zorbo.Tests.Net
{
    [Message(55001)]
    public class SampleNetMessage
    {
        [GuidNotEmpty]
        public Guid Id { get; set; }

        [Required]
        [StringLength(32, MinimumLength = 2)]
        public string Content { get; set; }

        public int Sequence { get; set; }
    }

    public class UnannotatedMessage
    {
        public string Text { get; set; } = "hello";
    }

    public class MessagesAndConverterTests
    {
        [Fact]
        public void ControlMessages_ClosePingPongRaw_WorkCorrectly() {
            var defaultClose = new Close();
            Assert.Equal((CloseStatus)0, defaultClose.Status);

            var close = new Close(CloseStatus.NormalClosure);
            Assert.Equal(CloseStatus.NormalClosure, close.Status);

            byte[] data = [1, 2, 3, 4];
            var ping = (Ping)data;
            Assert.Equal(data, ping.Data);

            var pongFromPing = (Pong)ping;
            Assert.Equal(data, pongFromPing.Data);

            var pingFromPong = (Ping)pongFromPing;
            Assert.Equal(data, pingFromPong.Data);

            Ping nullPing = null;
            Pong nullPong = null;
            Assert.Throws<ArgumentNullException>(() => ((Pong)nullPing).Data);
            Assert.Throws<ArgumentNullException>(() => ((Ping)nullPong).Data);

            var pongFromBytes = (Pong)data;
            Assert.Equal(data, pongFromBytes.Data);

            Assert.Throws<ArgumentNullException>(() => new Ping(null));
            Assert.Throws<ArgumentNullException>(() => new Pong(null));
            Assert.Throws<ArgumentNullException>(() => new Raw(null));

            var rawFull = (Raw)data;
            Assert.Same(data, rawFull.Data);
            Assert.Equal(0, rawFull.Index);
            Assert.Equal(4, rawFull.Count);

            var rawSlice = new Raw(data, 1, 2);
            Assert.Same(data, rawSlice.Data);
            Assert.Equal(1, rawSlice.Index);
            Assert.Equal(2, rawSlice.Count);

            var controlResult = new MessageResult(ping);
            Assert.Equal((ushort)0, controlResult.Id);
            Assert.Equal(MessageType.Binary, controlResult.Type);
            Assert.Same(ping, controlResult.Message);
        }

        [Fact]
        public void MessageConversionException_AndSocketEventArgs_ExposeExpectedProperties() {
            var inner = new InvalidOperationException("inner");
            var ex1 = new MessageConversionException("custom");
            var ex2 = new MessageConversionException(inner);
            var ex3 = new MessageConversionException("custom2", inner);

            Assert.Equal("custom", ex1.Message);
            Assert.Same(inner, ex2.InnerException);
            Assert.Contains("Failed to convert message", ex2.Message);
            Assert.Equal("custom2", ex3.Message);
            Assert.Same(inner, ex3.InnerException);

            var ep = new IPEndPoint(IPAddress.Loopback, 5000);
            var recv = new ReceivedEventArgs(55001, "payload", MessageType.Binary, ep);
            Assert.Equal((ushort)55001, recv.Id);
            Assert.Equal(MessageType.Binary, recv.MessageType);
            Assert.Equal(ep, recv.RemoteEndPoint);
            Assert.Equal("payload", recv.MessageAs<string>());
            Assert.Throws<InvalidCastException>(() => recv.MessageAs<int>());

            var reqMeta = HttpHelper.ParseRequestHeaders("POST /api HTTP/1.1\r\nHost: localhost\r\n\r\n");
            using var bodyReader = new ZBinaryReader([1, 2, 3]);
            var httpArgs = new HttpRequestEventArgs(reqMeta, bodyReader);
            Assert.Equal("POST", httpArgs.Method);
            Assert.Equal("api", httpArgs.Resource);
            Assert.Equal("HTTP/1.1", httpArgs.Protocol);
            Assert.Equal("localhost", httpArgs.Headers["HOST"]);
            Assert.Same(bodyReader, httpArgs.Content);

            var exArgs = new ExceptionEventArgs(inner, ep);
            Assert.Same(inner, exArgs.Exception);
            Assert.Equal(ep, exArgs.RemoteEndPoint);

            var rejArgs = new RejectedEventArgs(null, inner);
            Assert.Null(rejArgs.Socket);
            Assert.Same(inner, rejArgs.Exception);

            var accArgs = new AcceptEventArgs(null);
            Assert.Null(accArgs.Socket);

            var dcArgs = new DisconnectEventArgs(CloseStatus.PolicyViolation);
            Assert.Equal(CloseStatus.PolicyViolation, dcArgs.Status);
        }

        [Fact]
        public void MessageValidator_ValidatesAllDataAnnotations() {
            var valid = new SampleNetMessage {
                Id = Guid.NewGuid(),
                Content = "Hello",
                Sequence = 1
            };
            Assert.True(MessageValidator.Validate(valid, out var okResults));
            Assert.Empty(okResults);

            var invalid = new SampleNetMessage {
                Id = Guid.Empty,
                Content = "A", // too short (min 2)
                Sequence = 2
            };
            Assert.False(MessageValidator.Validate(invalid, out var errResults));
            Assert.Equal(2, errResults.Count);
        }

        [Fact]
        public async Task MessageConverter_BinaryRoundTrip_FindMessageType_AndEdgeCases() {
            var converter = new MessageConverter();
            var original = new SampleNetMessage {
                Id = Guid.NewGuid(),
                Content = "Binary Test",
                Sequence = 777
            };

            // Null and unannotated messages are ignored without writing bytes
            using var emptyWriter = new ZBinaryWriter();
            await converter.WriteAsync(emptyWriter, null, MessageType.Binary);
            await converter.WriteAsync(emptyWriter, new UnannotatedMessage(), MessageType.Binary);
            Assert.Equal(0, emptyWriter.Length);

            // Binary write + read round-trip
            using var writer = new ZBinaryWriter();
            await converter.WriteAsync(writer, original, MessageType.Binary);

            using var reader = new ZBinaryReader(await writer.ToArrayAsync());
            var result = await converter.ReadAsync(reader, MessageType.Binary);

            Assert.NotNull(result);
            Assert.Equal((ushort)55001, result.Id);
            Assert.Equal(MessageType.Binary, result.Type);
            var decoded = Assert.IsType<SampleNetMessage>(result.Message);
            Assert.Equal(original.Id, decoded.Id);
            Assert.Equal(original.Content, decoded.Content);
            Assert.Equal(original.Sequence, decoded.Sequence);

            // Unknown binary ID returns null
            using var unknownWriter = new ZBinaryWriter();
            unknownWriter.Write((ushort)64999);
            using var unknownReader = new ZBinaryReader(unknownWriter.ToArray());
            Assert.Null(await converter.ReadAsync(unknownReader, MessageType.Binary));
        }

        /// <summary>
        /// BUG: Fixed.
        /// </summary>
        [Fact]
        public async Task MessageConverter_TextRoundTrip_ShouldDeserializeWrittenJsonMessage() {
            var converter = new MessageConverter();
            var original = new SampleNetMessage {
                Id = Guid.NewGuid(),
                Content = "Text Test",
                Sequence = 123
            };

            using var writer = new ZBinaryWriter();
            await converter.WriteAsync(writer, original, MessageType.Text);

            using var reader = new ZBinaryReader(await writer.ToArrayAsync());
            var result = await converter.ReadAsync(reader, MessageType.Text);

            Assert.NotNull(result);
            Assert.Equal((ushort)55001, result.Id);
            Assert.Equal(MessageType.Text, result.Type);
            var decoded = Assert.IsType<SampleNetMessage>(result.Message);
            Assert.Equal(original.Id, decoded.Id);
            Assert.Equal(original.Content, decoded.Content);
            Assert.Equal(original.Sequence, decoded.Sequence);
        }
    }
}
