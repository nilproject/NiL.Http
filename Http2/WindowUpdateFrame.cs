using NiL.Http.Http2.Frames;
using NiL.Tools;

namespace NiL.Http.Http2
{
    public sealed class WindowUpdateFrame : FrameBase
    {
        public override FrameType Type => FrameType.WindowUpdate;

        public override int Length => sizeof(int);

        public int WindowSizeIncrement { get; set; }

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Uint32((uint)WindowSizeIncrement);
        }
    }
}
