
using NAudio.Wave;

namespace NewNes.Emulator
{
    public class Bus
    {
        private readonly byte[] _cpuRam = new byte[2048];
        public Cartridge? Cartridge { get; private set; }

        public Cpu Cpu { get; }
        public Ppu Ppu { get; }
        public Apu Apu { get; }
        public Controller Controller1 { get; }
        public Controller Controller2 { get; }

        private byte _dmaPage = 0x00;
        private byte _dmaAddr = 0x00;
        private byte _dmaData = 0x00;

        private bool _dmaPending = false;
        private bool _dmaActive = false;
        private int _dmaDummyCycles = 1;

        private ulong _totalCycles = 0;
        private byte _lastDataBusValue = 0x00;

        public Bus(BufferedWaveProvider waveProvider)
        {
            Cpu = new Cpu(this);
            Ppu = new Ppu(this);
            Apu = new Apu(this, waveProvider);
            Controller1 = new Controller();
            Controller2 = new Controller();
        }

        public void InsertCartridge(Cartridge cartridge)
        {
            this.Cartridge = cartridge;
            Ppu.ConnectCartridge(cartridge);
        }

        public void Reset()
        {
            Cartridge?.Reset();
            Cpu.Reset();
            Ppu.Reset();
            Apu.Reset();
            _totalCycles = 0;
            _dmaPending = false;
            _dmaActive = false;
            _dmaPage = 0x00;
            _dmaAddr = 0x00;
            _dmaDummyCycles = 1;
        }

        public void Clock()
        {
            Ppu.Clock();

            if (_totalCycles % 3 == 0)
            {
                Apu.Clock();

                if (Apu.DmcStallCycles > 0)
                {
                }
                else if (_dmaActive)
                {
                    if (_dmaDummyCycles > 0)
                    {
                        _dmaDummyCycles--;
                    }
                    else
                    {
                        if (_totalCycles % 2 == 0)
                        {
                            _dmaData = Read((ushort)((_dmaPage << 8) | _dmaAddr), true);
                        }
                        else
                        {
                            Ppu.WriteOamData(_dmaData);
                            _dmaAddr++;
                            if (_dmaAddr == 0x00)
                            {
                                _dmaActive = false;
                                _dmaPending = false;
                            }
                        }
                    }
                }
                else
                {
                    Cpu.Step();
                }

                if (Cartridge?.Mapper.IrqState() ?? false)
                {
                    Cartridge.Mapper.ClearIrq();
                    Cpu.Irq();
                }
            }

            if (Ppu.Nmi)
            {
                Ppu.Nmi = false;
                Cpu.Nmi();
            }

            _totalCycles++;
        }

        public void Write(ushort addr, byte data)
        {
            _lastDataBusValue = data;
            if (Cartridge != null && Cartridge.CpuWrite(addr, data))
            {
            }
            else if (addr <= 0x1FFF)
            {
                _cpuRam[addr & 0x07FF] = data;
            }
            else if (addr <= 0x3FFF)
            {
                Ppu.CpuWrite(addr, data);
            }
            else if (addr >= 0x4000 && addr <= 0x4017)
            {
                if (addr == 0x4014)
                {
                    _dmaPage = data;
                    _dmaAddr = 0;
                    _dmaPending = true;
                    _dmaActive = true;
                    _dmaDummyCycles = (_totalCycles % 2 == 1) ? 2 : 1;
                }
                else if (addr == 0x4016)
                {
                    Controller1.Strobe(data);
                    Controller2.Strobe(data);
                }
                else
                {
                    Apu.Write(addr, data);
                }
            }
        }

        public byte Read(ushort addr, bool readOnly = false)
        {
            byte data = _lastDataBusValue;
            if (Cartridge != null && Cartridge.CpuRead(addr, out data))
            {
            }
            else if (addr <= 0x1FFF)
            {
                data = _cpuRam[addr & 0x07FF];
            }
            else if (addr <= 0x3FFF)
            {
                data = Ppu.CpuRead(addr, _lastDataBusValue);
            }
            else if (addr >= 0x4015 && addr <= 0x4017)
            {
                if (addr == 0x4015)
                {
                    data = Apu.Read(addr);
                }
                else if (addr == 0x4016)
                {
                    data = Controller1.Read();
                }
                else // addr == 0x4017
                {
                    data = Controller2.Read();
                }
            }

            if (!readOnly)
            {
                _lastDataBusValue = data;
            }
            return data;
        }

        public bool IsFrameComplete()
        {
            if (Ppu.FrameComplete)
            {
                Ppu.FrameComplete = false;
                return true;
            }
            return false;
        }
    }
}