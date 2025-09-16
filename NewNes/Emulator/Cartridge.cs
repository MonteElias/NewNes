
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using NewNes.Emulator.Mappers;

namespace NewNes.Emulator
{
    public class Cartridge
    {
        private byte[] _prgMemory;
        private byte[] _chrMemory;
        private readonly byte[] _prgRam = new byte[8192];

        private byte _mapperId;
        private byte _prgBanks;
        private byte _chrBanks;

        public IMapper Mapper { get; private set; }
        public Mirroring InitialMirroring { get; private set; }

        public Cartridge(string filePath)
        {
            byte[] header = new byte[16];
            using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
            {
                fs.Read(header, 0, 16);
                if (Encoding.ASCII.GetString(header, 0, 4) != "NES\x1a")
                    throw new Exception("Formato de ROM no válido.");

                _prgBanks = header[4];
                _prgMemory = new byte[_prgBanks * 16384];
                fs.Read(_prgMemory, 0, _prgMemory.Length);

                _chrBanks = header[5];
                if (_chrBanks == 0)
                {
                    _chrMemory = new byte[8192]; 
                }
                else
                {
                    _chrMemory = new byte[_chrBanks * 8192];
                    fs.Read(_chrMemory, 0, _chrMemory.Length);
                }

                _mapperId = (byte)(((header[6] & 0xF0) >> 4) | (header[7] & 0xF0));
                InitialMirroring = (header[6] & 0x01) != 0 ? Mirroring.Vertical : Mirroring.Horizontal;

                switch (_mapperId)
                {
                    case 0: Mapper = new Mapper0(_prgBanks, _chrBanks, InitialMirroring); break;
                    case 1: Mapper = new Mapper1(_prgBanks, _chrBanks, InitialMirroring); break;
                    case 2: Mapper = new Mapper2(_prgBanks, _chrBanks, InitialMirroring); break;
                    case 3: Mapper = new Mapper3(_prgBanks, _chrBanks, InitialMirroring); break;
                    case 4: Mapper = new Mapper4(_prgBanks, _chrBanks, InitialMirroring); break;
                    case 106: Mapper = new Mapper106(_prgBanks, _chrBanks, InitialMirroring); break;
                    default: throw new NotImplementedException($"Mapper {_mapperId} no implementado.");
                }
            }

            LogRomInfo(filePath, header);
        }

        private void LogRomInfo(string filePath, byte[] header)
        {
            var sb = new StringBuilder();
            sb.AppendLine("--- ROM Information Loaded ---");

            sb.AppendLine($"  Game: {Path.GetFileNameWithoutExtension(filePath)}");

            string format = ((header[7] & 0x0C) == 0x08) ? "NES 2.0" : "iNES 1.0";
            sb.AppendLine($"  Format: {format}");
            sb.AppendLine($"  Mapper ID: {_mapperId}");
            sb.AppendLine($"  PRG ROM: {_prgBanks * 16} KB");
            if (_chrBanks == 0)
            {
                sb.AppendLine("  CHR RAM: 8 KB");
            }
            else
            {
                sb.AppendLine($"  CHR ROM: {_chrBanks * 8} KB");
            }
            sb.AppendLine($"  PRG RAM: {_prgRam.Length / 1024} KB (Work/Save RAM)");
            sb.AppendLine($"  Mirroring: {InitialMirroring}");
            sb.AppendLine("----------------------------");
            Debug.Write(sb.ToString());
        }

        public void Reset() => Mapper?.Reset();

        public bool CpuRead(ushort addr, out byte data)
        {
            data = 0;

            if (addr >= 0x6000 && addr <= 0x7FFF)
            {
                data = _prgRam[addr & 0x1FFF];
                return true;
            }

            if (Mapper.CpuMapRead(addr, out uint mappedAddr))
            {
                data = _prgMemory[mappedAddr];
                return true;
            }
            return false;
        }

        public bool CpuWrite(ushort addr, byte data)
        {
            if (addr >= 0x6000 && addr <= 0x7FFF)
            {
                _prgRam[addr & 0x1FFF] = data;
                return true;
            }

            if (Mapper.CpuMapWrite(addr, data, out uint mappedAddr))
            {
                return true;
            }
            return false;
        }

        public bool PpuRead(ushort addr, out byte data)
        {
            data = 0;
            if (Mapper.PpuMapRead(addr, out uint mappedAddr)) { data = _chrMemory[mappedAddr]; return true; }
            return false;
        }

        public bool PpuWrite(ushort addr, byte data)
        {
            if (Mapper.PpuMapWrite(addr, out uint mappedAddr))
            {
                if (_chrBanks == 0) { _chrMemory[mappedAddr] = data; return true; }
            }
            return false;
        }
    }
}