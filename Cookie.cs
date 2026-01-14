using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace NiL.Http
{
    public sealed class Cookie
    {
        private static bool isCTL(char c)
        {
            return c < 32 || c == 127;
        }

        private static bool isSeparator(char c)
        {
            return c == '(' || c == ')' || c == '<' || c == '>' || c == '@'
                      || c == ',' || c == ';' || c == ':' || c == '\\' || c == '"'
                      || c == '/' || c == '[' || c == ']' || c == '?' || c == '='
                      || c == '{' || c == '}' || c == ' ' || c == '\x9';
        }

        public string Name { get; private set; }
        public string Value { get; private set; }
        public DateTime Expires { get; set; }
        public int MaxAge { get; set; }
        public string Domain { get; set; }
        public string Path { get; set; }
        public bool Secure { get; set; }
        public bool HttpOnly { get; set; }
        public SameSitePolicy SameSite { get; set; }

        private Cookie()
        { }

        public Cookie(string name, string value)
        {
            if (string.IsNullOrWhiteSpace(name) || name.Any(x => isCTL(x) || char.IsWhiteSpace(x)))
                throw new ArgumentException(nameof(name));

            if (value.Any(x => isCTL(x) || char.IsWhiteSpace(x) || x == '"' || x == ',' || x == ';' || x == '\\'))
                throw new ArgumentException(nameof(value));

            Name = name;
            Value = value;
        }

        internal static Cookie CreateUnsafe(string name, string value)
        {
            var result = new Cookie();
            result.Name = name;
            result.Value = value;
            return result;
        }

        public override string ToString()
        {
            var result = new StringBuilder();
            result.Append(Name)
                .Append("=")
                .Append(Value);

            if (Expires != default)
            {
                result.Append("; ")
                    .Append("Expires=")
                    .Append(toHttpDate(Expires));
            }

            if (MaxAge != 0)
            {
                result.Append("; ")
                    .Append("Max-Age=")
                    .Append(MaxAge);
            }

            if (!string.IsNullOrWhiteSpace(Domain))
            {
                result.Append("; ")
                    .Append("Domain=")
                    .Append(Domain);
            }

            if (!string.IsNullOrWhiteSpace(Path))
            {
                result.Append("; ")
                    .Append("Path=")
                    .Append(Path);
            }

            if (Secure)
            {
                result.Append("; ").Append("Secure");
            }

            if (HttpOnly)
            {
                result.Append("; ").Append("HttpOnly");
            }

            if (SameSite != SameSitePolicy.None)
            {
                result.Append("; ").Append("SameSite=").Append(SameSite);
            }

            return result.ToString();
        }

        private string toHttpDate(DateTime date)
        {
            if (date.Kind == DateTimeKind.Local)
                date = date.ToUniversalTime();

            return date.DayOfWeek.ToString().Substring(0, 3)
                + ", " + date.Day.ToString("00")
                + " " + DateTimeFormatInfo.InvariantInfo.GetMonthName(date.Month).Substring(0, 3)
                + " " + date.Year
                + " " + date.Hour.ToString("00") + ":" + date.Minute.ToString("00") + ":" + date.Second.ToString("00")
                + " GMT";
        }
    }
}
