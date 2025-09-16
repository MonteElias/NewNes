
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using NewNes.Emulator;
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Storage.Pickers;

namespace NewNes
{
    public sealed partial class MainWindow : Window
    {
        private readonly NesCore _nesCore;
        private WriteableBitmap? _gameBitmap;
        private byte[]? _pixelBuffer; // Buffer intermedio para el renderizado (formato BGRA)
        private readonly DispatcherQueue _dispatcherQueue;

        public MainWindow()
        {
            this.InitializeComponent();
            _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
            _nesCore = new NesCore();
            _nesCore.FrameReady += OnNesFrameReady;
            this.Content.KeyDown += MainWindow_KeyDown;
            this.Content.KeyUp += MainWindow_KeyUp;
            this.Content.Focus(FocusState.Programmatic);
            this.Closed += (sender, args) => _nesCore.Stop();
        }

        private async void LoadRom_Click(object sender, RoutedEventArgs e)
        {
            var filePicker = new FileOpenPicker();
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WinRT.Interop.InitializeWithWindow.Initialize(filePicker, hwnd);
            filePicker.FileTypeFilter.Add(".nes");

            var file = await filePicker.PickSingleFileAsync();
            if (file != null)
            {
                _nesCore.LoadRom(file.Path);
                _gameBitmap = new WriteableBitmap(256, 240);
                _pixelBuffer = new byte[256 * 240 * 4]; // 256x240 píxeles, 4 bytes (BGRA) por píxel.
                GameScreen.Source = _gameBitmap;
                _nesCore.Run();
            }
        }
        private void OnNesFrameReady(object? sender, FrameReadyEventArgs e)
        {
            _dispatcherQueue.TryEnqueue(() =>
            {
                RenderFrame(e.FrameBuffer);
            });
        }
        private void RenderFrame(uint[] frameBuffer)
        {
            if (_gameBitmap == null || _pixelBuffer == null) return;
            Buffer.BlockCopy(frameBuffer, 0, _pixelBuffer, 0, _pixelBuffer.Length);
            using (var stream = _gameBitmap.PixelBuffer.AsStream())
            {
                stream.Write(_pixelBuffer, 0, _pixelBuffer.Length);
            }
            _gameBitmap.Invalidate();
        }

        private void MainWindow_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            var button = GetButtonForKey(e.Key);
            if (button.HasValue)
            {
                _nesCore.Controller1.SetButtonState(button.Value, true);
                e.Handled = true;
            }
        }

        private void MainWindow_KeyUp(object sender, KeyRoutedEventArgs e)
        {
            var button = GetButtonForKey(e.Key);
            if (button.HasValue)
            {
                _nesCore.Controller1.SetButtonState(button.Value, false);
                e.Handled = true;
            }
        }

        private Controller.Button? GetButtonForKey(Windows.System.VirtualKey key)
        {
            switch (key)
            {
                case Windows.System.VirtualKey.A: return Controller.Button.Left;
                case Windows.System.VirtualKey.D: return Controller.Button.Right;
                case Windows.System.VirtualKey.W: return Controller.Button.Up;
                case Windows.System.VirtualKey.S: return Controller.Button.Down;
                case Windows.System.VirtualKey.J: return Controller.Button.B;
                case Windows.System.VirtualKey.K: return Controller.Button.A;
                case Windows.System.VirtualKey.Enter: return Controller.Button.Start;
                case Windows.System.VirtualKey.Q: return Controller.Button.Select;
                default: return null;
            }
        }

        private async void CheckOpcodes_Click(object sender, RoutedEventArgs e)
        {
            _nesCore.Stop();
            GameScreen.Source = null;

            var filePicker = new FileOpenPicker();
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WinRT.Interop.InitializeWithWindow.Initialize(filePicker, hwnd);
            filePicker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            filePicker.FileTypeFilter.Add(".nes");

            var file = await filePicker.PickSingleFileAsync();
            if (file == null) return;

            string logPath = Path.ChangeExtension(file.Path, ".log");
            if (!File.Exists(logPath))
            {
                var dialog = new ContentDialog
                {
                    Title = "Archivo no encontrado",
                    Content = $"Se necesita el archivo '{Path.GetFileName(logPath)}' en la misma carpeta que la ROM para la verificación.",
                    CloseButtonText = "Ok",
                    XamlRoot = this.Content.XamlRoot
                };
                await dialog.ShowAsync();
                return;
            }

            Log("--- Iniciando Verificación de Opcodes (nestest) ---");
            string[] expectedLogLines = await File.ReadAllLinesAsync(logPath);

            await Task.Run(() =>
            {
                var testCore = new NesCore();
                testCore.LoadRom(file.Path);
                testCore.Cpu.PC = 0xC000;

                var logRegex = new Regex(@"^(?<PC>[0-9A-F]{4}).*A:(?<A>[0-9A-F]{2}) X:(?<X>[0-9A-F]{2}) Y:(?<Y>[0-9A-F]{2}) P:(?<P>[0-9A-F]{2}) SP:(?<SP>[0-9A-F]{2})");

                for (int i = 0; i < 7; i++)
                {
                    testCore.Cpu.Step();
                }

                for (int i = 0; i < expectedLogLines.Length - 1; i++)
                {
                    var lineBefore = logRegex.Match(expectedLogLines[i]);
                    if (!lineBefore.Success) continue;

                    if (testCore.Cpu.PC.ToString("X4") != lineBefore.Groups["PC"].Value)
                    {
                        DispatcherQueue.TryEnqueue(() => Log($"Error en línea {i + 1}: PC Mismatch ANTES de la ejecución!"));
                        DispatcherQueue.TryEnqueue(() => Log($"  Esperado: PC={lineBefore.Groups["PC"].Value}"));
                        DispatcherQueue.TryEnqueue(() => Log($"  Obtenido:  PC={testCore.Cpu.PC:X4}"));
                        DispatcherQueue.TryEnqueue(() => Log("--- Verificación Fallida ---"));
                        return;
                    }
                    do
                    {
                        testCore.ClockBus();
                    } while (testCore.Cpu.Cycles > 0);

                    var lineAfter = logRegex.Match(expectedLogLines[i + 1]);
                    if (!lineAfter.Success) continue;

                    string expectedA = lineAfter.Groups["A"].Value;
                    string expectedX = lineAfter.Groups["X"].Value;
                    string expectedY = lineAfter.Groups["Y"].Value;
                    string expectedP = lineAfter.Groups["P"].Value;
                    string expectedSP = lineAfter.Groups["SP"].Value;

                    string actualA = testCore.Cpu.A.ToString("X2");
                    string actualX = testCore.Cpu.X.ToString("X2");
                    string actualY = testCore.Cpu.Y.ToString("X2");
                    string actualP = testCore.Cpu.Status.ToString("X2");
                    string actualSP = testCore.Cpu.SP.ToString("X2");

                    if (expectedA != actualA || expectedX != actualX || expectedY != actualY || expectedP != actualP || expectedSP != actualSP)
                    {
                        DispatcherQueue.TryEnqueue(() => Log($"Error en línea {i + 1} de nestest.log: Registro incorrecto tras ejecutar instrucción en {lineBefore.Groups["PC"].Value}"));
                        DispatcherQueue.TryEnqueue(() => Log($"  Línea de Log:   {expectedLogLines[i]}"));
                        DispatcherQueue.TryEnqueue(() => Log($"  ESPERADO -> A:{expectedA} X:{expectedX} Y:{expectedY} P:{expectedP} SP:{expectedSP}"));
                        DispatcherQueue.TryEnqueue(() => Log($"  OBTENIDO -> A:{actualA} X:{actualX} Y:{actualY} P:{actualP} SP:{actualSP}"));
                        DispatcherQueue.TryEnqueue(() => Log("--- Verificación Fallida ---"));
                        return;
                    }

                    if ((i + 1) % 500 == 0)
                    {
                        DispatcherQueue.TryEnqueue(() => Log($"  ... {i + 1} / {expectedLogLines.Length} instrucciones verificadas."));
                    }
                }

                DispatcherQueue.TryEnqueue(() => Log("--- ¡Éxito! Todos los opcodes verificados correctamente. ---"));
            });
        }

        private async void RunAccuracyCoin_Click(object sender, RoutedEventArgs e)
        {
            _nesCore.Stop();
            GameScreen.Source = null;

            var filePicker = new FileOpenPicker();
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            WinRT.Interop.InitializeWithWindow.Initialize(filePicker, hwnd);
            filePicker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
            filePicker.FileTypeFilter.Add(".nes");

            var file = await filePicker.PickSingleFileAsync();
            if (file == null) return;

            Log("--- Iniciando Test de AccuracyCoin ---");
            Log($"Cargando ROM: {file.Name}");

            await Task.Run(() =>
            {
                var testCore = new NesCore();
                testCore.LoadRom(file.Path);
                const int maxCycles = 30_000_000;
                ushort lastPC = 0;
                int stablePCCounter = 0;

                for (int i = 0; i < maxCycles; i++)
                {
                    testCore.Cpu.Step();
                    byte testStatus = testCore.Cpu.Read(0x6000);

                    if (testStatus > 0x00)
                    {
                        if (testStatus == 0x80)
                        {
                            DispatcherQueue.TryEnqueue(() => Log("!!! FALLO: Test Timed Out (código $80)"));
                        }
                        else
                        {
                            DispatcherQueue.TryEnqueue(() => Log($"!!! FALLO: Código de Error ${testStatus:X2}"));
                            DispatcherQueue.TryEnqueue(() => Log("Revisa la documentación de AccuracyCoin para este fallo."));
                        }
                        return;
                    }

                    if (testCore.Cpu.PC == lastPC)
                    {
                        stablePCCounter++;
                        if (stablePCCounter > 500)
                        {
                            DispatcherQueue.TryEnqueue(() => Log("¡¡¡ ÉXITO: La ROM ha entrado en un bucle de finalización! ¡Todas las pruebas pasaron!"));
                            DispatcherQueue.TryEnqueue(() => Log($"Bucle infinito en PC: ${testCore.Cpu.PC:X4}"));
                            return;
                        }
                    }
                    else
                    {
                        lastPC = testCore.Cpu.PC;
                        stablePCCounter = 0;
                    }
                }

                DispatcherQueue.TryEnqueue(() => Log("--- Test Inconcluso: Se alcanzó el número máximo de ciclos. ---"));
            });
        }

        private void Log(string message)
        {
            Debug.WriteLine(message);
        }
    }
}