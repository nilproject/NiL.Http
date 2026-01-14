using System;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class DataFrame : FrameBase
    {
        public override FrameType Type => FrameType.Data;

        public override int Length => Data.Count;

        public ArraySegment<byte> Data { get; set; } = Array.Empty<byte>();

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Bytes(Data);
        }

        public void WriteHeaderTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);
        }
    }
}
