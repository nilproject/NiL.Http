using System.Text;

namespace NiL.Http.Server
{
    public enum HttpMetaSide
    {
        Unknown,
        Client,
        Server
    }

    public abstract class HttpMessageMeta
    {
        public StatusCode Status { get; set; }
        public Encoding Encoding { get; set; }
        public string Version { get; set; }
        public string Scheme { get; set; }
        public string Path { get; set; } = string.Empty;
        public string Query { get; set; } = string.Empty;
        public string PathAndQuery => Path + (string.IsNullOrWhiteSpace(Query) ? string.Empty : "?" + Query);
        public string Host { get; set; } = string.Empty;
        public MimeType ContentType { get; set; }
        public long ContentLength { get; set; }
        public HttpMethod Method { get; set; }
        public CookieCollection Cookies { get; }
        public HeaderFields Headers { get; }
        public HttpMetaSide Side { get; }

        protected HttpMessageMeta(HttpMetaSide side)
        {
            Encoding = Encoding.UTF8;
            Cookies = new CookieCollection();
            Headers = new HeaderFields();
            ContentType = MimeType.TextPlain;
            Status = StatusCode.OK;
            Side = side;
        }

        public override string ToString()
            => Method + " " + Path + (string.IsNullOrWhiteSpace(Query) ? string.Empty : "?" + Query);
    }
}