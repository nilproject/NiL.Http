using System;

namespace NiL.Http.Http2.Frames
{
    [Flags]
    public enum FrameFlags : byte
    {
        None = 0,
        Ack = 0x1,
        EndStream = 0x1,
        EndHeaders = 0x4,
        Padded = 0x8,
        Priority = 0x20,
    }
}