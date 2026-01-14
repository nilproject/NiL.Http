using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class PriorityFrame : FrameBase
    {
        public override FrameType Type => FrameType.Priority;

        public override int Length => sizeof(int) + sizeof(byte);

        public bool ExclusivePriority { get; set; } // merged with StreamDependency

        public int StreamDependency { get; set; }

        public byte Weight { get; set; }

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Uint32((uint)StreamDependency | (ExclusivePriority ? 0x8000_0000 : 0));
            writeBuffer.Uint8(Weight);
        }
    }
}
