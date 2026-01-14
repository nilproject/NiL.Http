using System;
using System.IO;
using NiL.Http.Http2.Errors;
using NiL.Http.Http2.Frames;
using NiL.Tools;

namespace NiL.Http.Http2
{
    public delegate void FrameReceivedHandler<T>(T frame) where T : FrameBase;

    public sealed class FrameExtractor
    {
        private delegate FrameBase FrameParser(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId);

        private readonly FrameParser[] _frameParsers;

        public event EventHandler ProtocolError;

        public FrameExtractor()
        {
            _frameParsers = new FrameParser[10];
            _frameParsers[(int)FrameType.Data] = handleData;
            _frameParsers[(int)FrameType.Headers] = handleHeaders;
            _frameParsers[(int)FrameType.Priority] = handlePriority;
            _frameParsers[(int)FrameType.Reset] = handleReset;
            _frameParsers[(int)FrameType.Settings] = handleSettings;
            _frameParsers[(int)FrameType.PushPromise] = handlePushPromise;
            _frameParsers[(int)FrameType.Ping] = handlePing;
            _frameParsers[(int)FrameType.GoAway] = handleGoAway;
            _frameParsers[(int)FrameType.WindowUpdate] = handleWindowUpdate;
            _frameParsers[(int)FrameType.Continuation] = handleContinuation;
        }

        private WindowUpdateFrame handleWindowUpdate(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var windowSizeIncrement = (int)frameReader.UInt32();

            return new WindowUpdateFrame
            {
                Flags = frameFlags,
                WindowSizeIncrement = windowSizeIncrement,
                StreamIdentifier = streamId,
            };
        }

        private GoAwayFrame handleGoAway(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var lastStreamId = frameReader.UInt32() & int.MaxValue;
            var errorCode = frameReader.UInt32();
            var data = frameReader.Bytes((int)dataLen - sizeof(int) - sizeof(uint));

            return new GoAwayFrame
            {
                ErrorCode = (ErrorCode)errorCode,
                Flags = frameFlags,
                AdditionalDebugData = data,
                LastStreamId = (int)lastStreamId,
                StreamIdentifier = streamId,
            };
        }

        private PingFrame handlePing(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var opaque = frameReader.UInt64();

            return new PingFrame
            {
                Flags = frameFlags,
                Opaque = opaque,
                StreamIdentifier = streamId,
            };
        }

        private PushPromiseFrame handlePushPromise(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var padLen = 0;
            if ((frameFlags & FrameFlags.Padded) != 0)
            {
                padLen = frameReader.UInt8();
                dataLen--;
            }

            var promisedStreamId = frameReader.UInt32() & int.MaxValue;
            var data = frameReader.Bytes((int)dataLen - padLen - sizeof(uint));

            frameReader.Skip(padLen);

            return new PushPromiseFrame
            {
                Flags = frameFlags,
                HeaderBlockFragment = data,
                PromisedStreamId = (int)promisedStreamId,
                StreamIdentifier = streamId,
            };
        }

        private SettingsFrame handleSettings(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            if (dataLen % 6 != 0)
                ProtocolError?.Invoke(this, EventArgs.Empty);

            var settingsFrame = new SettingsFrame
            {
                Flags = frameFlags,
                StreamIdentifier = streamId,
            };

            for (var pos = 0; pos < dataLen; pos += 6)
            {
                var setId = (Setting)frameReader.UInt16();
                var value = frameReader.UInt32();
                settingsFrame.Settings.Add((setId, value));
            }

            return settingsFrame;
        }

        private ResetFrame handleReset(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var errorCode = frameReader.UInt32();

            return new ResetFrame
            {
                Flags = frameFlags,
                ErrorCode = (ErrorCode)errorCode,
                StreamIdentifier = streamId,
            };
        }

        private PriorityFrame handlePriority(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var dependency = frameReader.UInt32();
            var exclusivePriority = dependency < 0;
            dependency &= int.MaxValue;

            var weight = frameReader.UInt8();

            return new PriorityFrame
            {
                ExclusivePriority = exclusivePriority,
                Flags = frameFlags,
                StreamDependency = (int)dependency,
                Weight = weight,
                StreamIdentifier = streamId,
            };
        }

        private HeadersFrame handleHeaders(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var padLen = 0;
            if ((frameFlags & FrameFlags.Padded) != 0)
            {
                padLen = frameReader.UInt8();
                dataLen--;
            }

            byte weight = 0;
            var dependency = 0u;
            var exclusivePriority = false;
            if ((frameFlags & FrameFlags.Priority) != 0)
            {
                dependency = frameReader.UInt32();
                weight = frameReader.UInt8();

                exclusivePriority = dependency < 0;
                dependency &= int.MaxValue;
                dataLen -= sizeof(uint) + 1;
            }

            var data = frameReader.Bytes((int)dataLen - padLen);

            frameReader.Skip(padLen);

            return new HeadersFrame
            {
                ExclusivePriority = exclusivePriority,
                StreamDependency = (int)dependency,
                HeaderBlockFragment = data,
                Weight = weight,
                Flags = frameFlags,
                StreamIdentifier = streamId,
            };
        }

        private DataFrame handleData(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var padLen = 0;
            if ((frameFlags & FrameFlags.Padded) != 0)
            {
                padLen = frameReader.UInt8();
                dataLen--;
            }

            var data = frameReader.Bytes((int)dataLen - padLen);

            frameReader.Skip(padLen);

            return new DataFrame
            {
                Data = data,
                Flags = frameFlags,
                StreamIdentifier = streamId,
            };
        }

        private ContinuationFrame handleContinuation(BigEndianStreamReader frameReader, uint dataLen, FrameFlags frameFlags, int streamId)
        {
            var padLen = 0;
            if ((frameFlags & FrameFlags.Padded) != 0)
            {
                padLen = frameReader.UInt8();
                dataLen--;
            }

            var data = frameReader.Bytes((int)dataLen - padLen);

            frameReader.Skip(padLen);

            return new ContinuationFrame
            {
                HeaderBlockFragment = data,
                Flags = frameFlags,
                StreamIdentifier = streamId,
            };
        }

        public FrameBase ExtractFrame(Stream stream)
        {
            var frameReader = new BigEndianStreamReader(stream);

            var dataLen = frameReader.UInt24();
            var frameType = frameReader.UInt8();
            var frameFlags = (FrameFlags)frameReader.UInt8();
            var frameStreamId = (int)frameReader.UInt32() & int.MaxValue;

            if (_frameParsers[frameType] is FrameParser parser)
                return parser(frameReader, dataLen, frameFlags, frameStreamId);
            else
                return new UnknownFrame((FrameType)frameType, frameReader.Bytes((int)dataLen));
        }
    }
}
