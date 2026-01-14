using System.IO;
using System.Text;
using NiL.Http.Server;

namespace NiL.Http.Http1
{
    public static class Http1HeaderExtensions
    {
        internal static void WriteToHttp1Stream(this Http1MessageMeta httpMeta, Stream stream, byte[] tempBuffer = null)
        {
            int bytes;
            var metaString = httpMeta.FormatHttp1Meta();
            if (tempBuffer == null || tempBuffer.Length < metaString.Length * 2)
            {
                tempBuffer = Encoding.UTF8.GetBytes(metaString, 0, metaString.Length);
                bytes = tempBuffer.Length;
            }
            else
            {
                bytes = Encoding.UTF8.GetBytes(metaString, 0, metaString.Length, tempBuffer, 0);
            }

            stream.Write(tempBuffer, 0, bytes);
        }

        internal static string GetVariableValue(this HttpMessageMeta requestHeader, string varName)
        {
            return true switch
            {
                true when string.Compare(varName, "host", true) == 0 => requestHeader.Host,
                true when string.Compare(varName, "path", true) == 0 => requestHeader.Path,
                true when string.Compare(varName, "query", true) == 0 => requestHeader.Query,
                true when string.Compare(varName, "pathAndQuery", true) == 0 => requestHeader.PathAndQuery,
                _ => string.Empty,
            };
        }
    }
}
