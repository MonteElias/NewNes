
using NewNes.Emulator.Mappers;
using System;
using System.Diagnostics;

namespace NewNes.Emulator
{
    public class Ppu
    {
        private static readonly uint[] _nesPalette = new uint[64]
        {
            0xFF7C7C7C, 0xFF0000FC, 0xFF0000BC, 0xFF4428BC, 0xFF940084, 0xFFA80020, 0xFFA81000, 0xFF881400,
            0xFF503000, 0xFF007800, 0xFF006800, 0xFF005800, 0xFF004058, 0xFF000000, 0xFF000000, 0xFF000000,
            0xFFBCBCBC, 0xFF0078F8, 0xFF0058F8, 0xFF6844FC, 0xFFD800CC, 0xFFE400A0, 0xFFE43468, 0xFFD85C20,
            0xFFC07400, 0xFF888800, 0xFF00A800, 0xFF00A000, 0xFF00883C, 0xFF006888, 0xFF000000, 0xFF000000,
            0xFFF8F8F8, 0xFF3CBCFC, 0xFF6888FC, 0xFF9878F8, 0xFFF878F8, 0xFFF85898, 0xFFF87858, 0xFFFCA044,
            0xFFF8B800, 0xFFB8F818, 0xFF58D854, 0xFF58F898, 0xFF00E8D8, 0xFF787878, 0xFF000000, 0xFF000000,
            0xFFF8F8F8, 0xFFA4E4FC, 0xFFC0D4FC, 0xFFD4C8F8, 0xFFF8C0F8, 0xFFF8B8D0, 0xFFF8C8B8, 0xFFFCDCB0,
            0xFFFCE4A0, 0xFFE0F8A0, 0xFFB0F0B0, 0xFFB0FCD4, 0xFFC8F8F8, 0xFFD8D8D8, 0xFF000000, 0xFF000000
        };

        private readonly Bus _bus;
        private Cartridge? _cartridge;

        // --- Memoria Interna de la PPU ---
        private readonly byte[] _nameTableData = new byte[2 * 1024]; // 2KB de VRAM para las Name Tables
        private readonly byte[] _paletteTable = new byte[32];

        // --- Object Attribute Memory (OAM) ---
        private readonly byte[] _oam = new byte[256];
        private readonly byte[] _secondaryOam = new byte[32];

        // --- Registros de la PPU ---
        private byte _ppuCtrl, _ppuMask, _ppuStatus, _oamAddr;

        // --- Lógica de Direccionamiento de VRAM ---
        private ushort _vramAddr;  // Dirección 'v'
        private ushort _tempAddr;  // Dirección 't'
        private byte _fineX;       // Desplazamiento 'x'
        private bool _writeToggle; // Alternador 'w'

        // --- Lógica de Renderizado de Fondo ---
        private byte _bgNextTileId, _bgNextTileAttrib, _bgNextTileLsb, _bgNextTileMsb;
        private ushort _bgShifterPatternLo, _bgShifterPatternHi, _bgShifterAttribLo, _bgShifterAttribHi;

        // --- Lógica de Renderizado de Sprites ---
        private readonly byte[] _spriteScanline_X = new byte[8];
        private readonly byte[] _spriteScanline_Attrib = new byte[8];
        private readonly byte[] _spriteScanline_PatternLo = new byte[8];
        private readonly byte[] _spriteScanline_PatternHi = new byte[8];
        private int _spriteCount;
        private bool _spriteZeroHitPossible, _spriteZeroBeingRendered;

        // --- Estado y Sincronización ---
        private int _scanline;
        private int _cycle;
        private byte _ppuDataBuffer;

        // --- Señales de Salida ---
        public bool Nmi { get; set; }
        public bool FrameComplete { get; set; }
        // El buffer de pantalla ahora es un array 1D de uint para almacenar colores ARGB.
        public uint[] Screen { get; } = new uint[256 * 240];

        // --- Propiedades Helper ---
        private bool NmiEnable => (_ppuCtrl & 0x80) != 0;
        private bool SpriteSize => (_ppuCtrl & 0x20) != 0;
        private ushort BgPatternTableAddr => (_ppuCtrl & 0x10) == 0 ? (ushort)0x0000 : (ushort)0x1000;
        private ushort SpritePatternTableAddr => (_ppuCtrl & 0x08) == 0 ? (ushort)0x0000 : (ushort)0x1000;
        private bool VramAddrIncrement32 => (_ppuCtrl & 0x04) != 0;
        private bool ShowBackground => (_ppuMask & 0x08) != 0;
        private bool ShowSprites => (_ppuMask & 0x10) != 0;
        private bool RenderEnabled => ShowBackground || ShowSprites;
        private bool ShowGrayscale => (_ppuMask & 0x01) != 0;

        public Ppu(Bus bus) { _bus = bus; Reset(); }
        public void ConnectCartridge(Cartridge cartridge) => _cartridge = cartridge;
        public void Reset() { _ppuCtrl = 0; _ppuMask = 0; _ppuStatus = 0; _vramAddr = 0; _tempAddr = 0; _fineX = 0; _writeToggle = false; _scanline = -1; _cycle = 0; _ppuDataBuffer = 0; Nmi = false; FrameComplete = false; }
        public byte CpuRead(ushort addr, byte busValue) { addr &= 0x0007; byte data = 0; switch (addr) { case 2: data = (byte)((_ppuStatus & 0xE0) | (_ppuDataBuffer & 0x1F)); _ppuStatus &= 0x7F; _writeToggle = false; break; case 4: data = _oam[_oamAddr]; break; case 7: data = _ppuDataBuffer; _ppuDataBuffer = PpuRead(_vramAddr); if (_vramAddr >= 0x3F00) data = _ppuDataBuffer; _vramAddr += (ushort)(VramAddrIncrement32 ? 32 : 1); break; } return data; }
        public void CpuWrite(ushort addr, byte data) { addr &= 0x0007; switch (addr) { case 0: bool wasNmiEnabled = NmiEnable; _ppuCtrl = data; if (!wasNmiEnabled && NmiEnable && (_ppuStatus & 0x80) != 0) Nmi = true; _tempAddr = (ushort)((_tempAddr & 0xF3FF) | ((data & 0x03) << 10)); break; case 1: _ppuMask = data; break; case 3: _oamAddr = data; break; case 4: _oam[_oamAddr++] = data; break; case 5: if (!_writeToggle) { _tempAddr = (ushort)((_tempAddr & 0xFFE0) | (data >> 3)); _fineX = (byte)(data & 0x07); _writeToggle = true; } else { _tempAddr = (ushort)((_tempAddr & 0x8C1F) | ((data & 0xF8) << 2) | ((data & 0x07) << 12)); _writeToggle = false; } break; case 6: if (!_writeToggle) { _tempAddr = (ushort)((_tempAddr & 0x00FF) | ((data & 0x3F) << 8)); _writeToggle = true; } else { _tempAddr = (ushort)((_tempAddr & 0xFF00) | data); _vramAddr = _tempAddr; _writeToggle = false; } break; case 7: PpuWrite(_vramAddr, data); _vramAddr += (ushort)(VramAddrIncrement32 ? 32 : 1); break; } }
        public void WriteOamData(byte data) => _oam[_oamAddr++] = data;

        private ushort MapNametableAddress(ushort addr)
        {
            addr &= 0x0FFF;
            var mode = _cartridge?.Mapper.GetMirroringMode() ?? Mirroring.Horizontal;

            switch (mode)
            {
                case Mirroring.Vertical:
                    return (ushort)(addr & 0x07FF);

                case Mirroring.Horizontal:
                default:
                    if ((addr & 0x0800) != 0)
                        return (ushort)(0x0400 + (addr & 0x03FF));
                    else
                        return (ushort)(addr & 0x03FF);
            }
        }

        private byte PpuRead(ushort addr) { addr &= 0x3FFF; if (_cartridge != null && _cartridge.PpuRead(addr, out byte data)) return data; if (addr >= 0x2000 && addr <= 0x3EFF) return _nameTableData[MapNametableAddress(addr)]; if (addr >= 0x3F00 && addr <= 0x3FFF) { addr &= 0x001F; if (addr == 0x0010 || addr == 0x0014 || addr == 0x0018 || addr == 0x001C) addr -= 0x10; return (byte)(_paletteTable[addr] & (ShowGrayscale ? 0x30 : 0x3F)); } return 0; }
        private void PpuWrite(ushort addr, byte data) { addr &= 0x3FFF; if (_cartridge != null && _cartridge.PpuWrite(addr, data)) return; if (addr >= 0x2000 && addr <= 0x3EFF) _nameTableData[MapNametableAddress(addr)] = data; else if (addr >= 0x3F00 && addr <= 0x3FFF) { addr &= 0x001F; if (addr == 0x0010 || addr == 0x0014 || addr == 0x0018 || addr == 0x001C) addr -= 0x10; _paletteTable[addr] = data; } }

        public void Clock()
        {
            if (_scanline >= -1 && _scanline < 240)
            {
                if (_cycle == 260 && RenderEnabled)
                {
                    _cartridge?.Mapper.PpuClock();
                }
                if (_scanline == -1 && _cycle == 1) { _ppuStatus &= 0x1F; _spriteZeroHitPossible = false; _spriteZeroBeingRendered = false; }
                if (_scanline == -1 && _cycle >= 280 && _cycle <= 304) { if (RenderEnabled) TransferAddressY(); }
                if ((_cycle >= 2 && _cycle < 258) || (_cycle >= 321 && _cycle < 338)) { UpdateShifters(); switch ((_cycle - 1) % 8) { case 0: LoadBackgroundShifters(); _bgNextTileId = PpuRead((ushort)(0x2000 | (_vramAddr & 0x0FFF))); break; case 2: _bgNextTileAttrib = PpuRead((ushort)(0x23C0 | (_vramAddr & 0x0C00) | ((_vramAddr >> 4) & 0x38) | ((_vramAddr >> 2) & 0x07))); if ((_vramAddr & 0x0040) != 0) _bgNextTileAttrib >>= 4; if ((_vramAddr & 0x0002) != 0) _bgNextTileAttrib >>= 2; _bgNextTileAttrib &= 0x03; break; case 4: _bgNextTileLsb = PpuRead((ushort)(BgPatternTableAddr + (_bgNextTileId << 4) + ((_vramAddr >> 12) & 0x07))); break; case 6: _bgNextTileMsb = PpuRead((ushort)(BgPatternTableAddr + (_bgNextTileId << 4) + ((_vramAddr >> 12) & 0x07) + 8)); break; case 7: if (RenderEnabled) IncrementScrollX(); break; } }
                if (_cycle == 256 && RenderEnabled) IncrementScrollY();
                if (_cycle == 257) { LoadBackgroundShifters(); if (RenderEnabled) TransferAddressX(); }
                if (_cycle == 257 && _scanline >= 0) { Array.Fill(_secondaryOam, (byte)0xFF); _spriteCount = 0; for (byte i = 0; i < 64 && _spriteCount < 9; i++) { int diff = _scanline - _oam[i * 4]; if (diff >= 0 && diff < (SpriteSize ? 16 : 8)) { if (_spriteCount < 8) { if (i == 0) _spriteZeroHitPossible = true; Buffer.BlockCopy(_oam, i * 4, _secondaryOam, _spriteCount * 4, 4); _spriteCount++; } else { _ppuStatus |= 0x20; break; } } } }
                if (_cycle == 340) { for (int i = 0; i < _spriteCount; i++) { byte tileIndex = _secondaryOam[i * 4 + 1], attrib = _secondaryOam[i * 4 + 2], spriteX = _secondaryOam[i * 4 + 3]; int row = _scanline - _secondaryOam[i * 4 + 0]; ushort addrLo; if ((attrib & 0x80) != 0) row = (SpriteSize ? 15 : 7) - row; ushort patternTable; if (!SpriteSize) { patternTable = SpritePatternTableAddr; addrLo = (ushort)(patternTable + (tileIndex << 4) + row); } else { patternTable = (ushort)((tileIndex & 0x01) << 12); tileIndex &= 0xFE; if (row >= 8) { tileIndex++; row -= 8; } addrLo = (ushort)(patternTable + (tileIndex << 4) + row); } byte pLo = PpuRead(addrLo), pHi = PpuRead((ushort)(addrLo + 8)); if ((attrib & 0x40) != 0) { pLo = ReverseByte(pLo); pHi = ReverseByte(pHi); } _spriteScanline_X[i] = spriteX; _spriteScanline_Attrib[i] = attrib; _spriteScanline_PatternLo[i] = pLo; _spriteScanline_PatternHi[i] = pHi; } }
            }
            if (_scanline == 241 && _cycle == 1) { _ppuStatus |= 0x80; FrameComplete = true; if (NmiEnable) Nmi = true; }
            if (_scanline >= 0 && _scanline < 240 && _cycle >= 1 && _cycle <= 256)
            {
                byte bgPixel = 0, bgPalette = 0; if (ShowBackground) { ushort bitMux = (ushort)(0x8000 >> _fineX); byte p0 = ((_bgShifterPatternLo & bitMux) > 0) ? (byte)1 : (byte)0, p1 = ((_bgShifterPatternHi & bitMux) > 0) ? (byte)1 : (byte)0; bgPixel = (byte)((p1 << 1) | p0); byte pal0 = ((_bgShifterAttribLo & bitMux) > 0) ? (byte)1 : (byte)0, pal1 = ((_bgShifterAttribHi & bitMux) > 0) ? (byte)1 : (byte)0; bgPalette = (byte)((pal1 << 1) | pal0); }
                byte fgPixel = 0, fgPalette = 0; bool fgPriority = false; _spriteZeroBeingRendered = false; if (ShowSprites) { for (int i = 0; i < _spriteCount; i++) { if (_spriteScanline_X[i] == 0) { byte pLo = (_spriteScanline_PatternLo[i] & 0x80) > 0 ? (byte)1 : (byte)0, pHi = (_spriteScanline_PatternHi[i] & 0x80) > 0 ? (byte)1 : (byte)0; fgPixel = (byte)((pHi << 1) | pLo); if (fgPixel != 0) { fgPalette = (byte)((_spriteScanline_Attrib[i] & 0x03) + 0x04); fgPriority = (_spriteScanline_Attrib[i] & 0x20) == 0; if (_spriteZeroHitPossible && i == 0) _spriteZeroBeingRendered = true; break; } } } }
                byte finalPixel = 0, finalPalette = 0; if (bgPixel == 0 && fgPixel > 0) { finalPixel = fgPixel; finalPalette = fgPalette; } else if (bgPixel > 0 && fgPixel == 0) { finalPixel = bgPixel; finalPalette = bgPalette; } else if (bgPixel > 0 && fgPixel > 0) { if (fgPriority) { finalPixel = fgPixel; finalPalette = fgPalette; } else { finalPixel = bgPixel; finalPalette = bgPalette; } if (_spriteZeroBeingRendered && ShowBackground && ShowSprites) { if (!(_cycle < 9 && ((_ppuMask & 0x02) == 0 || (_ppuMask & 0x04) == 0))) { if (_cycle != 256) _ppuStatus |= 0x40; } } }
                byte paletteIndex = PpuRead((ushort)(0x3F00 + (finalPalette << 2) + finalPixel));
                Screen[_scanline * 256 + (_cycle - 1)] = _nesPalette[paletteIndex & 0x3F];
            }
            _cycle++; if (_cycle > 340) { _cycle = 0; _scanline++; if (_scanline > 260) _scanline = -1; }
        }

        private void IncrementScrollX() { if ((_vramAddr & 0x001F) == 31) { _vramAddr &= 0xFFE0; _vramAddr ^= 0x0400; } else _vramAddr++; }
        private void IncrementScrollY() { if ((_vramAddr & 0x7000) != 0x7000) _vramAddr += 0x1000; else { _vramAddr &= 0x8FFF; int y = (_vramAddr & 0x03E0) >> 5; if (y == 29) { y = 0; _vramAddr ^= 0x0800; } else if (y == 31) y = 0; else y++; _vramAddr = (ushort)((_vramAddr & ~0x03E0) | (y << 5)); } }
        private void TransferAddressX() { if (RenderEnabled) _vramAddr = (ushort)((_vramAddr & 0x7BE0) | (_tempAddr & 0x041F)); }
        private void TransferAddressY() { if (RenderEnabled) _vramAddr = (ushort)((_vramAddr & 0x041F) | (_tempAddr & 0x7BE0)); }
        private void LoadBackgroundShifters() { _bgShifterPatternLo = (ushort)((_bgShifterPatternLo & 0xFF00) | _bgNextTileLsb); _bgShifterPatternHi = (ushort)((_bgShifterPatternHi & 0xFF00) | _bgNextTileMsb); _bgShifterAttribLo = (ushort)((_bgShifterAttribLo & 0xFF00) | ((_bgNextTileAttrib & 0b01) != 0 ? 0xFF : 0x00)); _bgShifterAttribHi = (ushort)((_bgShifterAttribHi & 0xFF00) | ((_bgNextTileAttrib & 0b10) != 0 ? 0xFF : 0x00)); }
        private void UpdateShifters() { if (ShowBackground) { _bgShifterPatternLo <<= 1; _bgShifterPatternHi <<= 1; _bgShifterAttribLo <<= 1; _bgShifterAttribHi <<= 1; } if (ShowSprites && _cycle >= 1 && _cycle <= 256) { for (int i = 0; i < _spriteCount; i++) { if (_spriteScanline_X[i] > 0) _spriteScanline_X[i]--; else { _spriteScanline_PatternLo[i] <<= 1; _spriteScanline_PatternHi[i] <<= 1; } } } }
        private byte ReverseByte(byte b) { b = (byte)((b & 0xF0) >> 4 | (b & 0x0F) << 4); b = (byte)((b & 0xCC) >> 2 | (b & 0x33) << 2); b = (byte)((b & 0xAA) >> 1 | (b & 0x55) << 1); return b; }
    }
}