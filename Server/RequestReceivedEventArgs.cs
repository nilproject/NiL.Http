using System;

namespace NiL.Http.Server
{
    internal class RequestReceivedEventArgs : EventArgs
    {
        public RequestReceivedEventArgs(RequestContext requestContext)
        {
            RequestContext = requestContext ?? throw new ArgumentNullException(nameof(requestContext));
        }

        public RequestContext RequestContext { get; }
    }
}
