
namespace NewNes.Emulator.Mappers
{
    public class Mapper0 : IMapper
    {
        private readonly byte _prgBanks;
        private readonly byte _chrBanks;
        private readonly Mirroring _initialMirroring;

        public Mapper0(byte prgBanks, byte chrBanks, Mirroring initialMirroring)
        {
            _prgBanks = prgBanks;
            _chrBanks = chrBanks;
            _initialMirroring = initialMirroring;
        }

        public bool CpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr >= 0x8000 && addr <= 0xFFFF)
            {
                mappedAddr = (uint)(addr & (_prgBanks > 1 ? 0x7FFF : 0x3FFF));
                return true;
            }
            return false;
        }

        public bool CpuMapWrite(ushort addr, byte data, out uint mappedAddr)
        {
            mappedAddr = 0;
            return false;
        }

        public bool PpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr >= 0x0000 && addr <= 0x1FFF)
            {
                mappedAddr = addr;
                return true;
            }
            return false;
        }

        public bool PpuMapWrite(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (_chrBanks == 0 && addr >= 0x0000 && addr <= 0x1FFF)
            {
                mappedAddr = addr;
                return true;
            }
            return false;
        }

        public void Reset() { }
        public void PpuClock() { }
        public Mirroring GetMirroringMode() => _initialMirroring;
        public bool IrqState() => false;
        public void ClearIrq() { }
    }
}