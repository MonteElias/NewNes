
namespace NewNes.Emulator.Mappers
{

    public class Mapper2 : IMapper
    {
        private readonly byte _prgBankCount;
        private readonly Mirroring _initialMirroring;

        private int _switchableBankOffset;
        private readonly int _fixedBankOffset;

        public Mapper2(byte prgBanks, byte chrBanks, Mirroring initialMirroring)
        {
            _prgBankCount = prgBanks;
            _initialMirroring = initialMirroring;
            _fixedBankOffset = (_prgBankCount - 1) * 0x4000; // 0x4000 = 16KB

            Reset();
        }

        public void Reset()
        {
            _switchableBankOffset = 0;
        }

        public bool CpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr >= 0x8000)
            {
                if (addr >= 0xC000)
                {
                    mappedAddr = (uint)(_fixedBankOffset + (addr & 0x3FFF));
                }
                else
                {
                    mappedAddr = (uint)(_switchableBankOffset + (addr & 0x3FFF));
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
                int selectedBank = data % _prgBankCount;
                _switchableBankOffset = selectedBank * 0x4000;
                return true;
            }
            return false;
        }

        public bool PpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = addr;
            return addr <= 0x1FFF;
        }

        public bool PpuMapWrite(ushort addr, out uint mappedAddr)
        {
            mappedAddr = addr;
            return addr <= 0x1FFF;
        }

        public Mirroring GetMirroringMode() => _initialMirroring;
        public void PpuClock() { }
        public bool IrqState() => false;
        public void ClearIrq() { }
    }
}