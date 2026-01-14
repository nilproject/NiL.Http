using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public abstract class FrameBase
    {
        public const int HeaderSize = 9;

        public virtual int Length { get; }

        public abstract FrameType Type { get; }

        public virtual FrameFlags Flags { get; set; }

        public int StreamIdentifier { get; set; }

        public virtual void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            writeBuffer.Uint24((uint)Length);
            writeBuffer.Uint8((byte)Type);
            writeBuffer.Uint8((byte)Flags);
            writeBuffer.Uint32((uint)(StreamIdentifier & int.MaxValue));
        }
    }
}
