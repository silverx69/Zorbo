namespace Zorbo.Net
{
    public sealed class Frame
    {
        public OpCode OpCode { get; set; }

        public bool IsText => OpCode == OpCode.Text;

        public bool IsBinary => OpCode == OpCode.Binary;

        public bool IsMasked { get; set; }

        public bool IsFinal { get; set; } = true;

        public bool Incomplete { get; set; }

        public long Length { get; set; }

        public byte[] Payload { get; set; }

        public long TotalSize { get; set; }

        public Frame() { }

        public Frame(OpCode opcode, int length, byte[] payload, bool masked, bool final = true) {
            OpCode = opcode;
            IsMasked = masked;
            IsFinal = final;
            Length = length;
            Payload = payload;
        }
    }
}