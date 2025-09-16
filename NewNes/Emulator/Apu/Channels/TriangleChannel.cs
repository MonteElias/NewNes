
namespace NewNes.Emulator
{
    public class TriangleChannel
    {
        private static readonly byte[] TRIANGLE_SEQUENCE = {
            15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0,
            0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15
        };

        private static readonly byte[] LENGTH_COUNTER_TABLE = {
            10, 254, 20, 2, 40, 4, 80, 6, 160, 8, 60, 10, 14, 12, 26, 14,
            12, 16, 24, 18, 48, 20, 96, 22, 192, 24, 72, 26, 16, 28, 32, 30
        };

        private bool _enabled = false;

        private byte _linearCounterReloadValue = 0;
        private byte _linearCounter = 0;
        private bool _linearCounterControlFlag = false;
        private bool _linearCounterReloadFlag = false;

        private ushort _timerPeriod = 0;
        private ushort _timerValue = 0;
        private byte _sequenceStep = 0;
        public byte LengthCounter { get; private set; } = 0;

        public void WriteRegister(int reg, byte data)
        {
            switch (reg)
            {
                case 0: // $4008
                    _linearCounterControlFlag = (data & 0x80) != 0;
                    _linearCounterReloadValue = (byte)(data & 0x7F);
                    break;
                case 2: // $400A
                    _timerPeriod = (ushort)((_timerPeriod & 0xFF00) | data);
                    break;
                case 3: // $400B
                    _timerPeriod = (ushort)((_timerPeriod & 0x00FF) | ((data & 0x07) << 8));
                    if (_enabled)
                    {
                        LengthCounter = LENGTH_COUNTER_TABLE[data >> 3];
                    }
                    _linearCounterReloadFlag = true;
                    break;
            }
        }

        public void ClockTimer()
        {
            if (_timerValue == 0)
            {
                _timerValue = _timerPeriod;
                if (LengthCounter > 0 && _linearCounter > 0 && _timerPeriod > 1)
                {
                    _sequenceStep = (byte)((_sequenceStep + 1) % 32);
                }
            }
            else
            {
                _timerValue--;
            }
        }

        public void ClockLinearCounter()
        {
            if (_linearCounterReloadFlag)
            {
                _linearCounter = _linearCounterReloadValue;
            }
            else if (_linearCounter > 0)
            {
                _linearCounter--;
            }

            if (!_linearCounterControlFlag)
            {
                _linearCounterReloadFlag = false;
            }
        }

        public void ClockLengthCounter()
        {
            if (!_linearCounterControlFlag && LengthCounter > 0)
            {
                LengthCounter--;
            }
        }

        public byte GetOutput()
        {
            if (!_enabled || LengthCounter == 0 || _linearCounter == 0)
            {
                return 0;
            }
            return TRIANGLE_SEQUENCE[_sequenceStep];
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