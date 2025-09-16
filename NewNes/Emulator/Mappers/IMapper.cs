
namespace NewNes.Emulator.Mappers
{
    public enum Mirroring
    {
        Horizontal,
        Vertical,
        OneScreenLo,
        OneScreenHi,
    }

    public interface IMapper
    {
        bool CpuMapRead(ushort addr, out uint mappedAddr);

        bool CpuMapWrite(ushort addr, byte data, out uint mappedAddr);

        bool PpuMapRead(ushort addr, out uint mappedAddr);
        bool PpuMapWrite(ushort addr, out uint mappedAddr);

        void Reset();
        void PpuClock();
        Mirroring GetMirroringMode();
        bool IrqState();
        void ClearIrq();
    }
}