
using System;

namespace NewNes.Emulator
{
    public class FrameReadyEventArgs : EventArgs
    {
        public uint[] FrameBuffer { get; }

        public FrameReadyEventArgs(uint[] frameBuffer)
        {
            FrameBuffer = frameBuffer;
        }
    }
}