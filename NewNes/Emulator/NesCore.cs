
using NAudio.Wave;
using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace NewNes.Emulator
{
    public class NesCore : IDisposable
    {
        private readonly Bus _bus;
        private Task? _emulationTask;
        private CancellationTokenSource? _cancellationTokenSource;
        private readonly object _stateLock = new object();

        private readonly WaveOutEvent _waveOut;
        private readonly BufferedWaveProvider _waveProvider;

        private const int AUDIO_SAMPLE_RATE = 44100;
        private const double TARGET_FPS = 60.0988;
        private const int SAMPLES_PER_FRAME = (int)(AUDIO_SAMPLE_RATE / TARGET_FPS);
        private const int BYTES_PER_SAMPLE = 2;
        private const int TARGET_BUFFERED_FRAMES = 2;
        private const int TARGET_BUFFERED_BYTES = SAMPLES_PER_FRAME * BYTES_PER_SAMPLE * TARGET_BUFFERED_FRAMES;

        public event EventHandler<FrameReadyEventArgs>? FrameReady;
        public EmulatorState State { get; private set; }

        public Cpu Cpu => _bus.Cpu;
        public Controller Controller1 => _bus.Controller1;
        public Controller Controller2 => _bus.Controller2;

        private readonly uint[] _frameBuffer = new uint[256 * 240];

        public void ClockBus()
        {
            _bus.Clock();
        }

        public NesCore()
        {
            _waveProvider = new BufferedWaveProvider(new WaveFormat(AUDIO_SAMPLE_RATE, 16, 1));
            _waveProvider.BufferDuration = TimeSpan.FromMilliseconds(300);
            _waveProvider.DiscardOnBufferOverflow = true;
            _waveOut = new WaveOutEvent { DesiredLatency = 150 };
            _waveOut.Init(_waveProvider);
            _bus = new Bus(_waveProvider);
            State = EmulatorState.Stopped;
        }

        public void LoadRom(string romPath)
        {
            lock (_stateLock)
            {
                if (State != EmulatorState.Stopped) Stop();
                _waveProvider.ClearBuffer();
                var cartridge = new Cartridge(romPath);
                _bus.InsertCartridge(cartridge);
                _bus.Reset();
                State = EmulatorState.Paused;
            }
        }

        public void Run()
        {
            lock (_stateLock)
            {
                if (State == EmulatorState.Running) return;
                State = EmulatorState.Running;
                if (_waveOut.PlaybackState != PlaybackState.Playing) _waveOut.Play();
                _cancellationTokenSource = new CancellationTokenSource();
                _emulationTask = Task.Run(EmulationLoop, _cancellationTokenSource.Token);
            }
        }

        public void Pause()
        {
            lock (_stateLock)
            {
                if (State != EmulatorState.Running) return;
                if (_waveOut.PlaybackState == PlaybackState.Playing) _waveOut.Pause();
                _cancellationTokenSource!.Cancel();
                _emulationTask!.Wait();
                State = EmulatorState.Paused;
            }
        }

        public void Stop()
        {
            if (State == EmulatorState.Running) Pause();
            lock (_stateLock)
            {
                _waveOut.Stop();
                State = EmulatorState.Stopped;
            }
        }

        public void Dispose()
        {
            Stop();
            _waveOut.Dispose();
        }

        private void EmulationLoop()
        {
            var stopwatch = new System.Diagnostics.Stopwatch();
            double frameDurationMs = 1000.0 / TARGET_FPS; // ~16.6 ms
            double nextFrameTime = stopwatch.Elapsed.TotalMilliseconds;

            stopwatch.Start();

            while (!_cancellationTokenSource!.IsCancellationRequested)
            {
                do
                {
                    _bus.Clock();
                } while (!_bus.IsFrameComplete());

                RenderFrameToBuffer();
                FrameReady?.Invoke(this, new FrameReadyEventArgs(_frameBuffer));

                nextFrameTime += frameDurationMs;
                double now = stopwatch.Elapsed.TotalMilliseconds;
                double sleep = nextFrameTime - now;

                if (sleep > 1)
                {
                    Thread.Sleep((int)sleep);
                }
                else if (sleep < -frameDurationMs)
                {
                    nextFrameTime = now;
                }
            }
        }
        private void RenderFrameToBuffer()
        {
            Buffer.BlockCopy(_bus.Ppu.Screen, 0, _frameBuffer, 0, _frameBuffer.Length * 4);
        }
    }
}