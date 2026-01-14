using NiL.Http.Http2.Errors;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class ResetFrame : FrameBase
    {
        public override FrameType Type => FrameType.Reset;

        public override int Length => sizeof(uint);

        public ErrorCode ErrorCode { get; set; }

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Uint32((uint)ErrorCode);
        }
    }
}
