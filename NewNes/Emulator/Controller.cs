
namespace NewNes.Emulator
{
    public class Controller
    {
        public enum Button
        {
            A, B, Select, Start, Up, Down, Left, Right
        }

        private byte _buttonState = 0x00;
        private byte _shiftRegister = 0x00;
        private bool _strobe = false;

        public void SetButtonState(Button button, bool pressed)
        {
            byte mask = 0;
            switch (button)
            {
                case Button.Right: mask = 0x80; break;
                case Button.Left: mask = 0x40; break;
                case Button.Down: mask = 0x20; break;
                case Button.Up: mask = 0x10; break;
                case Button.Start: mask = 0x08; break;
                case Button.Select: mask = 0x04; break;
                case Button.B: mask = 0x02; break;
                case Button.A: mask = 0x01; break;
            }

            if (pressed)
            {
                _buttonState |= mask;
            }
            else
            {
                _buttonState &= (byte)~mask;
            }
        }
        public void Strobe(byte data)
        {
            _strobe = (data & 1) == 1;
            if (_strobe)
            {
                _shiftRegister = _buttonState;
            }
        }

        public byte Read()
        {
            byte value = 0;
            if (_strobe)
            {
                value = (byte)((_buttonState & 0x01) | 0x40);
            }
            else
            {
                value = (byte)((_shiftRegister & 0x01) | 0x40);
                _shiftRegister = (byte)((_shiftRegister >> 1) | 0x80);
            }
            return value;
        }
    }
}