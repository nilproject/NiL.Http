using System;
using System.Linq;
using NiL.Tools;

namespace NiL.Http
{
    public struct MimeType
    {
        private static readonly MimeType[] _knownMimeTypes;
        public static readonly MimeType TextPlain = new MimeType("text/plain");
        public static readonly MimeType TextHtml = new MimeType("text/html");
        public static readonly MimeType Css = new MimeType("text/css");
        public static readonly MimeType JavaScript = new MimeType("text/javascript");
        public static readonly MimeType Json = new MimeType("application/json");
        public static readonly MimeType Binary = new MimeType("application/octet-stream");
        public static readonly MimeType Svg = new MimeType("image/svg+xml");
        public static readonly MimeType Jfif = new MimeType("image/jpeg", [0xff, 0xd8, 0xff, 0xe0, 0x00, 0x10, 0x4a, 0x46]);
        public static readonly MimeType Jpeg = new MimeType("image/jpeg", [0xff, 0xd8, 0xff, 0xee]);
        public static readonly MimeType Exif = new MimeType("image/jpeg", [0xff, 0xd8, 0xff, 0xe1]);
        public static readonly MimeType Png = new MimeType("image/png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        public readonly string Type;

        public readonly ReadOnlyMemory<byte> MagicBytes;

        public MimeType(string type, byte[] magicBytes = null)
        {
            Type = type;
            MagicBytes = magicBytes;
        }

        static MimeType()
        {
            _knownMimeTypes = typeof(MimeType)
                .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Where(x => x.FieldType == typeof(MimeType))
                .Select(x => (MimeType)x.GetValue(null))
                .ToArray();
        }

        public static MimeType DetectType(byte[] buffer)
        {
            foreach (var mimeType in _knownMimeTypes)
                if (mimeType.MagicBytes.Length > 0 && ArrayTools.StartsWith(buffer, mimeType.MagicBytes.Span))
                    return mimeType;

            return Binary;
        }

        public override string ToString()
        {
            return Type;
        }

        public static MimeType GetMimeByFileExtension(string extension)
        {
            for (var i = 0; i < extension.Length; i++)
            {
                if (extension[i] < 'a' || extension[i] > 'z')
                {
                    extension = extension.ToLowerInvariant();
                    break;
                }
            }

            var mime = extension switch
            {
                ".html" => TextHtml,
                ".css" => Css,
                ".js" => JavaScript,
                ".json" => Json,
                ".bin" => Binary,
                ".svg" => Svg,
                _ => TextPlain,
            };

            return mime;
        }

        public bool Equals(MimeType obj)
        {
            return Type == obj.Type;
        }

        public override bool Equals(object obj)
        {
            return obj is MimeType type &&
                   Type == type.Type;
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Type);
        }
    }
}
