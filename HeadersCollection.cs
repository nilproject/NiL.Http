using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace NiL.Http
{
    public sealed class HeaderFields :
        IEnumerable<KeyValuePair<string, string>>,
        IReadOnlyCollection<KeyValuePair<string, string>>
    {
        private readonly Dictionary<string, List<string>> _headers;

        public string Connection
        {
            get
            {
                var key = "connection";
                return GetLastOrDefault(key);
            }

            set
            {
                var key = "connection";
                DropAndSet(value, key);
            }
        }

        public string CacheControl
        {
            get => GetLastOrDefault("Cache-Control");
            set => DropAndSet("Cache-Control", value);
        }

        public DateTime LastModified
        {
            get
            {
                var value = GetLastOrDefault("Last-Modified");
                return value != null ? DateTime.Parse(value) : default;
            }

            set => DropAndSet("Last-Modified", formatLastModified(value));
        }

        public int Count => _headers.Sum(x => x.Value.Count);

        public string this[string key]
        {
            get => GetLastOrDefault(key);
            set
            {
                if (string.Compare(key, "set-cookie", StringComparison.OrdinalIgnoreCase) == 0)
                    Add(key, value);
                else
                    DropAndSet(key, value);
            }
        }

        public HeaderFields()
        {
            _headers = new(StringComparer.OrdinalIgnoreCase);
        }

        public void DropAndSet(string key, string value)
        {
            Remove(key);
            Add(key, value);
        }

        public string GetLastOrDefault(string key)
        {
            if (!TryGet(key, out var values))
                return default;

            return values[values.Count - 1];
        }

        public void Add(string name, string value)
        {
            name = name.ToLowerInvariant();

            if (!_headers.TryGetValue(name, out var values))
                _headers[name] = values = new List<string>();

            values.Add(value);
        }

        public IReadOnlyList<string> Get(string name)
        {
            if (TryGet(name, out var values))
                return values;

            return Array.Empty<string>();
        }

        public bool Remove(string name) => _headers.Remove(name.ToLowerInvariant());

        public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
        {
            foreach (var header in _headers)
            {
                foreach (var value in header.Value)
                {
                    yield return new KeyValuePair<string, string>(header.Key, value);
                }
            }
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public bool TryGet(string key, out IReadOnlyList<string> values)
        {
            var result = _headers.TryGetValue(key.ToLowerInvariant(), out var list);
            values = list;
            return result;
        }

        private readonly static string[] _Months = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];
        private static string formatLastModified(DateTime dateTime, TimeSpan bias = default)
        {
            var time = dateTime;
            return time.ToUniversalTime().ToString("dd $ yyyy HH:mm:ss").Replace("$", _Months[time.Month - 1]) + " GMT";
        }
    }
}
