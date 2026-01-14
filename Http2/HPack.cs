using System;
using System.Collections.Generic;
using System.Linq;
using NiL.Tools;

namespace NiL.Http.Http2
{
    public sealed class HPack
    {
        private static readonly long[] _huffmanTable =
        [
            0x1ff8 << (32 - 13), 0x7fffd8 << (32 - 23), 0xfffffe2 << (32 - 28), 0xfffffe3 << (32 - 28), 0xfffffe4 << (32 - 28), 0xfffffe5 << (32 - 28), 0xfffffe6 << (32 - 28), 0xfffffe7 << (32 - 28),
            0xfffffe8 << (32 - 28), 0xffffea << (32 - 24), 0x3ffffffc << (32 - 30), 0xfffffe9 << (32 - 28), 0xfffffea << (32 - 28), 0x3ffffffd << (32 - 30), 0xfffffeb << (32 - 28), 0xfffffec << (32 - 28),
            0xfffffed << (32 - 28), 0xfffffee << (32 - 28), 0xfffffef << (32 - 28), 0xffffff0 << (32 - 28), 0xffffff1 << (32 - 28), 0xffffff2 << (32 - 28), 0x3ffffffe << (32 - 30), 0xffffff3 << (32 - 28),
            0xffffff4 << (32 - 28), 0xffffff5 << (32 - 28), 0xffffff6 << (32 - 28), 0xffffff7 << (32 - 28), 0xffffff8 << (32 - 28), 0xffffff9 << (32 - 28), 0xffffffa << (32 - 28), 0xffffffb << (32 - 28),
            0x14 << (32 - 6), 0x3f8 << (32 - 10), 0x3f9 << (32 - 10), 0xffa << (32 - 12), 0x1ff9 << (32 - 13), 0x15 << (32 - 6), 0xf8 << (32 - 8), 0x7fa << (32 - 11), 0x3fa << (32 - 10), 0x3fb << (32 - 10),
            0xf9 << (32 - 8), 0x7fb << (32 - 11), 0xfa << (32 - 8), 0x16 << (32 - 6), 0x17 << (32 - 6), 0x18 << (32 - 6), 0x0 << (32 - 5), 0x1 << (32 - 5), 0x2 << (32 - 5), 0x19 << (32 - 6), 0x1a << (32 - 6),
            0x1b << (32 - 6), 0x1c << (32 - 6), 0x1d << (32 - 6), 0x1e << (32 - 6), 0x1f << (32 - 6), 0x5c << (32 - 7), 0xfb << (32 - 8), 0x7ffc << (32 - 15), 0x20 << (32 - 6), 0xffb << (32 - 12),
            0x3fc << (32 - 10), 0x1ffa << (32 - 13), 0x21 << (32 - 6), 0x5d << (32 - 7), 0x5e << (32 - 7), 0x5f << (32 - 7), 0x60 << (32 - 7), 0x61 << (32 - 7), 0x62 << (32 - 7), 0x63 << (32 - 7),
            0x64 << (32 - 7), 0x65 << (32 - 7), 0x66 << (32 - 7), 0x67 << (32 - 7), 0x68 << (32 - 7), 0x69 << (32 - 7), 0x6a << (32 - 7), 0x6b << (32 - 7), 0x6c << (32 - 7), 0x6d << (32 - 7), 0x6e << (32 - 7),
            0x6f << (32 - 7), 0x70 << (32 - 7), 0x71 << (32 - 7), 0x72 << (32 - 7), 0xfc << (32 - 8), 0x73 << (32 - 7), 0xfd << (32 - 8), 0x1ffb << (32 - 13), 0x7fff0 << (32 - 19), 0x1ffc << (32 - 13),
            0x3ffc << (32 - 14), 0x22 << (32 - 6), 0x7ffd << (32 - 15), 0x3 << (32 - 5), 0x23 << (32 - 6), 0x4 << (32 - 5), 0x24 << (32 - 6), 0x5 << (32 - 5), 0x25 << (32 - 6), 0x26 << (32 - 6),
            0x27 << (32 - 6), 0x6 << (32 - 5), 0x74 << (32 - 7), 0x75 << (32 - 7), 0x28 << (32 - 6), 0x29 << (32 - 6), 0x2a << (32 - 6), 0x7 << (32 - 5), 0x2b << (32 - 6), 0x76 << (32 - 7), 0x2c << (32 - 6),
            0x8 << (32 - 5), 0x9 << (32 - 5), 0x2d << (32 - 6), 0x77 << (32 - 7), 0x78 << (32 - 7), 0x79 << (32 - 7), 0x7a << (32 - 7), 0x7b << (32 - 7), 0x7ffe << (32 - 15), 0x7fc << (32 - 11),
            0x3ffd << (32 - 14), 0x1ffd << (32 - 13), 0xffffffc << (32 - 28), 0xfffe6 << (32 - 20), 0x3fffd2 << (32 - 22), 0xfffe7 << (32 - 20), 0xfffe8 << (32 - 20), 0x3fffd3 << (32 - 22), 0x3fffd4 << (32 - 22),
            0x3fffd5 << (32 - 22), 0x7fffd9 << (32 - 23), 0x3fffd6 << (32 - 22), 0x7fffda << (32 - 23), 0x7fffdb << (32 - 23), 0x7fffdc << (32 - 23), 0x7fffdd << (32 - 23), 0x7fffde << (32 - 23), 0xffffeb << (32 - 24),
            0x7fffdf << (32 - 23), 0xffffec << (32 - 24), 0xffffed << (32 - 24), 0x3fffd7 << (32 - 22), 0x7fffe0 << (32 - 23), 0xffffee << (32 - 24), 0x7fffe1 << (32 - 23), 0x7fffe2 << (32 - 23), 0x7fffe3 << (32 - 23),
            0x7fffe4 << (32 - 23), 0x1fffdc << (32 - 21), 0x3fffd8 << (32 - 22), 0x7fffe5 << (32 - 23), 0x3fffd9 << (32 - 22), 0x7fffe6 << (32 - 23), 0x7fffe7 << (32 - 23), 0xffffef << (32 - 24), 0x3fffda << (32 - 22),
            0x1fffdd << (32 - 21), 0xfffe9 << (32 - 20), 0x3fffdb << (32 - 22), 0x3fffdc << (32 - 22), 0x7fffe8 << (32 - 23), 0x7fffe9 << (32 - 23), 0x1fffde << (32 - 21), 0x7fffea << (32 - 23), 0x3fffdd << (32 - 22),
            0x3fffde << (32 - 22), 0xfffff0 << (32 - 24), 0x1fffdf << (32 - 21), 0x3fffdf << (32 - 22), 0x7fffeb << (32 - 23), 0x7fffec << (32 - 23), 0x1fffe0 << (32 - 21), 0x1fffe1 << (32 - 21), 0x3fffe0 << (32 - 22),
            0x1fffe2 << (32 - 21), 0x7fffed << (32 - 23), 0x3fffe1 << (32 - 22), 0x7fffee << (32 - 23), 0x7fffef << (32 - 23), 0xfffea << (32 - 20), 0x3fffe2 << (32 - 22), 0x3fffe3 << (32 - 22), 0x3fffe4 << (32 - 22),
            0x7ffff0 << (32 - 23), 0x3fffe5 << (32 - 22), 0x3fffe6 << (32 - 22), 0x7ffff1 << (32 - 23), 0x3ffffe0 << (32 - 26), 0x3ffffe1 << (32 - 26), 0xfffeb << (32 - 20), 0x7fff1 << (32 - 19), 0x3fffe7 << (32 - 22),
            0x7ffff2 << (32 - 23), 0x3fffe8 << (32 - 22), 0x1ffffec << (32 - 25), 0x3ffffe2 << (32 - 26), 0x3ffffe3 << (32 - 26), 0x3ffffe4 << (32 - 26), 0x7ffffde << (32 - 27), 0x7ffffdf << (32 - 27), 0x3ffffe5 << (32 - 26),
            0xfffff1 << (32 - 24), 0x1ffffed << (32 - 25), 0x7fff2 << (32 - 19), 0x1fffe3 << (32 - 21), 0x3ffffe6 << (32 - 26), 0x7ffffe0 << (32 - 27), 0x7ffffe1 << (32 - 27), 0x3ffffe7 << (32 - 26), 0x7ffffe2 << (32 - 27),
            0xfffff2 << (32 - 24), 0x1fffe4 << (32 - 21), 0x1fffe5 << (32 - 21), 0x3ffffe8 << (32 - 26), 0x3ffffe9 << (32 - 26), 0xffffffd << (32 - 28), 0x7ffffe3 << (32 - 27), 0x7ffffe4 << (32 - 27), 0x7ffffe5 << (32 - 27),
            0xfffec << (32 - 20), 0xfffff3 << (32 - 24), 0xfffed << (32 - 20), 0x1fffe6 << (32 - 21), 0x3fffe9 << (32 - 22), 0x1fffe7 << (32 - 21), 0x1fffe8 << (32 - 21), 0x7ffff3 << (32 - 23), 0x3fffea << (32 - 22),
            0x3fffeb << (32 - 22), 0x1ffffee << (32 - 25), 0x1ffffef << (32 - 25), 0xfffff4 << (32 - 24), 0xfffff5 << (32 - 24), 0x3ffffea << (32 - 26), 0x7ffff4 << (32 - 23), 0x3ffffeb << (32 - 26), 0x7ffffe6 << (32 - 27),
            0x3ffffec << (32 - 26), 0x3ffffed << (32 - 26), 0x7ffffe7 << (32 - 27), 0x7ffffe8 << (32 - 27), 0x7ffffe9 << (32 - 27), 0x7ffffea << (32 - 27), 0x7ffffeb << (32 - 27), 0xffffffe << (32 - 28), 0x7ffffec << (32 - 27),
            0x7ffffed << (32 - 27), 0x7ffffee << (32 - 27), 0x7ffffef << (32 - 27), 0x7fffff0 << (32 - 27), 0x3ffffee << (32 - 26), 0x3fffffff << (32 - 30),
        ];

        private static readonly KeyValuePair<uint, ushort>[] _huffmanTree =
            _huffmanTable.Select((x, i) => new KeyValuePair<uint, ushort>((uint)x, (ushort)i)).OrderBy(x => x.Key).ToArray();

        private static readonly KeyValuePair<string, string>[] _staticTable =
        [
            new KeyValuePair<string, string>(":authority", null),
            new KeyValuePair<string, string>(":method", "GET"),
            new KeyValuePair<string, string>(":method", "POST"),
            new KeyValuePair<string, string>(":path", "/"),
            new KeyValuePair<string, string>(":path", "/index.html"),
            new KeyValuePair<string, string>(":scheme", "http"),
            new KeyValuePair<string, string>(":scheme", "https"),
            new KeyValuePair<string, string>(":status", "200"),
            new KeyValuePair<string, string>(":status", "204"),
            new KeyValuePair<string, string>(":status", "206"),
            new KeyValuePair<string, string>(":status", "304"),
            new KeyValuePair<string, string>(":status", "400"),
            new KeyValuePair<string, string>(":status", "404"),
            new KeyValuePair<string, string>(":status", "500"),
            new KeyValuePair<string, string>("accept-charset", null),
            new KeyValuePair<string, string>("accept-encoding", "gzip, deflate"),
            new KeyValuePair<string, string>("accept-language", null),
            new KeyValuePair<string, string>("accept-ranges", null),
            new KeyValuePair<string, string>("accept", null),
            new KeyValuePair<string, string>("access-control-allow-origin", null),
            new KeyValuePair<string, string>("age", null),
            new KeyValuePair<string, string>("allow", null),
            new KeyValuePair<string, string>("authorization", null),
            new KeyValuePair<string, string>("cache-control", null),
            new KeyValuePair<string, string>("content-disposition", null),
            new KeyValuePair<string, string>("content-encoding", null),
            new KeyValuePair<string, string>("content-language", null),
            new KeyValuePair<string, string>("content-length", null),
            new KeyValuePair<string, string>("content-location", null),
            new KeyValuePair<string, string>("content-range", null),
            new KeyValuePair<string, string>("content-type", null),
            new KeyValuePair<string, string>("cookie", null),
            new KeyValuePair<string, string>("date", null),
            new KeyValuePair<string, string>("etag", null),
            new KeyValuePair<string, string>("expect", null),
            new KeyValuePair<string, string>("expires", null),
            new KeyValuePair<string, string>("from", null),
            new KeyValuePair<string, string>("host", null),
            new KeyValuePair<string, string>("if-match", null),
            new KeyValuePair<string, string>("if-modified-since", null),
            new KeyValuePair<string, string>("if-none-match", null),
            new KeyValuePair<string, string>("if-range", null),
            new KeyValuePair<string, string>("if-unmodified-since", null),
            new KeyValuePair<string, string>("last-modified", null),
            new KeyValuePair<string, string>("link", null),
            new KeyValuePair<string, string>("location", null),
            new KeyValuePair<string, string>("max-forwards", null),
            new KeyValuePair<string, string>("proxy-authenticate", null),
            new KeyValuePair<string, string>("proxy-authorization", null),
            new KeyValuePair<string, string>("range", null),
            new KeyValuePair<string, string>("referer", null),
            new KeyValuePair<string, string>("refresh", null),
            new KeyValuePair<string, string>("retry-after", null),
            new KeyValuePair<string, string>("server", null),
            new KeyValuePair<string, string>("set-cookie", null),
            new KeyValuePair<string, string>("strict-transport-security", null),
            new KeyValuePair<string, string>("transfer-encoding", null),
            new KeyValuePair<string, string>("user-agent", null),
            new KeyValuePair<string, string>("vary", null),
            new KeyValuePair<string, string>("via", null),
            new KeyValuePair<string, string>("www-authenticate", null),
        ];

        private static readonly KeyValuePair<(string key, string value), int>[] _indexedKeyValuesProto
            = _staticTable.Select((x, i) => new KeyValuePair<(string, string), int>((x.Key, x.Value), -(i + 1))).ToArray();

        private static readonly KeyValuePair<string, int>[] _indexedKeysProto
            = _staticTable.Select((x, i) => new KeyValuePair<string, int>(x.Key, -(i + 1))).GroupBy(x => x.Key).Select(x => new KeyValuePair<string, int>(x.Key, x.Max(x => x.Value))).ToArray();

        private int _dynamicTableTotalAdd;
        private int _dynamicTableDropIndex;
        private int _dynamicTableInsertIndex;
        private KeyValuePair<string, string>[] _dynamicTable = new KeyValuePair<string, string>[4];

        private readonly Dictionary<(string key, string value), int> _indexedKeyValues = new Dictionary<(string key, string value), int>(_indexedKeyValuesProto);

        private readonly Dictionary<string, int> _indexedKeys = new Dictionary<string, int>(_indexedKeysProto);

        public HPack(int itemOverhead = 32)
        {
            ItemOverhead = itemOverhead;
        }

        public int MaxDynamicTableSize { get; set; } = 4096;
        public int RealDynamicTableSize { get; private set; }

        public int RealDynamicTableLength
        {
            get;
            //{
            //    if (_dynamicTable.Length == 0)
            //        return 0;

            //    if (_dynamicTableInsertIndex == _dynamicTableDropIndex && _dynamicTable[_dynamicTableInsertIndex].Key != null)
            //        return _dynamicTable.Length;

            //    return (_dynamicTable.Length + _dynamicTableInsertIndex - _dynamicTableDropIndex) % _dynamicTable.Length;
            //}

            private set;
        }

        public int DynamicTableLength
        {
            get => _dynamicTable.Length;
            set
            {
                lock (_dynamicTable)
                {
                    var newDynamicTable = new KeyValuePair<string, string>[value];
                    var itemsToMoveCount = _dynamicTable.Length == 0 ? 0 :
                        Math.Min(
                            value,
                            Math.Min(
                                _dynamicTable.Length,
                                RealDynamicTableLength));

                    for (var i = 0; i < itemsToMoveCount; i++)
                    {
                        //newDynamicTable[i] = GetIndexedValue(i + _staticTable.Length + 1);

                        newDynamicTable[i] = _dynamicTable[_dynamicTableDropIndex++];
                        _dynamicTableDropIndex %= _dynamicTable.Length;
                    }

                    _dynamicTable = newDynamicTable;
                    _dynamicTableDropIndex = 0;
                    _dynamicTableInsertIndex = itemsToMoveCount;
                }
            }
        }

        public int ItemOverhead { get; }

        public KeyValuePair<string, string> GetIndexedValue(int index)
        {
            index--; // 1.. -> 0..

            try
            {
                if (index < _staticTable.Length)
                    return _staticTable[index];

                index -= _staticTable.Length;

                lock (_dynamicTable)
                {
                    if (index >= _dynamicTable.Length)
                        throw new IndexOutOfRangeException(nameof(index));

                    index = (_dynamicTable.Length + _dynamicTableInsertIndex - index - 1) % _dynamicTable.Length;

                    return _dynamicTable[index];
                }
            }
            catch
            {
                System.Diagnostics.Debugger.Break();
                throw;
            }
        }

        private void addDynamicTableItem(string key, string value)
        {
            if (_dynamicTable == null || _dynamicTable.Length == 0)
                return;

            lock (_dynamicTable)
            {
                if (RealDynamicTableLength + 1 == _dynamicTable.Length)
                {
                    DynamicTableLength = DynamicTableLength * 2;
                }

                _dynamicTable[_dynamicTableInsertIndex] = new KeyValuePair<string, string>(key, value);

                var kvp = (key, value);
                if (!_indexedKeyValues.TryGetValue(kvp, out var index) || index > 0)
                    _indexedKeyValues[kvp] = _dynamicTableTotalAdd;

                if (!_indexedKeys.TryGetValue(key, out index) || index > 0)
                    _indexedKeys[key] = _dynamicTableTotalAdd;

                _dynamicTableTotalAdd++;
                RealDynamicTableSize += itemSize(_dynamicTable[_dynamicTableInsertIndex]);
                RealDynamicTableLength++;

                _dynamicTableInsertIndex = (_dynamicTableInsertIndex + 1) % _dynamicTable.Length;

                while (RealDynamicTableSize > MaxDynamicTableSize)
                {
                    var oldKvp = _dynamicTable[_dynamicTableDropIndex];
                    kvp = (oldKvp.Key, oldKvp.Value);
                    if (_indexedKeyValues.TryGetValue(kvp, out var existedIndex)
                        && recalcAddIndexToDynamicTableIndex(existedIndex) == _dynamicTableDropIndex)
                    {
                        _indexedKeyValues.Remove(kvp);
                    }

                    if (_indexedKeys.TryGetValue(key, out existedIndex)
                        && recalcAddIndexToDynamicTableIndex(existedIndex) == _dynamicTableDropIndex)
                    {
                        _indexedKeys.Remove(key);
                    }

                    RealDynamicTableSize -= itemSize(oldKvp);
                    RealDynamicTableLength--;

                    _dynamicTable[_dynamicTableDropIndex] = default;

                    _dynamicTableDropIndex = (_dynamicTableDropIndex + 1) % _dynamicTable.Length;
                }
            }
        }

        private int recalcAddIndexToDynamicTableIndex(int index)
        {
            return (_dynamicTable.Length + _dynamicTableInsertIndex - (_dynamicTableTotalAdd - index)) % _dynamicTable.Length;
        }

        private int itemSize(KeyValuePair<string, string> kvp)
        {
            return kvp.Key.Length + kvp.Value.Length + ItemOverhead;
        }

        public unsafe byte[] EncodeLiteral(string key, string value, Indexing indexing, bool allowGetttingFromIndex)
        {
            var foundIndex = 0;
            var withValue = false;

            if (allowGetttingFromIndex)
            {
                withValue = _indexedKeyValues.TryGetValue((key, value), out var index);
                if (withValue || _indexedKeys.TryGetValue(key, out index))
                {
                    if (index < 0)
                    {
                        foundIndex = -index;
                    }
                    else
                    {
                        foundIndex = _staticTable.Length + (_dynamicTableTotalAdd - index);
                    }
                }
            }

            if (foundIndex != 0 && withValue)
            {
                var bytes = EncodeInteger(foundIndex, 7);
                bytes[0] |= 0x80;
                return bytes;
            }

            byte[] indexBytes;
            if (indexing == Indexing.Allow)
            {
                addDynamicTableItem(key, value);

                indexBytes = EncodeInteger(foundIndex, 6);
                if ((indexBytes[0] & 0x40) != 0)
                    System.Diagnostics.Debugger.Break();
                indexBytes[0] |= 0x40;
            }
            else
            {
                indexBytes = EncodeInteger(foundIndex, 4);
                if (indexing == Indexing.Never)
                    indexBytes[0] |= 0x10;
            }

            var indexBytesCount = indexBytes.Length;

            var valueLenBytes = EncodeInteger(value.Length, 7);

            if (foundIndex == 0)
            {
                var keyLenBytes = EncodeInteger(key.Length, 7);

                Array.Resize(ref indexBytes,
                    indexBytes.Length +
                    keyLenBytes.Length + key.Length +
                    valueLenBytes.Length + value.Length);

                appendString(key, indexBytes, indexBytesCount, keyLenBytes);

                indexBytesCount += keyLenBytes.Length + key.Length;
            }
            else
            {
                Array.Resize(ref indexBytes, indexBytes.Length + valueLenBytes.Length + value.Length);
            }

            appendString(value, indexBytes, indexBytesCount, valueLenBytes);

            return indexBytes;
        }

        private static unsafe void appendString(string value, byte[] target, int baseBytesCount, byte[] valueLenBytes)
        {
            for (var i = 0; i < valueLenBytes.Length; i++)
            {
                target[i + baseBytesCount] = valueLenBytes[i];
            }

            for (var i = 0; i < value.Length; i++)
            {
                var b = value[i] <= 0x7f ? (byte)value[i] : (byte)'?';
                target[i + baseBytesCount + valueLenBytes.Length] = b;
            }
        }

        public unsafe KeyValuePair<string, string> DecodeLiteral(ReadOnlySpan<byte> headerLiteral, out int literalSize)
        {
            fixed (byte* pdata = headerLiteral)
            {
                var data = pdata;

                var firstByte = data[0];

                var key = string.Empty;
                var value = null as string;

                literalSize = 0;

                if ((firstByte & 0x80) != 0) // Indexed Header Field
                {
                    var index = (int)DecodeInteger(headerLiteral, 7, out int delta);
                    data += delta;
                    literalSize += delta;

                    (key, value) = GetIndexedValue(index);
                }
                else if ((firstByte & 0xc0) == 0x40) // Literal Header Field with Indexing and Literal Header Field with Incremental Indexing
                {
                    var index = (int)DecodeInteger(headerLiteral, 6, out int delta);
                    data += delta;
                    literalSize += delta;

                    if (index == 0)
                    {
                        key = decodeString(data, headerLiteral.Length - literalSize, out delta);
                        literalSize += delta;
                        data += delta;
                    }
                    else
                    {
                        (key, value) = GetIndexedValue(index);
                    }

                    value = decodeString(data, headerLiteral.Length - literalSize, out delta);
                    literalSize += delta;
                    data += delta;

                    addDynamicTableItem(key, value);
                }
                else if ((firstByte & 0xf0) == 0) // Literal Header Field without Indexing
                {
                    var index = (int)DecodeInteger(headerLiteral, 4, out int delta);
                    data += delta;
                    literalSize = (int)(data - pdata);

                    (key, value) = GetIndexedValue(index);

                    value = decodeString(data, headerLiteral.Length - literalSize, out delta);

                    literalSize += delta;
                    data += delta;
                }
                else if ((firstByte & 0xf0) == 0x10) // Literal Header Field Never Indexed
                {
                    var index = (int)DecodeInteger(headerLiteral, 4, out int delta);
                    data += delta;
                    literalSize = (int)(data - pdata);

                    if (index == 0)
                    {
                        key = decodeString(data, headerLiteral.Length - literalSize, out delta);
                        literalSize += delta;
                        data += delta;
                    }
                    else
                    {
                        (key, value) = GetIndexedValue(index);
                    }

                    value = decodeString(data, headerLiteral.Length - literalSize, out delta);
                    literalSize += delta;
                    data += delta;
                }
                else
                {
                    throw new NotImplementedException();
                }

                literalSize = (int)(data - pdata);
                return new KeyValuePair<string, string>(key, value);
            }
        }

        private unsafe string decodeString(byte* data, int dataLen, out int valueSize)
        {
            valueSize = 0;

            var huffmanEncoded = (data[0] & 0x80) != 0;

            var keyLen = (int)DecodeInteger(new ReadOnlySpan<byte>(data, dataLen), 7, out var delta);

            if (keyLen > dataLen)
                throw new InvalidOperationException();

            data += delta;
            valueSize += delta;

            var value = default(string);

            if (huffmanEncoded)
            {
                var tempBuffer = stackalloc sbyte[(keyLen * 8 / 5) + (keyLen * 8 % 5 != 0 ? 1 : 0)];
                var key = 0u;
                var bitIndex = 31;
                var start = 0;
                var end = _huffmanTree.Length;
                var outputIndex = 0;
                for (var i = 0; i < keyLen; i++)
                {
                    for (var b = 8; b-- > 0; bitIndex--)
                    {
                        key |= (uint)((data[i] >> b) & 1) << bitIndex;

                        var middleIndex = start + (end - start) / 2;
                        var middle = _huffmanTree[middleIndex];
                        var mask = ~((1 << bitIndex) - 1);

                        while ((middle.Key & mask) != key || middle.Key == key)
                        {
                            if (middle.Key > key)
                            {
                                end = middleIndex;
                            }
                            else if (middle.Key < key)
                            {
                                start = middleIndex;
                            }
                            else
                            {
                                if (middleIndex < _huffmanTable.Length
                                    && (_huffmanTree[middleIndex + 1].Key & mask) == key)
                                {
                                    break;
                                }

                                tempBuffer[outputIndex++] = (sbyte)middle.Value;

                                key = 0u;
                                bitIndex = 32;
                                start = 0;
                                end = _huffmanTree.Length;
                                break;
                            }

                            middleIndex = start + (end - start) / 2;
                            middle = _huffmanTree[middleIndex];
                        }
                    }
                }

                value = new string(tempBuffer, 0, outputIndex);
            }
            else
            {
                value = new string((sbyte*)data, 0, keyLen);
            }

            valueSize += keyLen;

            return value;

        }

        public uint DecodeInteger(ReadOnlySpan<byte> bytes, int n, out int valueSize)
        {
            if (n < 1 || n > 8)
                throw new ArgumentOutOfRangeException(nameof(n));

            var result = (uint)(bytes[0] & ((1 << n) - 1));
            valueSize = 1;
            if (result == ((1 << n) - 1))
            {
                for (; ; valueSize++)
                {
                    result += (uint)(bytes[valueSize] & 0x7f) << (7 * (valueSize - 1));

                    if ((bytes[valueSize] & 0x80) == 0)
                        break;
                }

                valueSize++;
            }

            return result;
        }

        public byte[] EncodeInteger(int value, int n)
        {
            if (n < 1 || n > 8)
                throw new ArgumentOutOfRangeException(nameof(n));

            var firstByteBase = (byte)((1 << n) - 1);
            var resultSize = value < firstByteBase ? 1 : 2 + (NumberTools.IntLog((uint)(value - firstByteBase)) / 7);
            var result = new byte[resultSize];

            if (resultSize == 1)
            {
                result[0] = (byte)value;
                return result;
            }
            else
            {
                result[0] = firstByteBase;
                value -= firstByteBase;
                resultSize--;
                for (var i = 1; i < resultSize; i++)
                {
                    result[i] = (byte)((value & 0x7f) | 128);
                    value >>= 7;
                }

                result[resultSize] = (byte)value;
                return result;
            }
        }
    }
}
