using System;
using System.Collections.Generic;

namespace NiL.Http.Server
{
    public sealed class HandlersCollection
    {
        private readonly Dictionary<string, List<IHttpHandler>> _specificHandlers = new Dictionary<string, List<IHttpHandler>>();
        private readonly List<IHttpHandler> _commonHandlers = new List<IHttpHandler>();

        public IList<IHttpHandler> CommonHandlers => _commonHandlers;

        public ICollection<string> Domains => _specificHandlers.Keys;

        public void Add(string domain, IHttpHandler handler)
        {
            if (!_specificHandlers.TryGetValue(domain, out var handlers))
                _specificHandlers[domain] = handlers = new List<IHttpHandler>();

            handlers.Add(handler);
        }

        public void Add(IHttpHandler handler)
        {
            _commonHandlers.Add(handler);
        }

        public IList<IHttpHandler> GetHandlers(string domain)
        {
            if (_specificHandlers.TryGetValue(domain, out var handlers))
                return handlers;

            return Array.Empty<IHttpHandler>();
        }

        public void DropDomain(string domain)
        {
            lock (_specificHandlers)
                _specificHandlers.Remove(domain);
        }

        public IEnumerable<IHttpHandler> SuitableForDomain(string domain)
        {
            if (!string.IsNullOrWhiteSpace(domain))
            {
                var specHandlers = GetHandlers(domain);
                for (var i = specHandlers.Count; i-- > 0;)
                    yield return specHandlers[i];
            }

            for (var i = _commonHandlers.Count; i-- > 0;)
                yield return _commonHandlers[i];
        }
    }
}
