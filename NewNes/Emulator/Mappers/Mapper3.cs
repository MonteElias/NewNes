using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NewNes.Emulator.Mappers
{

    public class Mapper3 : IMapper
    {
        private readonly byte _prgBankCount;
        private readonly byte _chrBankCount;
        private readonly Mirroring _initialMirroring;
        private int _chrBankOffset;

        public Mapper3(byte prgBanks, byte chrBanks, Mirroring initialMirroring)
        {
            _prgBankCount = prgBanks;
            _chrBankCount = chrBanks;
            _initialMirroring = initialMirroring;

            Reset();
        }

        public void Reset()
        {
            _chrBankOffset = 0;
        }

        public bool CpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr >= 0x8000)
            {
                mappedAddr = (uint)(addr & (_prgBankCount == 1 ? 0x3FFF : 0x7FFF));
                return true;
            }
            return false;
        }

        public bool CpuMapWrite(ushort addr, byte data, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr >= 0x8000)
            {
                if (_chrBankCount > 0)
                {
                    int selectedBank = data % _chrBankCount;
                    _chrBankOffset = selectedBank * 0x2000; // 0x2000 = 8KB
                }
                return true;
            }
            return false;
        }

        public bool PpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;
            if (addr <= 0x1FFF)
            {
                mappedAddr = (uint)(_chrBankOffset + addr);
                return true;
            }
            return false;
        }

        public bool PpuMapWrite(ushort addr, out uint mappedAddr)
        {
            if (_chrBankCount == 0 && addr <= 0x1FFF)
            {
                mappedAddr = (uint)(_chrBankOffset + addr);
                return true;
            }
            mappedAddr = 0;
            return false;
        }

        public Mirroring GetMirroringMode() => _initialMirroring;
        public void PpuClock() { }
        public bool IrqState() => false;
        public void ClearIrq() { }
    }
}