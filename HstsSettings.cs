using System;

namespace NiL.Http
{
    public class HstsSettings
    {
        public TimeSpan MaxAge;
        public bool IncludeSubDomains;
        public bool Preload;
    }
}
