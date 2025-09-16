
namespace NewNes.Emulator.Mappers
{

    public class Mapper4 : IMapper
    {
        private readonly byte _prgBankCount;
        private readonly byte _chrBankCount;
        private readonly int[] _bankSelectRegisters = new int[8];
        private int _bankSelectCommand;

        private readonly int[] _prgBankOffsets = new int[4];
        private readonly int[] _chrBankOffsets = new int[8];
        private bool _prgBankMode; // false: $8000 sw, $C000 fix; true: $C000 sw, $8000 fix
        private bool _chrA12Inversion; // false: R0,R1,R2,R3,R4,R5; true: R2,R3,R4,R5,R0,R1
        private Mirroring _mirroring;

        private byte _irqLatch;
        private byte _irqCounter;
        private bool _irqEnabled;
        private bool _irqPending;
        private bool _irqReloadFlag;

        private bool _prgRamEnabled;
        private bool _prgRamWriteProtect;

        public Mapper4(byte prgBanks, byte chrBanks, Mirroring initialMirroring)
        {
            _prgBankCount = prgBanks;
            _chrBankCount = chrBanks;
            _mirroring = initialMirroring;
            Reset();
        }

        public void Reset()
        {
            _bankSelectCommand = 0;
            _prgBankMode = false;
            _chrA12Inversion = false;

            for (int i = 0; i < 8; i++) _bankSelectRegisters[i] = 0;

            _prgBankOffsets[0] = 0 * 0x2000;
            _prgBankOffsets[1] = 1 * 0x2000;
            _prgBankOffsets[2] = (_prgBankCount * 2 - 2) * 0x2000;
            _prgBankOffsets[3] = (_prgBankCount * 2 - 1) * 0x2000;

            _irqEnabled = false;
            _irqPending = false;
            _irqCounter = 0;
            _irqLatch = 0;
            _irqReloadFlag = false;

            _prgRamEnabled = true;
            _prgRamWriteProtect = false;
            UpdateBanks();
        }

        private void UpdateBanks()
        {
            if (!_prgBankMode) // Modo 0
            {
                _prgBankOffsets[0] = (_bankSelectRegisters[6] % (_prgBankCount * 2)) * 0x2000;
                _prgBankOffsets[1] = (_bankSelectRegisters[7] % (_prgBankCount * 2)) * 0x2000;
                _prgBankOffsets[2] = (_prgBankCount * 2 - 2) * 0x2000;
            }
            else // Modo 1
            {
                _prgBankOffsets[0] = (_prgBankCount * 2 - 2) * 0x2000;
                _prgBankOffsets[1] = (_bankSelectRegisters[7] % (_prgBankCount * 2)) * 0x2000;
                _prgBankOffsets[2] = (_bankSelectRegisters[6] % (_prgBankCount * 2)) * 0x2000;
            }
            _prgBankOffsets[3] = (_prgBankCount * 2 - 1) * 0x2000;

            if (!_chrA12Inversion) // Modo 0
            {
                _chrBankOffsets[0] = (_bankSelectRegisters[0] & 0xFE) * 0x0400;
                _chrBankOffsets[1] = ((_bankSelectRegisters[0] & 0xFE) + 1) * 0x0400;
                _chrBankOffsets[2] = (_bankSelectRegisters[1] & 0xFE) * 0x0400;
                _chrBankOffsets[3] = ((_bankSelectRegisters[1] & 0xFE) + 1) * 0x0400;
                _chrBankOffsets[4] = _bankSelectRegisters[2] * 0x0400;
                _chrBankOffsets[5] = _bankSelectRegisters[3] * 0x0400;
                _chrBankOffsets[6] = _bankSelectRegisters[4] * 0x0400;
                _chrBankOffsets[7] = _bankSelectRegisters[5] * 0x0400;
            }
            else // Modo 1
            {
                _chrBankOffsets[0] = _bankSelectRegisters[2] * 0x0400;
                _chrBankOffsets[1] = _bankSelectRegisters[3] * 0x0400;
                _chrBankOffsets[2] = _bankSelectRegisters[4] * 0x0400;
                _chrBankOffsets[3] = _bankSelectRegisters[5] * 0x0400;
                _chrBankOffsets[4] = (_bankSelectRegisters[0] & 0xFE) * 0x0400;
                _chrBankOffsets[5] = ((_bankSelectRegisters[0] & 0xFE) + 1) * 0x0400;
                _chrBankOffsets[6] = (_bankSelectRegisters[1] & 0xFE) * 0x0400;
                _chrBankOffsets[7] = ((_bankSelectRegisters[1] & 0xFE) + 1) * 0x0400;
            }
        }

        public bool CpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr >= 0x8000)
            {
                int bankIndex = (addr >> 13) & 0x03; // (addr / 8192) % 4
                mappedAddr = (uint)(_prgBankOffsets[bankIndex] + (addr & 0x1FFF));
                return true;
            }
            return false;
        }

        public bool CpuMapWrite(ushort addr, byte data, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr >= 0x8000)
            {
                bool isEven = (addr & 1) == 0;
                switch (addr & 0xE001)
                {
                    case 0x8000: // Bank select
                        if (isEven) { _bankSelectCommand = data & 0x07; _prgBankMode = (data & 0x40) != 0; _chrA12Inversion = (data & 0x80) != 0; }
                        break;
                    case 0x8001: // Bank data
                        if (!isEven) { _bankSelectRegisters[_bankSelectCommand] = data; UpdateBanks(); }
                        break;
                    case 0xA000: // Mirroring
                        if (isEven) _mirroring = (data & 1) == 0 ? Mirroring.Vertical : Mirroring.Horizontal;
                        break;
                    case 0xA001: // PRG RAM protect
                        if (!isEven) { _prgRamEnabled = (data & 0x80) != 0; _prgRamWriteProtect = (data & 0x40) != 0; }
                        break;
                    case 0xC000: // IRQ Latch
                        if (isEven) _irqLatch = data;
                        break;
                    case 0xC001: // IRQ Reload
                        if (!isEven) { _irqCounter = 0; _irqReloadFlag = true; }
                        break;
                    case 0xE000: // IRQ Disable
                        if (isEven) { _irqEnabled = false; _irqPending = false; }
                        break;
                    case 0xE001: // IRQ Enable
                        if (!isEven) _irqEnabled = true;
                        break;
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
                int bankIndex = addr / 0x0400;
                mappedAddr = (uint)((_chrBankOffsets[bankIndex] % (_chrBankCount * 1024 * 8)) + (addr & 0x03FF));
                return true;
            }
            return false;
        }

        public bool PpuMapWrite(ushort addr, out uint mappedAddr)
        {
            if (_chrBankCount == 0)
            {
                return PpuMapRead(addr, out mappedAddr);
            }
            mappedAddr = 0;
            return false;
        }

        public void PpuClock()
        {
            if (_irqCounter == 0 || _irqReloadFlag)
            {
                _irqCounter = _irqLatch;
                _irqReloadFlag = false;
            }
            else
            {
                _irqCounter--;
            }

            if (_irqCounter == 0 && _irqEnabled)
            {
                _irqPending = true;
            }
        }

        public Mirroring GetMirroringMode() => _mirroring;
        public bool IrqState() => _irqPending;
        public void ClearIrq() => _irqPending = false;
    }
}