
using System;

namespace NewNes.Emulator.Mappers
{

    public class Mapper106 : IMapper
    {
        private readonly int _prgBankCount16k;
        private readonly Mirroring _mirroring;

        private int _prgBankSelect;
        private int _chrBankSelect;

        public Mapper106(byte prgBanks, byte chrBanks, Mirroring initialMirroring)
        {

            _prgBankCount16k = prgBanks;
            _mirroring = initialMirroring;
            Reset();
        }

        public void Reset()
        {
            _prgBankSelect = 0;
            _chrBankSelect = 0;
        }

        public bool CpuMapRead(ushort addr, out uint mappedAddr)
        {
            mappedAddr = 0;

            if (addr >= 0x8000)
            {
                if (addr >= 0xC000)
                {

                    int fixedBank = _prgBankCount16k - 1;
                    mappedAddr = (uint)(fixedBank * 0x4000) + (uint)(addr & 0x3FFF);
                }
                else 
                {
                    mappedAddr = (uint)(_prgBankSelect * 0x4000) + (uint)(addr & 0x3FFF);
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
                if ((addr & 1) == 0)
                {
                    _chrBankSelect = data & 0x0F;
                }
                else
                {
                    _prgBankSelect = data & 0x0F;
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
                mappedAddr = (uint)(_chrBankSelect * 0x2000) + addr;
                return true;
            }

            return false;
        }

        public bool PpuMapWrite(ushort addr, out uint mappedAddr)
        {
            return PpuMapRead(addr, out mappedAddr);
        }

        public Mirroring GetMirroringMode()
        {
            return _mirroring;
        }

        public bool IrqState()
        {
            return false;
        }

        public void ClearIrq()
        {
        }

        public void PpuClock()
        {
        }
    }
}