
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NewNes.Emulator
{
    public class DmcChannel
    {
        private static readonly ushort[] DMC_PERIOD_TABLE_NTSC = {
            428, 380, 340, 320, 286, 254, 226, 214, 190, 160, 142, 128, 106, 84, 72, 54
        };

        private readonly Bus _bus;
        private bool _enabled;
        private bool _interruptFlag = false;

        private bool _irqEnabled = false;
        private bool _loop = false;
        private ushort _timerPeriod = 0;
        private ushort _timerValue = 0;

        private byte _outputLevel = 0;
        private ushort _sampleAddress = 0;
        private ushort _currentAddress = 0;
        private ushort _sampleLength = 0;
        private ushort _bytesRemaining = 0;

        private byte _sampleBuffer = 0;
        private bool _sampleBufferEmpty = true;
        private byte _shiftRegister = 0;
        private byte _bitsRemaining = 0;

        public int StallCycles { get; private set; } = 0;


        public DmcChannel(Bus bus)
        {
            _bus = bus;
        }

        public void WriteRegister(int reg, byte data)
        {
            switch (reg)
            {
                case 0: // $4010
                    _irqEnabled = (data & 0x80) != 0;
                    _loop = (data & 0x40) != 0;
                    _timerPeriod = DMC_PERIOD_TABLE_NTSC[data & 0x0F];
                    if (!_irqEnabled) _interruptFlag = false;
                    break;
                case 1: // $4011
                    _outputLevel = (byte)(data & 0x7F);
                    break;
                case 2: // $4012
                    _sampleAddress = (ushort)(0xC000 | (data << 6));
                    break;
                case 3: // $4013
                    _sampleLength = (ushort)((data << 4) | 1);
                    break;
            }
        }

        public void Clock()
        {
            if (StallCycles > 0) StallCycles--;

            if (_timerValue == 0)
            {
                _timerValue = _timerPeriod;
                if (_bitsRemaining > 0)
                {
                    if ((_shiftRegister & 1) == 1)
                    {
                        if (_outputLevel <= 125) _outputLevel += 2;
                    }
                    else
                    {
                        if (_outputLevel >= 2) _outputLevel -= 2;
                    }
                    _shiftRegister >>= 1;
                    _bitsRemaining--;
                }
            }
            else
            {
                _timerValue--;
            }

            if (_bitsRemaining == 0)
            {
                if (!_sampleBufferEmpty && _bytesRemaining > 0)
                {
                    _shiftRegister = _sampleBuffer;
                    _bitsRemaining = 8;
                    _sampleBufferEmpty = true;
                }
            }

            if (_sampleBufferEmpty && _bytesRemaining > 0)
            {
                StallCycles = 3;

                _sampleBuffer = _bus.Read(_currentAddress, true);
                _sampleBufferEmpty = false;
                _currentAddress++;
                if (_currentAddress == 0) _currentAddress = 0x8000;

                _bytesRemaining--;
                if (_bytesRemaining == 0)
                {
                    if (_loop)
                    {
                        RestartSample();
                    }
                    else if (_irqEnabled)
                    {
                        _interruptFlag = true;
                        _bus.Cpu.Irq();
                    }
                }
            }
        }

        private void RestartSample()
        {
            _currentAddress = _sampleAddress;
            _bytesRemaining = _sampleLength;
        }

        public bool IsInterrupt() => _interruptFlag;

        public bool HasSample() => _bytesRemaining > 0;

        public byte GetOutput() => _outputLevel;

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (!enabled)
            {
                _bytesRemaining = 0;
            }
            else
            {
                if (_bytesRemaining == 0)
                {
                    RestartSample();
                }
            }
            _interruptFlag = false;
        }
    }
}