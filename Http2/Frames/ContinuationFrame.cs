using System;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class ContinuationFrame : FrameBase
    {
        public override FrameType Type => FrameType.Continuation;

        public override int Length => HeaderBlockFragment.Count;

        public ArraySegment<byte> HeaderBlockFragment { get; set; } = Array.Empty<byte>();

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Bytes(HeaderBlockFragment);
        }
    }
}
