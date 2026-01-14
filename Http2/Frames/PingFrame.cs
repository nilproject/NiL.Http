using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class PingFrame : FrameBase
    {
        public override FrameType Type => FrameType.Ping;

        public override int Length => sizeof(ulong);

        public ulong Opaque { get; set; }

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Uint64(Opaque);
        }
    }
}
