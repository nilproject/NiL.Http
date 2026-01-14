using System;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class HeadersFrame : FrameBase
    {
        public override FrameType Type => FrameType.Headers;

        public override FrameFlags Flags
        {
            get => base.Flags | (StreamDependency != 0 || ExclusivePriority ? FrameFlags.Priority : 0);
            set => base.Flags = value;
        }

        public override int Length => ((Flags & FrameFlags.Priority) != 0 ? sizeof(int) + sizeof(bool) : 0) + HeaderBlockFragment.Count;

        public bool ExclusivePriority { get; set; } // merged with StreamDependency

        public int StreamDependency { get; set; }

        public byte Weight { get; set; }

        public ArraySegment<byte> HeaderBlockFragment { get; set; } = Array.Empty<byte>();

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            if ((Flags & FrameFlags.Priority) != 0)
            {
                writeBuffer.Uint32((uint)StreamDependency | (ExclusivePriority ? 0x8000_0000 : 0));
                writeBuffer.Uint8(Weight);
            }

            writeBuffer.Bytes(HeaderBlockFragment);
        }
    }
}
