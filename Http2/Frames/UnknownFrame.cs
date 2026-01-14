using System;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class UnknownFrame : FrameBase
    {
        public UnknownFrame(FrameType type, byte[] data)
        {
            Type = type;
            Data = data;
        }

        public override FrameType Type { get; }

        public override int Length => Data.Length;

        public byte[] Data { get; } = Array.Empty<byte>();

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Bytes(Data);
        }
    }
}
