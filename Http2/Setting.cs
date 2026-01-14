namespace NiL.Http.Http2
{
    public enum Setting : ushort
    {
        Invalid = 0,
        HeaderTableSize = 0x1,
        EnablePush = 0x2,
        MaxConcurrentStreams = 0x3,
        InitialWindowSize = 0x4,
        MaxFrameSize = 0x5,
        MaxHeaderListSize = 0x6,
    }
}
