using System.Collections.Generic;
using NiL.Tools;

namespace NiL.Http.Http2.Frames
{
    public sealed class SettingsFrame : FrameBase
    {
        public override FrameType Type => FrameType.Settings;

        public override int Length => Settings.Count * 6;

        public List<(Setting Identifier, uint Value)> Settings { get; } = [];

        public override void WriteTo(BigEndianWriteBuffer writeBuffer)
        {
            base.WriteTo(writeBuffer);

            for (var i = 0; i < Settings.Count; i++)
            {
                writeBuffer.Uint16((ushort)Settings[i].Identifier);
                writeBuffer.Uint32(Settings[i].Value);
            }
        }
    }
}
