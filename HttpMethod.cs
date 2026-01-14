using System;

namespace NiL.Http
{
    public struct HttpMethod
    {
        public static readonly HttpMethod Get = new HttpMethod("GET");
        public static readonly HttpMethod Head = new HttpMethod("HEAD");
        public static readonly HttpMethod Post = new HttpMethod("POST");
        public static readonly HttpMethod Put = new HttpMethod("PUT");
        public static readonly HttpMethod Delete = new HttpMethod("DELETE");
        public static readonly HttpMethod Options = new HttpMethod("OPTIONS");
        public static readonly HttpMethod Trace = new HttpMethod("TRACE");
        public static readonly HttpMethod Patch = new HttpMethod("PATCH");

        public HttpMethod(string method)
        {
            Method = method;
        }

        public readonly string Method;

        public override string ToString()
        {
            return Method;
        }

        public override bool Equals(object obj)
        {
            return obj is HttpMethod method &&
                   Method == method.Method;
        }

        public static bool operator ==(HttpMethod left, HttpMethod right)
        {
            return left.Method == right.Method;
        }

        public static bool operator !=(HttpMethod left, HttpMethod right)
        {
            return left.Method != right.Method;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Method);
        }
    }
}
