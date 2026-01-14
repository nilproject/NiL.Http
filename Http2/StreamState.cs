namespace NiL.Http.Http2
{
    internal enum StreamState
    {
        Idle = 0,
        ReservedLocal,
        ReservedRemote,
        Open,
        HalfClosedLocal,
        HalfClosedRemote,
        Closed,
        Reset,
    }
}
