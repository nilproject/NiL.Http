using System;

namespace NiL.Http
{
    public class StreamHasBeenResetException : Exception
    {
        public StreamHasBeenResetException(string message) : base(message)
        {
        }
    }
}
