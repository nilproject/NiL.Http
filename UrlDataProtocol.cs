using System;
using System.Text;
using System.Web;

namespace NiL.Http
{
    public static class UrlDataProtocol
    {
        public sealed class DecodeResult
        {
            public string MIME { get; internal set; }
            public byte[] Data { get; internal set; }
        }

        public static DecodeResult DecodeFile(string dataUri)
        {
            if (!dataUri.StartsWith("data:"))
                throw new ArgumentException("dataUri not represent valid data protocol.");

            int index = 5;
            StringBuilder temp = new StringBuilder();
            while (dataUri[index] != ';')
                temp.Append(dataUri[index++]);
            
            do index++; while (char.IsWhiteSpace(dataUri[index]));
            
            string mime = temp.ToString();
            temp.Length = 0;
            while (dataUri[index] != '=' && dataUri[index] != ',' && dataUri[index] != ';')
                temp.Append(dataUri[index++]);
            
            switch (temp.ToString().Trim())
            {
                case "charset":
                    {
                        do index++; while (char.IsWhiteSpace(dataUri[index]));
                        temp.Length = 0;
                        while (dataUri[index] != '=' && dataUri[index] != ',' && dataUri[index] != ';')
                            temp.Append(dataUri[index++]);
                        var encoding = Encoding.GetEncoding(temp.ToString());
                        if (dataUri[index] != ',')
                            throw new NotImplementedException();
                        var data = encoding.GetBytes(HttpUtility.UrlDecode(dataUri.Substring(index + 1), encoding));
                        return new DecodeResult { Data = data, MIME = mime };
                    }

                case "base64":
                    {
                        if (dataUri[index] != ',')
                            throw new NotImplementedException();
                        do index++; while (char.IsWhiteSpace(dataUri[index]));
                        var data = Convert.FromBase64String(dataUri.Substring(index));
                        return new DecodeResult { Data = data, MIME = mime };
                    }
                
                default:
                    throw new NotImplementedException();
            }
        }
    }
}
