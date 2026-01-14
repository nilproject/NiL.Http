using System;

namespace NiL.Http.Http2
{
    [Flags]
    public enum PseudoField
    {
        Status = 1,
        Method = 2,
        Scheme = 4,
        Path = 8,
        Authority = 16,
    }
}
