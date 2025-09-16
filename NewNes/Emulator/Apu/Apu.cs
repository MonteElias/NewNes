
using System;
using NAudio.Wave;

namespace NewNes.Emulator
{
    public class Apu
    {
        private readonly Bus _bus;
        private readonly BufferedWaveProvider _waveProvider;
        private const double CPU_FREQUENCY_NTSC = 1789773.0;
        private const int SAMPLE_RATE = 44100;
        private readonly double _cyclesPerSample;
        private double _sampleClockCounter = 0;

        private readonly PulseChannel _pulse1;
        private readonly PulseChannel _pulse2;
        private readonly TriangleChannel _triangle;
        private readonly NoiseChannel _noise;
        private readonly DmcChannel _dmc;

        private readonly FrameCounter _frameCounter;
        private ulong _cycle = 0;
        private static readonly float[] _pulseTable = new float[31];
        private static readonly float[] _tndTable = new float[203];
        private bool _frameInterrupt = false;


        private float _lastRawOutput = 0.0f;
        private float _lastFilteredOutput = 0.0f;

        public int DmcStallCycles => _dmc.StallCycles;

        public Apu(Bus bus, BufferedWaveProvider waveProvider)
        {
            _bus = bus;
            _waveProvider = waveProvider;
            _pulse1 = new PulseChannel(isPulse2: false);
            _pulse2 = new PulseChannel(isPulse2: true);
            _triangle = new TriangleChannel();
            _noise = new NoiseChannel();
            _dmc = new DmcChannel(bus);
            _frameCounter = new FrameCounter();
            _frameCounter.OnQuarterFrame += OnQuarterFrame;
            _frameCounter.OnHalfFrame += OnHalfFrame;
            _frameCounter.OnFrameInterrupt += () => _frameInterrupt = true;

            for (int i = 0; i < 31; i++) _pulseTable[i] = 95.52f / (8128.0f / i + 100);
            for (int i = 0; i < 203; i++) _tndTable[i] = 163.67f / (24329.0f / i + 100);

            _cyclesPerSample = CPU_FREQUENCY_NTSC / SAMPLE_RATE;
        }

        public void Reset()
        {
            _cycle = 0;
            _frameInterrupt = false;
            _sampleClockCounter = 0;
            _lastRawOutput = 0.0f;
            _lastFilteredOutput = 0.0f;
            Write(0x4015, 0x00);
            _frameCounter.Reset();
        }

        public void Clock()
        {
            _triangle.ClockTimer();

            if ((_cycle & 1) == 0)
            {
                _pulse1.ClockTimer();
                _pulse2.ClockTimer();
                _noise.ClockTimer();
                _dmc.Clock();
                _frameCounter.Clock();
            }

            if (_frameInterrupt)
            {
                _bus.Cpu.Irq();
                _frameInterrupt = false;
            }

            _sampleClockCounter++;
            if (_sampleClockCounter >= _cyclesPerSample)
            {
                _sampleClockCounter -= _cyclesPerSample;
                SampleAndBufferOutput();
            }

            _cycle++;
        }

        private void SampleAndBufferOutput()
        {
            byte pulse1Out = _pulse1.GetOutput();
            byte pulse2Out = _pulse2.GetOutput();
            byte triangleOut = _triangle.GetOutput();
            byte noiseOut = _noise.GetOutput();
            byte dmcOut = _dmc.GetOutput();

            float pulseOut = _pulseTable[pulse1Out + pulse2Out];
            float tndOut = _tndTable[3 * triangleOut + 2 * noiseOut + dmcOut];
            float rawOutput = pulseOut + tndOut;

            float filteredOutput = rawOutput - _lastRawOutput + 0.996f * _lastFilteredOutput;
            _lastRawOutput = rawOutput;
            _lastFilteredOutput = filteredOutput;

            filteredOutput = _lastFilteredOutput + (filteredOutput - _lastFilteredOutput) * (float)(_cyclesPerSample / (1.0f / (2.0f * Math.PI * 14000.0f))); // Un LPF a 14kHz
                                                                                                                                                              // Simplifiquemos para que sea más legible y robusto. La media simple es sorprendentemente efectiva y estable.
            filteredOutput = (_lastFilteredOutput + filteredOutput) * 0.5f;
            _lastFilteredOutput = filteredOutput;

            float finalSample = filteredOutput * 0.6f * short.MaxValue;

            if (finalSample > short.MaxValue) finalSample = short.MaxValue;
            if (finalSample < short.MinValue) finalSample = short.MinValue;

            short outputSampleShort = (short)finalSample;
            byte[] sampleBytes = BitConverter.GetBytes(outputSampleShort);
            if (_waveProvider.BufferedBytes < _waveProvider.BufferLength - 4)
                _waveProvider.AddSamples(sampleBytes, 0, 2);
        }

        private void OnQuarterFrame()
        {
            _pulse1.ClockEnvelope();
            _pulse2.ClockEnvelope();
            _triangle.ClockLinearCounter();
            _noise.ClockEnvelope();
        }

        private void OnHalfFrame()
        {
            _pulse1.ClockLengthCounter();
            _pulse1.ClockSweep();
            _pulse2.ClockLengthCounter();
            _pulse2.ClockSweep();
            _triangle.ClockLengthCounter();
            _noise.ClockLengthCounter();
        }

        public byte Read(ushort addr)
        {
            if (addr == 0x4015)
            {
                byte status = 0;
                if (_pulse1.LengthCounter > 0) status |= 0x01;
                if (_pulse2.LengthCounter > 0) status |= 0x02;
                if (_triangle.LengthCounter > 0) status |= 0x04;
                if (_noise.LengthCounter > 0) status |= 0x08;
                if (_dmc.HasSample()) status |= 0x10;
                if (_frameInterrupt) status |= 0x40;
                if (_dmc.IsInterrupt()) status |= 0x80;
                _frameInterrupt = false;
                return status;
            }
            return 0;
        }

        public void Write(ushort addr, byte data)
        {
            switch (addr)
            {
                case 0x4000: _pulse1.WriteRegister(0, data); break;
                case 0x4001: _pulse1.WriteRegister(1, data); break;
                case 0x4002: _pulse1.WriteRegister(2, data); break;
                case 0x4003: _pulse1.WriteRegister(3, data); break;
                case 0x4004: _pulse2.WriteRegister(0, data); break;
                case 0x4005: _pulse2.WriteRegister(1, data); break;
                case 0x4006: _pulse2.WriteRegister(2, data); break;
                case 0x4007: _pulse2.WriteRegister(3, data); break;
                case 0x4008: _triangle.WriteRegister(0, data); break;
                case 0x400A: _triangle.WriteRegister(2, data); break;
                case 0x400B: _triangle.WriteRegister(3, data); break;
                case 0x400C: _noise.WriteRegister(0, data); break;
                case 0x400E: _noise.WriteRegister(2, data); break;
                case 0x400F: _noise.WriteRegister(3, data); break;
                case 0x4010: _dmc.WriteRegister(0, data); break;
                case 0x4011: _dmc.WriteRegister(1, data); break;
                case 0x4012: _dmc.WriteRegister(2, data); break;
                case 0x4013: _dmc.WriteRegister(3, data); break;
                case 0x4015:
                    _pulse1.SetEnabled((data & 0x01) != 0);
                    _pulse2.SetEnabled((data & 0x02) != 0);
                    _triangle.SetEnabled((data & 0x04) != 0);
                    _noise.SetEnabled((data & 0x08) != 0);
                    _dmc.SetEnabled((data & 0x10) != 0);
                    break;
                case 0x4017:
                    _frameCounter.Write(data);
                    break;
            }
        }
    }
}