using System;
using System.Collections;
using System.Collections.Generic;

namespace NiL.Http
{
    public sealed class CookieCollection : IList<Cookie>
    {
        private int _count;
        private Cookie[] _cookies;

        public CookieCollection()
        {
            _cookies = new Cookie[1];
        }

        public Cookie this[string name]
        {
            get
            {
                for (var i = 0; i < _count; i++)
                    if (_cookies[i].Name == name)
                        return _cookies[i];

                return null;
            }
        }

        public Cookie this[int index]
        {
            get
            {
                if (index >= _count)
                    throw new IndexOutOfRangeException();

                return _cookies[index];
            }

            set
            {
                if (index >= _count)
                    throw new IndexOutOfRangeException();

                _cookies[index] = value;
            }
        }

        public int Count => _count;

        public bool IsReadOnly => false;

        public void Add(Cookie item)
        {
            if (_count == _cookies.Length)
                Array.Resize(ref _cookies, _cookies.Length * 2);

            _cookies[_count++] = item;
        }

        public void Clear()
        {
            _count = 0;
            Array.Clear(_cookies, 0, _count);
        }

        public bool Contains(Cookie item)
        {
            for (var i = 0; i < _count; i++)
            {
                if (_cookies[i] == item)
                    return true;
            }

            return false;
        }

        public void CopyTo(Cookie[] array, int arrayIndex)
        {
            Array.Copy(_cookies, 0, array, arrayIndex, _count);
        }

        public IEnumerator<Cookie> GetEnumerator()
        {
            for (var i = 0; i < _count; i++)
                yield return _cookies[i];
        }

        public int IndexOf(Cookie item)
        {
            for (var i = 0; i < _count; i++)
            {
                if (_cookies[i] == item)
                    return i;
            }

            return -1;
        }

        public void Insert(int index, Cookie item)
        {
            if (_count == _cookies.Length)
                Array.Resize(ref _cookies, _count * 2);

            for (var i = _count; i > index; i--)
                _cookies[i] = _cookies[i - 1];

            _cookies[index] = item;
            _count++;
        }

        public bool Remove(Cookie item)
        {
            var index = IndexOf(item);
            if (index == -1)
                return false;

            RemoveAt(index);
            return true;
        }

        public void RemoveAt(int index)
        {
            for (var i = index; i < _count - 1; i++)
            {
                _cookies[i] = _cookies[i + 1];
            }

            _count--;
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
