using System;

namespace NiL.Http.Http2.Errors
{
    public class Http2Error : Exception
    {
        public Http2Error(string message, ErrorCode errorCode) : base(message)
        {
            ErrorCode = errorCode;
        }

        public ErrorCode ErrorCode { get; }

        public int LastStreamId { get; internal set; }
    }
}