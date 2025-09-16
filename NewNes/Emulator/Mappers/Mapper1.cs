
using System;

namespace NewNes.Emulator.Mappers
{
    public class Mapper1 : IMapper
    {
        private readonly byte _prgBanks;
        private readonly byte _chrBanks;

        private byte _shiftRegister;
        private byte _writeCounter;

        private byte _controlRegister;
        private byte _chrBank0Register;
        private byte _chrBank1Register;
        private byte _prgBankRegister;

        private int _prgBank0Offset;
        private int _prgBank1Offset;
        private int _chrBank0Offset;
        private int _chrBank1Offset;

        private Mirroring _mirroring;
        private readonly bool _hasPrgRam;

        public Mapper1(byte prgBanks, byte chrBanks, Mirroring initialMirroring, bool hasPrgRam = true)
        {
            _prgBanks = prgBanks;
            _chrBanks = chrBanks;
            _mirroring = initialMirroring;
            _hasPrgRam = hasPrgRam;
            Reset();
        }

        public void Reset()
        {
            _shiftRegister = 0b10000;
            _writeCounter = 0;

            _controlRegister = 0x0C;
            _chrBank0Register = 0;
            _chrBank1Register = 0;
            _prgBankRegister = 0;

            UpdateBanks();
        }

        public bool CpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;

            if (addr >= 0x8000)
            {
                if (addr >= 0xC000)
                {
                    mappedAddr = (uint)(_prgBank1Offset + (addr & 0x3FFF));
                }
                else
                {
                    mappedAddr = (uint)(_prgBank0Offset + (addr & 0x3FFF));
                }
                return true;
            }

            return false;
        }

        public bool CpuMapWrite(ushort addr, byte data, out uint mappedAddr)
        {
            mappedAddr = 0;

            if (addr >= 0x8000)
            {
                if ((data & 0x80) != 0)
                {
                    Reset();
                }
                else
                {

                    _shiftRegister = (byte)((_shiftRegister >> 1) | ((data & 0x01) << 4));
                    _writeCounter++;

                    if (_writeCounter == 5)
                    {
                        ushort targetRegister = (ushort)(addr & 0xE000);

                        if (targetRegister <= 0x9FFF) // $8000-$9FFF
                        {
                            _controlRegister = _shiftRegister;
                        }
                        else if (targetRegister <= 0xBFFF) // $A000-$BFFF
                        {
                            _chrBank0Register = _shiftRegister;
                        }
                        else if (targetRegister <= 0xDFFF) // $C000-$DFFF
                        {
                            _chrBank1Register = _shiftRegister;
                        }
                        else // $E000-$FFFF
                        {
                            _prgBankRegister = _shiftRegister;
                        }

                        UpdateBanks();

                        _shiftRegister = 0b10000;
                        _writeCounter = 0;
                    }
                }
                return true;
            }

            return false;
        }

        public bool PpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr < 0x2000)
            {
                if (addr < 0x1000)
                {
                    mappedAddr = (uint)(_chrBank0Offset + addr);
                }
                else
                {
                    mappedAddr = (uint)(_chrBank1Offset + (addr & 0x0FFF));
                }
                return true;
            }
            return false;
        }

        public bool PpuMapWrite(ushort addr, out uint mappedAddr)
        {

            if (_chrBanks == 0)
            {
                return PpuMapRead(addr, out mappedAddr);
            }

            mappedAddr = 0;
            return false;
        }

        private void UpdateBanks()
        {
            switch (_controlRegister & 0x03)
            {
                case 0: _mirroring = Mirroring.OneScreenLo; break;
                case 1: _mirroring = Mirroring.OneScreenHi; break;
                case 2: _mirroring = Mirroring.Vertical; break;
                case 3: _mirroring = Mirroring.Horizontal; break;
            }


            if ((_controlRegister & 0x10) == 0)
            {

                int bank = (_chrBank0Register & 0xFE) % (_chrBanks * 2);
                _chrBank0Offset = bank * 0x1000;
                _chrBank1Offset = (bank + 1) * 0x1000;
            }
            else
            {
                int bank0 = _chrBank0Register % (_chrBanks * 2);
                int bank1 = _chrBank1Register % (_chrBanks * 2);
                _chrBank0Offset = bank0 * 0x1000;
                _chrBank1Offset = bank1 * 0x1000;
            }

            byte prgMode = (byte)((_controlRegister >> 2) & 0x03);
            int prgBank = _prgBankRegister & 0x0F; 

            switch (prgMode)
            {
                case 0:
                case 1:
                    int bank32kb = (prgBank & 0x0E) % _prgBanks;
                    _prgBank0Offset = bank32kb * 0x4000;
                    _prgBank1Offset = (bank32kb + 1) * 0x4000;
                    break;

                case 2:
                    _prgBank0Offset = 0;
                    _prgBank1Offset = (prgBank % _prgBanks) * 0x4000;
                    break;

                case 3:
                    _prgBank0Offset = (prgBank % _prgBanks) * 0x4000;
                    _prgBank1Offset = (_prgBanks - 1) * 0x4000;
                    break;
            }
        }

        public Mirroring GetMirroringMode() => _mirroring;

        public void PpuClock() { }
        public bool IrqState() => false;
        public void ClearIrq() { }
    }
}