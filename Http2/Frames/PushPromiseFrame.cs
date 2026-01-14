using System;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class PushPromiseFrame : FrameBase
    {
        public override FrameType Type => FrameType.PushPromise;

        public override int Length => sizeof(uint) + HeaderBlockFragment.Length;

        public int PromisedStreamId { get; set; }

        public byte[] HeaderBlockFragment { get; set; } = Array.Empty<byte>();

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Uint32((uint)(PromisedStreamId & int.MaxValue));
            writeBuffer.Bytes(HeaderBlockFragment);
        }
    }
}
