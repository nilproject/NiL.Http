namespace NiL.Http.Http2
{
    public static class Http2Constants
    {
        public static readonly byte[] Preface =
        [
            0x50, 0x52, 0x49, 0x20, 0x2a, 0x20,
            0x48, 0x54, 0x54, 0x50, 0x2f, 0x32,
            0x2e, 0x30, 0x0d, 0x0a, 0x0d, 0x0a,
            0x53, 0x4d, 0x0d, 0x0a, 0x0d, 0x0a
        ];

        public const int InitialWindowSize = 65535;

        public const int FrameHeaderSize = 9;

        public const string StatusPseudoField = ":status";

        public const string MethodPseudoField = ":method";

        public const string SchemePseudoField = ":scheme";

        public const string PathPseudoField = ":path";

        public const string Authority = ":authority";

        public const string ContentLengthField = "content-length";

        public const string ContentTypeField = "content-type";
    }
}