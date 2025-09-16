
namespace NewNes.Emulator
{
    public class PulseChannel
    {
        private static readonly byte[][] DUTY_SEQUENCES =
        {
            new byte[] { 0, 1, 0, 0, 0, 0, 0, 0 },
            new byte[] { 0, 1, 1, 0, 0, 0, 0, 0 },
            new byte[] { 0, 1, 1, 1, 1, 0, 0, 0 },
            new byte[] { 1, 0, 0, 1, 1, 1, 1, 1 }
        };
        private static readonly byte[] LENGTH_COUNTER_TABLE = {
            10, 254, 20, 2, 40, 4, 80, 6, 160, 8, 60, 10, 14, 12, 26, 14,
            12, 16, 24, 18, 48, 20, 96, 22, 192, 24, 72, 26, 16, 28, 32, 30
        };

        private bool _enabled;
        private readonly bool _isPulse2;

        private bool _envelopeStartFlag = false;
        private bool _envelopeLoop = false;
        private bool _envelopeConstantVolume = false;
        private byte _envelopeVolume = 0;
        private byte _envelopeCounter = 0;
        private byte _envelopeDecayCounter = 0;

        private bool _sweepEnabled = false;
        private byte _sweepPeriod = 0;
        private bool _sweepNegate = false;
        private byte _sweepShift = 0;
        private bool _sweepReload = false;
        private byte _sweepCounter = 0;

        private ushort _timerPeriod = 0;
        private ushort _timerValue = 0;
        private byte _dutyCycle = 0;
        private byte _sequenceStep = 0;
        public byte LengthCounter { get; private set; } = 0;

        public PulseChannel(bool isPulse2)
        {
            _isPulse2 = isPulse2;
        }

        public void WriteRegister(int reg, byte data)
        {
            switch (reg)
            {
                case 0:
                    _dutyCycle = (byte)(data >> 6);
                    _envelopeLoop = (data & 0x20) != 0;
                    _envelopeConstantVolume = (data & 0x10) != 0;
                    _envelopeVolume = (byte)(data & 0x0F);
                    break;
                case 1:
                    _sweepEnabled = (data & 0x80) != 0;
                    _sweepPeriod = (byte)((data >> 4) & 0x07);
                    _sweepNegate = (data & 0x08) != 0;
                    _sweepShift = (byte)(data & 0x07);
                    _sweepReload = true;
                    break;
                case 2:
                    _timerPeriod = (ushort)((_timerPeriod & 0xFF00) | data);
                    break;
                case 3:
                    _timerPeriod = (ushort)((_timerPeriod & 0x00FF) | ((data & 0x07) << 8));
                    if (_enabled)
                    {
                        LengthCounter = LENGTH_COUNTER_TABLE[data >> 3];
                    }
                    _envelopeStartFlag = true;
                    _sequenceStep = 0;
                    break;
            }
        }

        public void ClockTimer()
        {
            if (_timerValue == 0)
            {
                _timerValue = _timerPeriod;
                _sequenceStep = (byte)((_sequenceStep + 1) & 0x07);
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

        public void ClockSweep()
        {
            if (_sweepReload)
            {
                _sweepCounter = _sweepPeriod;
                _sweepReload = false;
            }

            if (_sweepCounter > 0)
            {
                _sweepCounter--;
            }
            else
            {
                _sweepCounter = _sweepPeriod;
                if (_sweepEnabled && _sweepShift > 0 && IsSweepMuting())
                {
                    int change = _timerPeriod >> _sweepShift;
                    if (_sweepNegate)
                    {
                        _timerPeriod -= (ushort)(change - (_isPulse2 ? 1 : 0));
                    }
                    else
                    {
                        _timerPeriod += (ushort)change;
                    }
                }
            }
        }

        public byte GetOutput()
        {
            if (!_enabled || LengthCounter == 0 || IsSweepMuting() || DUTY_SEQUENCES[_dutyCycle][_sequenceStep] == 0)
            {
                return 0;
            }

            return _envelopeConstantVolume ? _envelopeVolume : _envelopeDecayCounter;
        }

        private bool IsSweepMuting()
        {
            return _timerPeriod < 8 || _timerPeriod > 0x7FF;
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