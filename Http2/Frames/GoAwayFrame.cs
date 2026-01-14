using System;
using NiL.Http.Http2.Errors;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class GoAwayFrame : FrameBase
    {
        public override FrameType Type => FrameType.GoAway;

        public override int Length => sizeof(int) + sizeof(uint) + AdditionalDebugData.Length;

        public int LastStreamId { get; set; }

        public ErrorCode ErrorCode { get; set; }

        public byte[] AdditionalDebugData { get; set; } = Array.Empty<byte>();

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            writeBuffer.Uint32((uint)LastStreamId & int.MaxValue);
            writeBuffer.Uint32((uint)ErrorCode);
            writeBuffer.Bytes(AdditionalDebugData);
        }
    }
}
