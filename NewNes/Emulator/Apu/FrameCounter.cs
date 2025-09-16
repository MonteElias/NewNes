using System;

namespace NewNes.Emulator
{
    public class FrameCounter
    {
        private int _cycles = 0;
        private bool _fiveStepMode = false;
        private bool _interruptInhibit = false;

        private const int Step1 = 7457;
        private const int Step2 = 14913;
        private const int Step3 = 22371;
        private const int Step4_4Step = 29829;
        private const int Step4_5Step = 29828;
        private const int Step5 = 37281;
        private const int ResetCycles_4Step = 29830;
        private const int ResetCycles_5Step = 37282;

        public event Action? OnQuarterFrame;
        public event Action? OnHalfFrame;
        public event Action? OnFrameInterrupt;


        public void Write(byte data)
        {
            _fiveStepMode = (data & 0x80) != 0;
            _interruptInhibit = (data & 0x40) != 0;
            _cycles = -2;

            if (_fiveStepMode)
            {
                OnQuarterFrame?.Invoke();
                OnHalfFrame?.Invoke();
            }
        }

        public void Clock()
        {
            _cycles++;

            if (_fiveStepMode) 
            {
                if (_cycles == Step1 || _cycles == Step3) OnQuarterFrame?.Invoke();
                else if (_cycles == Step2 || _cycles == Step5)
                {
                    OnQuarterFrame?.Invoke();
                    OnHalfFrame?.Invoke();
                }
                else if (_cycles >= ResetCycles_5Step)
                {
                    _cycles = 0;
                }
            }
            else
            {
                if (_cycles == Step1 || _cycles == Step3) OnQuarterFrame?.Invoke();
                else if (_cycles == Step2)
                {
                    OnQuarterFrame?.Invoke();
                    OnHalfFrame?.Invoke();
                }
                else if (_cycles == Step4_4Step)
                {
                    OnQuarterFrame?.Invoke();
                    OnHalfFrame?.Invoke();
                    if (!_interruptInhibit)
                    {
                        OnFrameInterrupt?.Invoke();
                    }
                }
                else if (_cycles >= ResetCycles_4Step)
                {
                    _cycles = 0;
                }
            }
        }

        public void Reset()
        {
            _cycles = 0;
            _fiveStepMode = false;
            _interruptInhibit = false;
        }
    }
}