
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NewNes.Emulator
{
    public class NoiseChannel
    {
        private static readonly ushort[] NOISE_PERIOD_TABLE_NTSC = {
            4, 8, 16, 32, 64, 96, 128, 160, 202, 254, 380, 508, 762, 1016, 2034, 4068
        };

        private static readonly byte[] LENGTH_COUNTER_TABLE = {
            10, 254, 20, 2, 40, 4, 80, 6, 160, 8, 60, 10, 14, 12, 26, 14,
            12, 16, 24, 18, 48, 20, 96, 22, 192, 24, 72, 26, 16, 28, 32, 30
        };

        private bool _enabled = false;

        private bool _envelopeStartFlag = false;
        private bool _envelopeLoop = false;
        private bool _envelopeConstantVolume = false;
        private byte _envelopeVolume = 0;
        private byte _envelopeCounter = 0;
        private byte _envelopeDecayCounter = 0;

        private ushort _shiftRegister = 1;
        private bool _mode = false;

        private ushort _timerPeriod = 0;
        private ushort _timerValue = 0;
        public byte LengthCounter { get; private set; } = 0;


        public void WriteRegister(int reg, byte data)
        {
            switch (reg)
            {
                case 0: // $400C
                    _envelopeLoop = (data & 0x20) != 0;
                    _envelopeConstantVolume = (data & 0x10) != 0;
                    _envelopeVolume = (byte)(data & 0x0F);
                    break;
                case 2: // $400E
                    _mode = (data & 0x80) != 0;
                    _timerPeriod = NOISE_PERIOD_TABLE_NTSC[data & 0x0F];
                    break;
                case 3: // $400F
                    if (_enabled)
                    {
                        LengthCounter = LENGTH_COUNTER_TABLE[data >> 3];
                    }
                    _envelopeStartFlag = true;
                    break;
            }
        }

        public void ClockTimer()
        {
            if (_timerValue == 0)
            {
                _timerValue = _timerPeriod;

                int feedbackBit;
                if (_mode)
                {
                    feedbackBit = (_shiftRegister & 0x01) ^ ((_shiftRegister >> 6) & 0x01);
                }
                else
                {
                    feedbackBit = (_shiftRegister & 0x01) ^ ((_shiftRegister >> 1) & 0x01);
                }

                _shiftRegister >>= 1;
                _shiftRegister |= (ushort)(feedbackBit << 14);
            }
            else
            {
                _timerValue--;
            }
        }

        public void ClockEnvelope()
        {
            if (_envelopeStartFlag)
            {
                _envelopeStartFlag = false;
                _envelopeDecayCounter = 15;
                _envelopeCounter = _envelopeVolume;
            }
            else
            {
                if (_envelopeCounter-- == 0)
                {
                    _envelopeCounter = _envelopeVolume;
                    if (_envelopeDecayCounter > 0)
                    {
                        _envelopeDecayCounter--;
                    }
                    else if (_envelopeLoop)
                    {
                        _envelopeDecayCounter = 15;
                    }
                }
            }
        }

        public void ClockLengthCounter()
        {
            if (!_envelopeLoop && LengthCounter > 0)
            {
                LengthCounter--;
            }
        }

        public byte GetOutput()
        {
            if (!_enabled || LengthCounter == 0 || (_shiftRegister & 1) == 1)
            {
                return 0;
            }

            return _envelopeConstantVolume ? _envelopeVolume : _envelopeDecayCounter;
        }

        public void SetEnabled(bool enabled)
        {
            _enabled = enabled;
            if (!enabled)
            {
                LengthCounter = 0;
            }
        }
    }
}