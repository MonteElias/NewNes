
using System;
using System.Diagnostics;

namespace NewNes.Emulator
{
    public class Cpu
    {
        private readonly Bus _bus;

        private readonly Action[] _opcodeTable;
        private byte _currentOpcode = 0x00;

        public ushort PC { get; set; } // Program Counter
        public byte SP { get; set; }  // Stack Pointer
        public byte A { get; set; }   // Accumulator
        public byte X { get; set; }   // Index Register X
        public byte Y { get; set; }   // Index Register Y
        public byte Status { get; set; } // Processor Status (P)

        // Banderas (flags) del registro de estado
        private const byte C_FLAG = 1 << 0; // Carry
        private const byte Z_FLAG = 1 << 1; // Zero
        private const byte I_FLAG = 1 << 2; // Interrupt Disable
        private const byte D_FLAG = 1 << 3; // Decimal Mode (no usado en la NES)
        private const byte B_FLAG = 1 << 4; // Break Command
        private const byte U_FLAG = 1 << 5; // Unused (siempre es 1)
        private const byte V_FLAG = 1 << 6; // Overflow
        private const byte N_FLAG = 1 << 7; // Negative

        private int _cycles = 0;
        private bool _pageCrossed = false;
        public int Cycles => _cycles;

        public Cpu(Bus bus)
        {
            _bus = bus;
            // Inicializar la tabla de opcodes en el constructor
            _opcodeTable = new Action[256];
            InitializeOpcodeTable();
        }

        private void InitializeOpcodeTable()
        {
            for (int i = 0; i < 256; i++)
            {
                _opcodeTable[i] = () => { PC--; };
            }

            // --- LEGAL OPCODES ('_cycles') ---
            _opcodeTable[0xA9] = () => { LDA(Immediate()); _cycles = 2; };
            _opcodeTable[0xA5] = () => { LDA(ZeroPage()); _cycles = 3; };
            _opcodeTable[0xB5] = () => { LDA(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0xAD] = () => { LDA(Absolute()); _cycles = 4; };
            _opcodeTable[0xBD] = () => { LDA(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xB9] = () => { LDA(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xA1] = () => { LDA(IndirectX()); _cycles = 6; };
            _opcodeTable[0xB1] = () => { LDA(IndirectY(true)); _cycles = 5 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xA2] = () => { LDX(Immediate()); _cycles = 2; };
            _opcodeTable[0xA6] = () => { LDX(ZeroPage()); _cycles = 3; };
            _opcodeTable[0xB6] = () => { LDX(ZeroPageY()); _cycles = 4; };
            _opcodeTable[0xAE] = () => { LDX(Absolute()); _cycles = 4; };
            _opcodeTable[0xBE] = () => { LDX(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xA0] = () => { LDY(Immediate()); _cycles = 2; };
            _opcodeTable[0xA4] = () => { LDY(ZeroPage()); _cycles = 3; };
            _opcodeTable[0xB4] = () => { LDY(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0xAC] = () => { LDY(Absolute()); _cycles = 4; };
            _opcodeTable[0xBC] = () => { LDY(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x85] = () => { STA(ZeroPageAddr()); _cycles = 3; };
            _opcodeTable[0x95] = () => { STA(ZeroPageXAddr()); _cycles = 4; };
            _opcodeTable[0x8D] = () => { STA(AbsoluteAddr()); _cycles = 4; };
            _opcodeTable[0x9D] = () => { STA(AbsoluteXAddr(false)); _cycles = 5; };
            _opcodeTable[0x99] = () => { STA(AbsoluteYAddr(false)); _cycles = 5; };
            _opcodeTable[0x81] = () => { STA(IndirectXAddr()); _cycles = 6; };
            _opcodeTable[0x91] = () => { STA(IndirectYAddr(false)); _cycles = 6; };
            _opcodeTable[0x86] = () => { STX(ZeroPageAddr()); _cycles = 3; };
            _opcodeTable[0x96] = () => { STX(ZeroPageYAddr()); _cycles = 4; };
            _opcodeTable[0x8E] = () => { STX(AbsoluteAddr()); _cycles = 4; };
            _opcodeTable[0x84] = () => { STY(ZeroPageAddr()); _cycles = 3; };
            _opcodeTable[0x94] = () => { STY(ZeroPageXAddr()); _cycles = 4; };
            _opcodeTable[0x8C] = () => { STY(AbsoluteAddr()); _cycles = 4; };
            _opcodeTable[0xAA] = () => { TAX(); _cycles = 2; };
            _opcodeTable[0xA8] = () => { TAY(); _cycles = 2; };
            _opcodeTable[0xBA] = () => { TSX(); _cycles = 2; };
            _opcodeTable[0x8A] = () => { TXA(); _cycles = 2; };
            _opcodeTable[0x9A] = () => { TXS(); _cycles = 2; };
            _opcodeTable[0x98] = () => { TYA(); _cycles = 2; };
            _opcodeTable[0x48] = () => { PHA(); _cycles = 3; };
            _opcodeTable[0x08] = () => { PHP(); _cycles = 3; };
            _opcodeTable[0x68] = () => { PLA(); _cycles = 4; };
            _opcodeTable[0x28] = () => { PLP(); _cycles = 4; };
            _opcodeTable[0x4C] = () => { JMP(AbsoluteAddr()); _cycles = 3; };
            _opcodeTable[0x6C] = () => { JMP(IndirectAddr()); _cycles = 5; };
            _opcodeTable[0x20] = () => { JSR(AbsoluteAddr()); _cycles = 6; };
            _opcodeTable[0x60] = () => { RTS(); _cycles = 6; };
            _opcodeTable[0x40] = () => { RTI(); _cycles = 6; };
            _opcodeTable[0x90] = () => { BCC(); _cycles = 2; };
            _opcodeTable[0xB0] = () => { BCS(); _cycles = 2; };
            _opcodeTable[0xF0] = () => { BEQ(); _cycles = 2; };
            _opcodeTable[0xD0] = () => { BNE(); _cycles = 2; };
            _opcodeTable[0x30] = () => { BMI(); _cycles = 2; };
            _opcodeTable[0x10] = () => { BPL(); _cycles = 2; };
            _opcodeTable[0x50] = () => { BVC(); _cycles = 2; };
            _opcodeTable[0x70] = () => { BVS(); _cycles = 2; };
            _opcodeTable[0x18] = () => { CLC(); _cycles = 2; };
            _opcodeTable[0xD8] = () => { CLD(); _cycles = 2; };
            _opcodeTable[0x58] = () => { CLI(); _cycles = 2; };
            _opcodeTable[0xB8] = () => { CLV(); _cycles = 2; };
            _opcodeTable[0x38] = () => { SEC(); _cycles = 2; };
            _opcodeTable[0xF8] = () => { SED(); _cycles = 2; };
            _opcodeTable[0x78] = () => { SEI(); _cycles = 2; };
            _opcodeTable[0x69] = () => { ADC(Immediate()); _cycles = 2; };
            _opcodeTable[0x65] = () => { ADC(ZeroPage()); _cycles = 3; };
            _opcodeTable[0x75] = () => { ADC(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0x6D] = () => { ADC(Absolute()); _cycles = 4; };
            _opcodeTable[0x7D] = () => { ADC(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x79] = () => { ADC(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x61] = () => { ADC(IndirectX()); _cycles = 6; };
            _opcodeTable[0x71] = () => { ADC(IndirectY(true)); _cycles = 5 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xEB] = () => { SBC(Immediate()); _cycles = 2; };
            _opcodeTable[0xE9] = () => { SBC(Immediate()); _cycles = 2; };
            _opcodeTable[0xE5] = () => { SBC(ZeroPage()); _cycles = 3; };
            _opcodeTable[0xF5] = () => { SBC(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0xED] = () => { SBC(Absolute()); _cycles = 4; };
            _opcodeTable[0xFD] = () => { SBC(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xF9] = () => { SBC(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xE1] = () => { SBC(IndirectX()); _cycles = 6; };
            _opcodeTable[0xF1] = () => { SBC(IndirectY(true)); _cycles = 5 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xC9] = () => { CMP(Immediate()); _cycles = 2; };
            _opcodeTable[0xC5] = () => { CMP(ZeroPage()); _cycles = 3; };
            _opcodeTable[0xD5] = () => { CMP(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0xCD] = () => { CMP(Absolute()); _cycles = 4; };
            _opcodeTable[0xDD] = () => { CMP(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xD9] = () => { CMP(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xC1] = () => { CMP(IndirectX()); _cycles = 6; };
            _opcodeTable[0xD1] = () => { CMP(IndirectY(true)); _cycles = 5 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xE0] = () => { CPX(Immediate()); _cycles = 2; };
            _opcodeTable[0xE4] = () => { CPX(ZeroPage()); _cycles = 3; };
            _opcodeTable[0xEC] = () => { CPX(Absolute()); _cycles = 4; };
            _opcodeTable[0xC0] = () => { CPY(Immediate()); _cycles = 2; };
            _opcodeTable[0xC4] = () => { CPY(ZeroPage()); _cycles = 3; };
            _opcodeTable[0xCC] = () => { CPY(Absolute()); _cycles = 4; };
            _opcodeTable[0xE6] = () => { INC(ZeroPageAddr()); _cycles = 5; };
            _opcodeTable[0xF6] = () => { INC(ZeroPageXAddr()); _cycles = 6; };
            _opcodeTable[0xEE] = () => { INC(AbsoluteAddr()); _cycles = 6; };
            _opcodeTable[0xFE] = () => { INC(AbsoluteXAddr(false)); _cycles = 7; };
            _opcodeTable[0xE8] = () => { INX(); _cycles = 2; };
            _opcodeTable[0xC8] = () => { INY(); _cycles = 2; };
            _opcodeTable[0xC6] = () => { DEC(ZeroPageAddr()); _cycles = 5; };
            _opcodeTable[0xD6] = () => { DEC(ZeroPageXAddr()); _cycles = 6; };
            _opcodeTable[0xCE] = () => { DEC(AbsoluteAddr()); _cycles = 6; };
            _opcodeTable[0xDE] = () => { DEC(AbsoluteXAddr(false)); _cycles = 7; };
            _opcodeTable[0xCA] = () => { DEX(); _cycles = 2; };
            _opcodeTable[0x88] = () => { DEY(); _cycles = 2; };
            _opcodeTable[0x0A] = () => { ASL_A(); _cycles = 2; };
            _opcodeTable[0x06] = () => { ASL(ZeroPageAddr()); _cycles = 5; };
            _opcodeTable[0x16] = () => { ASL(ZeroPageXAddr()); _cycles = 6; };
            _opcodeTable[0x0E] = () => { ASL(AbsoluteAddr()); _cycles = 6; };
            _opcodeTable[0x1E] = () => { ASL(AbsoluteXAddr(false)); _cycles = 7; };
            _opcodeTable[0x4A] = () => { LSR_A(); _cycles = 2; };
            _opcodeTable[0x46] = () => { LSR(ZeroPageAddr()); _cycles = 5; };
            _opcodeTable[0x56] = () => { LSR(ZeroPageXAddr()); _cycles = 6; };
            _opcodeTable[0x4E] = () => { LSR(AbsoluteAddr()); _cycles = 6; };
            _opcodeTable[0x5E] = () => { LSR(AbsoluteXAddr(false)); _cycles = 7; };
            _opcodeTable[0x2A] = () => { ROL_A(); _cycles = 2; };
            _opcodeTable[0x26] = () => { ROL(ZeroPageAddr()); _cycles = 5; };
            _opcodeTable[0x36] = () => { ROL(ZeroPageXAddr()); _cycles = 6; };
            _opcodeTable[0x2E] = () => { ROL(AbsoluteAddr()); _cycles = 6; };
            _opcodeTable[0x3E] = () => { ROL(AbsoluteXAddr(false)); _cycles = 7; };
            _opcodeTable[0x6A] = () => { ROR_A(); _cycles = 2; };
            _opcodeTable[0x66] = () => { ROR(ZeroPageAddr()); _cycles = 5; };
            _opcodeTable[0x76] = () => { ROR(ZeroPageXAddr()); _cycles = 6; };
            _opcodeTable[0x6E] = () => { ROR(AbsoluteAddr()); _cycles = 6; };
            _opcodeTable[0x7E] = () => { ROR(AbsoluteXAddr(false)); _cycles = 7; };
            _opcodeTable[0x29] = () => { AND(Immediate()); _cycles = 2; };
            _opcodeTable[0x25] = () => { AND(ZeroPage()); _cycles = 3; };
            _opcodeTable[0x35] = () => { AND(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0x2D] = () => { AND(Absolute()); _cycles = 4; };
            _opcodeTable[0x3D] = () => { AND(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x39] = () => { AND(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x21] = () => { AND(IndirectX()); _cycles = 6; };
            _opcodeTable[0x31] = () => { AND(IndirectY(true)); _cycles = 5 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x49] = () => { EOR(Immediate()); _cycles = 2; };
            _opcodeTable[0x45] = () => { EOR(ZeroPage()); _cycles = 3; };
            _opcodeTable[0x55] = () => { EOR(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0x4D] = () => { EOR(Absolute()); _cycles = 4; };
            _opcodeTable[0x5D] = () => { EOR(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x59] = () => { EOR(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x41] = () => { EOR(IndirectX()); _cycles = 6; };
            _opcodeTable[0x51] = () => { EOR(IndirectY(true)); _cycles = 5 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x09] = () => { ORA(Immediate()); _cycles = 2; };
            _opcodeTable[0x05] = () => { ORA(ZeroPage()); _cycles = 3; };
            _opcodeTable[0x15] = () => { ORA(ZeroPageX()); _cycles = 4; };
            _opcodeTable[0x0D] = () => { ORA(Absolute()); _cycles = 4; };
            _opcodeTable[0x1D] = () => { ORA(AbsoluteX(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x19] = () => { ORA(AbsoluteY(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x01] = () => { ORA(IndirectX()); _cycles = 6; };
            _opcodeTable[0x11] = () => { ORA(IndirectY(true)); _cycles = 5 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x24] = () => { BIT(ZeroPage()); _cycles = 3; };
            _opcodeTable[0x2C] = () => { BIT(Absolute()); _cycles = 4; };
            _opcodeTable[0x00] = () => { BRK(); _cycles = 7; };
            _opcodeTable[0xEA] = () => { _cycles = 2; };

            // --- ILLEGAL / UNDOCUMENTED (implementados) ---

            // KIL/JAM/HLT family (ya cubiertos por el default)
            _opcodeTable[0x12] = _opcodeTable[0x22] = _opcodeTable[0x32] = _opcodeTable[0x42] =
            _opcodeTable[0x52] = _opcodeTable[0x62] = _opcodeTable[0x72] = _opcodeTable[0x92] =
            _opcodeTable[0xB2] = _opcodeTable[0xD2] = _opcodeTable[0xF2] = () => { PC--; };

            // NOP family
            _opcodeTable[0x04] = _opcodeTable[0x44] = _opcodeTable[0x64] = () => { var _ = _bus.Read(ZeroPageAddr()); _cycles = 3; };
            _opcodeTable[0x0C] = () => { var _ = _bus.Read(AbsoluteAddr()); _cycles = 4; };
            _opcodeTable[0x1C] = _opcodeTable[0x3C] = _opcodeTable[0x5C] = _opcodeTable[0x7C] = _opcodeTable[0xDC] = _opcodeTable[0xFC] = () => { var _ = _bus.Read(AbsoluteXAddr(true)); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0x14] = _opcodeTable[0x34] = _opcodeTable[0x54] = _opcodeTable[0x74] = _opcodeTable[0xD4] = _opcodeTable[0xF4] = () => { var _ = _bus.Read(ZeroPageXAddr()); _cycles = 4; };
            _opcodeTable[0x1A] = _opcodeTable[0x3A] = _opcodeTable[0x5A] = _opcodeTable[0x7A] = _opcodeTable[0xDA] = _opcodeTable[0xFA] = () => { _cycles = 2; };
            _opcodeTable[0x80] = _opcodeTable[0x82] = _opcodeTable[0x89] = _opcodeTable[0xC2] = _opcodeTable[0xE2] = () => { Immediate(); _cycles = 2; };
            _opcodeTable[0x0B] = _opcodeTable[0x2B] = () => { ANC_Immediate(); _cycles = 2; };
            _opcodeTable[0x4B] = () => { ALR_Immediate(); _cycles = 2; };
            _opcodeTable[0x8B] = () => { XAA_Immediate(); _cycles = 2; };
            _opcodeTable[0xAB] = () => { LXA_Immediate(); _cycles = 2; };
            _opcodeTable[0xCB] = () => { SBX_Immediate(); _cycles = 2; };
            _opcodeTable[0x93] = () => { SHA_IndirectY(); _cycles = 6; };
            _opcodeTable[0x9B] = () => { SHS_AbsoluteY(); _cycles = 5; };
            _opcodeTable[0x9C] = () => { SHY_AbsoluteX(); _cycles = 5; };
            _opcodeTable[0x9E] = () => { SHX_AbsoluteY(); _cycles = 5; };
            _opcodeTable[0x9F] = () => { SHA_AbsoluteY(); _cycles = 5; };
            _opcodeTable[0x6B] = () => { ARR_Immediate(); _cycles = 2; };

            // LAX
            _opcodeTable[0xA7] = () => { LAX_ZeroPage(); _cycles = 3; };
            _opcodeTable[0xB7] = () => { LAX_ZeroPageY(); _cycles = 4; };
            _opcodeTable[0xAF] = () => { LAX_Absolute(); _cycles = 4; };
            _opcodeTable[0xBB] = () => { LAS_AbsoluteY(); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xBF] = () => { LAX_AbsoluteY(true); _cycles = 4 + (_pageCrossed ? 1 : 0); };
            _opcodeTable[0xA3] = () => { LAX_IndirectX(); _cycles = 6; };
            _opcodeTable[0xB3] = () => { LAX_IndirectY(true); _cycles = 5 + (_pageCrossed ? 1 : 0); };

            // SAX
            _opcodeTable[0x87] = () => { SAX_ZeroPage(); _cycles = 3; };
            _opcodeTable[0x97] = () => { SAX_ZeroPageY(); _cycles = 4; };
            _opcodeTable[0x8F] = () => { SAX_Absolute(); _cycles = 4; };
            _opcodeTable[0x83] = () => { SAX_IndirectX(); _cycles = 6; };

            // RMW illegal families
            _opcodeTable[0x07] = () => { SLO_ZeroPage(); _cycles = 5; };
            _opcodeTable[0x17] = () => { SLO_ZeroPageX(); _cycles = 6; };
            _opcodeTable[0x0F] = () => { SLO_Absolute(); _cycles = 6; };
            _opcodeTable[0x1F] = () => { SLO_AbsoluteX(false); _cycles = 7; };
            _opcodeTable[0x1B] = () => { SLO_AbsoluteY(false); _cycles = 7; };
            _opcodeTable[0x03] = () => { SLO_IndirectX(); _cycles = 8; };
            _opcodeTable[0x13] = () => { SLO_IndirectY(false); _cycles = 8; };

            _opcodeTable[0x27] = () => { RLA_ZeroPage(); _cycles = 5; };
            _opcodeTable[0x37] = () => { RLA_ZeroPageX(); _cycles = 6; };
            _opcodeTable[0x2F] = () => { RLA_Absolute(); _cycles = 6; };
            _opcodeTable[0x3F] = () => { RLA_AbsoluteX(false); _cycles = 7; };
            _opcodeTable[0x3B] = () => { RLA_AbsoluteY(false); _cycles = 7; };
            _opcodeTable[0x23] = () => { RLA_IndirectX(); _cycles = 8; };
            _opcodeTable[0x33] = () => { RLA_IndirectY(false); _cycles = 8; };

            _opcodeTable[0x47] = () => { SRE_ZeroPage(); _cycles = 5; };
            _opcodeTable[0x57] = () => { SRE_ZeroPageX(); _cycles = 6; };
            _opcodeTable[0x4F] = () => { SRE_Absolute(); _cycles = 6; };
            _opcodeTable[0x5F] = () => { SRE_AbsoluteX(false); _cycles = 7; };
            _opcodeTable[0x5B] = () => { SRE_AbsoluteY(false); _cycles = 7; };
            _opcodeTable[0x43] = () => { SRE_IndirectX(); _cycles = 8; };
            _opcodeTable[0x53] = () => { SRE_IndirectY(false); _cycles = 8; };

            _opcodeTable[0x67] = () => { RRA_ZeroPage(); _cycles = 5; };
            _opcodeTable[0x77] = () => { RRA_ZeroPageX(); _cycles = 6; };
            _opcodeTable[0x6F] = () => { RRA_Absolute(); _cycles = 6; };
            _opcodeTable[0x7F] = () => { RRA_AbsoluteX(false); _cycles = 7; };
            _opcodeTable[0x7B] = () => { RRA_AbsoluteY(false); _cycles = 7; };
            _opcodeTable[0x63] = () => { RRA_IndirectX(); _cycles = 8; };
            _opcodeTable[0x73] = () => { RRA_IndirectY(false); _cycles = 8; };

            _opcodeTable[0xC7] = () => { DCP_ZeroPage(); _cycles = 5; };
            _opcodeTable[0xD7] = () => { DCP_ZeroPageX(); _cycles = 6; };
            _opcodeTable[0xCF] = () => { DCP_Absolute(); _cycles = 6; };
            _opcodeTable[0xDF] = () => { DCP_AbsoluteX(false); _cycles = 7; };
            _opcodeTable[0xDB] = () => { DCP_AbsoluteY(false); _cycles = 7; };
            _opcodeTable[0xC3] = () => { DCP_IndirectX(); _cycles = 8; };
            _opcodeTable[0xD3] = () => { DCP_IndirectY(false); _cycles = 8; };

            _opcodeTable[0xE7] = () => { ISB_ZeroPage(); _cycles = 5; };
            _opcodeTable[0xF7] = () => { ISB_ZeroPageX(); _cycles = 6; };
            _opcodeTable[0xEF] = () => { ISB_Absolute(); _cycles = 6; };
            _opcodeTable[0xFF] = () => { ISB_AbsoluteX(false); _cycles = 7; };
            _opcodeTable[0xFB] = () => { ISB_AbsoluteY(false); _cycles = 7; };
            _opcodeTable[0xE3] = () => { ISB_IndirectX(); _cycles = 8; };
            _opcodeTable[0xF3] = () => { ISB_IndirectY(false); _cycles = 8; };
        }

        public byte Read(ushort addr)
        {
            return _bus.Read(addr);
        }

        public void Reset()
        {
            Debug.WriteLine("--- CPU Reset Sequence Initiated ---");
            byte lo = _bus.Read(0xFFFC);
            byte hi = _bus.Read(0xFFFD);
            Debug.WriteLine($"Read Reset Vector: lo=${lo:X2}, hi=${hi:X2}");

            PC = (ushort)((hi << 8) | lo);

            Debug.WriteLine($"PC set to: ${PC:X4}");

            A = 0;
            X = 0;
            Y = 0;
            SP = 0xFD;
            Status = (byte)(0 | U_FLAG | I_FLAG);
            _cycles = 8;
        }

        public void Irq()
        {
            if (GetFlag(I_FLAG)) return;
            Push((ushort)PC);
            Push((byte)((Status & ~B_FLAG) | U_FLAG));
            SetFlag(I_FLAG, true);
            byte lo = _bus.Read(0xFFFE);
            byte hi = _bus.Read(0xFFFF);
            PC = (ushort)((hi << 8) | lo);
            _cycles += 7;
        }

        public void Nmi()
        {
            Push((ushort)PC);
            Push((byte)((Status & ~B_FLAG) | U_FLAG));
            SetFlag(I_FLAG, true);
            byte lo = _bus.Read(0xFFFA);
            byte hi = _bus.Read(0xFFFB);
            PC = (ushort)((hi << 8) | lo);
            _cycles += 7;
        }

        public void Step()
        {
            if (_cycles > 0)
            {
                _cycles--;
                return;
            }
            _pageCrossed = false;
            _currentOpcode = _bus.Read(PC++);
            _opcodeTable[_currentOpcode]();
            if (_cycles > 0)
            {
                _cycles--;
            }
        }

        #region Helper Functions
        private void SetFlag(byte flag, bool value)
        {
            if (value) Status |= flag;
            else Status &= (byte)~flag;
        }
        private bool GetFlag(byte flag) => (Status & flag) != 0;
        private void SetZeroNegative(byte value)
        {
            SetFlag(Z_FLAG, value == 0);
            SetFlag(N_FLAG, (value & 0x80) != 0);
        }
        private void Push(byte data) => _bus.Write((ushort)(0x100 + SP--), data);
        private void Push(ushort data)
        {
            Push((byte)(data >> 8));
            Push((byte)(data & 0xFF));
        }
        private byte Pop() => _bus.Read((ushort)(0x100 + ++SP));
        private ushort PopUShort()
        {
            byte lo = Pop();
            byte hi = Pop();
            return (ushort)((hi << 8) | lo);
        }
        #endregion

        #region Addressing Modes
        private byte Immediate() => _bus.Read(PC++);
        private ushort AbsoluteAddr()
        {
            byte lo = _bus.Read(PC++);
            byte hi = _bus.Read(PC++);
            return (ushort)((hi << 8) | lo);
        }
        private ushort ZeroPageAddr() => _bus.Read(PC++);
        private ushort ZeroPageXAddr() => (ushort)((_bus.Read(PC++) + X) & 0xFF);
        private ushort ZeroPageYAddr() => (ushort)((_bus.Read(PC++) + Y) & 0xFF);
        private ushort AbsoluteXAddr(bool checkPageCross)
        {
            ushort baseAddr = AbsoluteAddr();
            ushort finalAddr = (ushort)(baseAddr + X);
            if (checkPageCross && (baseAddr & 0xFF00) != (finalAddr & 0xFF00)) _pageCrossed = true;
            return finalAddr;
        }
        private ushort AbsoluteYAddr(bool checkPageCross)
        {
            ushort baseAddr = AbsoluteAddr();
            ushort finalAddr = (ushort)(baseAddr + Y);
            if (checkPageCross && (baseAddr & 0xFF00) != (finalAddr & 0xFF00)) _pageCrossed = true;
            return finalAddr;
        }
        private ushort IndirectAddr()
        {
            ushort ptrAddr = AbsoluteAddr();
            byte lo = _bus.Read(ptrAddr);
            ushort hiAddr = (ushort)((ptrAddr & 0xFF00) | ((ptrAddr + 1) & 0x00FF)); // page-boundary wrap
            byte hi = _bus.Read(hiAddr);
            return (ushort)((hi << 8) | lo);
        }
        private ushort IndirectXAddr()
        {
            byte ptr = (byte)(_bus.Read(PC++) + X);
            byte lo = _bus.Read(ptr);
            byte hi = _bus.Read((byte)(ptr + 1));
            return (ushort)((hi << 8) | lo);
        }
        private ushort IndirectYAddr(bool checkPageCross)
        {
            byte ptr = _bus.Read(PC++);
            byte lo = _bus.Read(ptr);
            byte hi = _bus.Read((byte)(ptr + 1));
            ushort baseAddr = (ushort)((hi << 8) | lo);
            ushort finalAddr = (ushort)(baseAddr + Y);
            if (checkPageCross && (baseAddr & 0xFF00) != (finalAddr & 0xFF00)) _pageCrossed = true;
            return finalAddr;
        }
        private byte ZeroPage() => _bus.Read(ZeroPageAddr());
        private byte ZeroPageX() => _bus.Read(ZeroPageXAddr());
        private byte ZeroPageY() => _bus.Read(ZeroPageYAddr());
        private byte Absolute() => _bus.Read(AbsoluteAddr());
        private byte AbsoluteX(bool checkPageCross) => _bus.Read(AbsoluteXAddr(checkPageCross));
        private byte AbsoluteY(bool checkPageCross) => _bus.Read(AbsoluteYAddr(checkPageCross));
        private byte IndirectX() => _bus.Read(IndirectXAddr());
        private byte IndirectY(bool checkPageCross) => _bus.Read(IndirectYAddr(checkPageCross));
        #endregion

        #region Instructions (Legal)
        private void LDA(byte value) { A = value; SetZeroNegative(A); }
        private void LDX(byte value) { X = value; SetZeroNegative(X); }
        private void LDY(byte value) { Y = value; SetZeroNegative(Y); }
        private void STA(ushort addr) => _bus.Write(addr, A);
        private void STX(ushort addr) => _bus.Write(addr, X);
        private void STY(ushort addr) => _bus.Write(addr, Y);
        private void TAX() { X = A; SetZeroNegative(X); }
        private void TAY() { Y = A; SetZeroNegative(Y); }
        private void TSX() { X = SP; SetZeroNegative(X); }
        private void TXA()
        {
            A = X;
            SetZeroNegative(A);
        }
        private void TXS() { SP = X; }
        private void TYA() { A = Y; SetZeroNegative(A); }
        private void PHA() => Push(A);
        private void PHP() => Push((byte)(Status | B_FLAG | U_FLAG));
        private void PLA() { A = Pop(); SetZeroNegative(A); }
        private void PLP() { Status = (byte)((Pop() & ~B_FLAG) | U_FLAG); }
        private void JMP(ushort addr) => PC = addr;
        private void JSR(ushort addr) { Push((ushort)(PC - 1)); PC = addr; }
        private void RTS() { PC = (ushort)(PopUShort() + 1); }
        private void RTI()
        {
            Status = (byte)((Pop() & ~B_FLAG) | U_FLAG);
            PC = PopUShort();
        }
        private void Branch(bool condition)
        {
            sbyte offset = (sbyte)_bus.Read(PC++);
            if (condition)
            {
                _cycles++;
                ushort newPC = (ushort)(PC + offset);
                if ((PC & 0xFF00) != (newPC & 0xFF00)) _cycles++;
                PC = newPC;
            }
        }
        private void BCC() => Branch(!GetFlag(C_FLAG));
        private void BCS() => Branch(GetFlag(C_FLAG));
        private void BEQ() => Branch(GetFlag(Z_FLAG));
        private void BNE() => Branch(!GetFlag(Z_FLAG));
        private void BMI() => Branch(GetFlag(N_FLAG));
        private void BPL() => Branch(!GetFlag(N_FLAG));
        private void BVC() => Branch(!GetFlag(V_FLAG));
        private void BVS() => Branch(GetFlag(V_FLAG));
        private void CLC() => SetFlag(C_FLAG, false);
        private void CLD() => SetFlag(D_FLAG, false);
        private void CLI() => SetFlag(I_FLAG, false);
        private void CLV() => SetFlag(V_FLAG, false);
        private void SEC() => SetFlag(C_FLAG, true);
        private void SED() => SetFlag(D_FLAG, true);
        private void SEI() => SetFlag(I_FLAG, true);
        private void ADC(byte value)
        {
            ushort sum = (ushort)(A + value + (GetFlag(C_FLAG) ? 1 : 0));
            SetFlag(C_FLAG, sum > 0xFF);
            SetFlag(V_FLAG, ((A ^ sum) & (value ^ sum) & 0x80) != 0);
            A = (byte)sum;
            SetZeroNegative(A);
        }
        private void SBC(byte value) => ADC((byte)~value);
        private void Compare(byte reg, byte value)
        {
            ushort result = (ushort)(reg - value);
            SetFlag(C_FLAG, reg >= value);
            SetFlag(Z_FLAG, reg == value);
            SetFlag(N_FLAG, (result & 0x80) != 0);
        }
        private void CMP(byte value) => Compare(A, value);
        private void CPX(byte value) => Compare(X, value);
        private void CPY(byte value) => Compare(Y, value);
        private void INC(ushort addr) { byte val = (byte)(_bus.Read(addr) + 1); _bus.Write(addr, val); SetZeroNegative(val); }
        private void INX() { X++; SetZeroNegative(X); }
        private void INY() { Y++; SetZeroNegative(Y); }
        private void DEC(ushort addr) { byte val = (byte)(_bus.Read(addr) - 1); _bus.Write(addr, val); SetZeroNegative(val); }
        private void DEX() { X--; SetZeroNegative(X); }
        private void DEY() { Y--; SetZeroNegative(Y); }
        private void ASL(ushort addr) { byte val = _bus.Read(addr); SetFlag(C_FLAG, (val & 0x80) != 0); val <<= 1; _bus.Write(addr, val); SetZeroNegative(val); }
        private void ASL_A() { SetFlag(C_FLAG, (A & 0x80) != 0); A <<= 1; SetZeroNegative(A); }
        private void LSR(ushort addr) { byte val = _bus.Read(addr); SetFlag(C_FLAG, (val & 0x01) != 0); val >>= 1; _bus.Write(addr, val); SetZeroNegative(val); }
        private void LSR_A() { SetFlag(C_FLAG, (A & 0x01) != 0); A >>= 1; SetZeroNegative(A); }
        private void ROL(ushort addr) { byte val = _bus.Read(addr); bool c = GetFlag(C_FLAG); SetFlag(C_FLAG, (val & 0x80) != 0); val = (byte)((val << 1) | (c ? 1 : 0)); _bus.Write(addr, val); SetZeroNegative(val); }
        private void ROL_A() { bool c = GetFlag(C_FLAG); SetFlag(C_FLAG, (A & 0x80) != 0); A = (byte)((A << 1) | (c ? 1 : 0)); SetZeroNegative(A); }
        private void ROR(ushort addr) { byte val = _bus.Read(addr); bool c = GetFlag(C_FLAG); SetFlag(C_FLAG, (val & 0x01) != 0); val = (byte)((val >> 1) | (c ? 0x80 : 0)); _bus.Write(addr, val); SetZeroNegative(val); }
        private void ROR_A() { bool c = GetFlag(C_FLAG); SetFlag(C_FLAG, (A & 0x01) != 0); A = (byte)((A >> 1) | (c ? 0x80 : 0)); SetZeroNegative(A); }
        private void AND(byte value) { A &= value; SetZeroNegative(A); }
        private void EOR(byte value) { A ^= value; SetZeroNegative(A); }
        private void ORA(byte value) { A |= value; SetZeroNegative(A); }
        private void BIT(byte value)
        {
            SetFlag(Z_FLAG, (A & value) == 0);
            SetFlag(V_FLAG, (value & V_FLAG) != 0);
            SetFlag(N_FLAG, (value & N_FLAG) != 0);
        }
        private void BRK()
        {
            PC++;
            if (GetFlag(I_FLAG)) return;

            Push((ushort)PC);
            Push((byte)(Status | B_FLAG | U_FLAG));
            SetFlag(I_FLAG, true);
            byte lo = _bus.Read(0xFFFE);
            byte hi = _bus.Read(0xFFFF);
            PC = (ushort)((hi << 8) | lo);
        }
        #endregion

        #region Undocumented / Illegal Implementations (helpers)

        private void LAX_Set(byte val)
        {
            A = val;
            X = val;
            SetZeroNegative(A);
        }
        private void SBX_Immediate()
        {
            byte value = Immediate();
            byte temp = (byte)(A & X);
            SetFlag(C_FLAG, temp >= value);
            X = (byte)(temp - value);
            SetZeroNegative(X);
        }
        private void LAX_ZeroPage() { LAX_Set(ZeroPage()); }
        private void LAX_ZeroPageY() { LAX_Set(ZeroPageY()); }
        private void LAX_Absolute() { LAX_Set(Absolute()); }
        private void LAX_AbsoluteY(bool checkPageCross) { LAX_Set(AbsoluteY(checkPageCross)); }
        private void LAX_IndirectX() { LAX_Set(IndirectX()); }
        private void LAX_IndirectY(bool checkPageCross) { LAX_Set(IndirectY(checkPageCross)); }

        private void SAX_ZeroPage() => _bus.Write(ZeroPageAddr(), (byte)(A & X));
        private void SAX_ZeroPageY() => _bus.Write(ZeroPageYAddr(), (byte)(A & X));
        private void SAX_Absolute() => _bus.Write(AbsoluteAddr(), (byte)(A & X));
        private void SAX_IndirectX() => _bus.Write(IndirectXAddr(), (byte)(A & X));
        private void ANC_Immediate()
        {
            byte value = Immediate();
            A &= value;
            SetZeroNegative(A);
            SetFlag(C_FLAG, GetFlag(N_FLAG));
        }
        private void ALR_Immediate()
        {
            byte value = Immediate();
            A &= value;
            SetFlag(C_FLAG, (A & 0x01) != 0);
            A >>= 1;
            SetZeroNegative(A);
        }
        private void XAA_Immediate()
        {
            byte value = Immediate();
            A = (byte)((A & X) & value);
            SetZeroNegative(A);
        }
        private void SHA_AbsoluteY()
        {
            ushort finalAddr = AbsoluteYAddr(false);
            byte valueToWrite = (byte)(A & X & ((finalAddr >> 8) + 1));
            _bus.Write(finalAddr, valueToWrite);
        }
        private void SHA_IndirectY()
        {
            ushort finalAddr = IndirectYAddr(false);
            byte valueToWrite = (byte)(A & X & ((finalAddr >> 8) + 1));
            _bus.Write(finalAddr, valueToWrite);
        }
        private void SHS_AbsoluteY()
        {
            ushort finalAddr = AbsoluteYAddr(false);
            SP = (byte)(A & X);
            byte valueToWrite = (byte)(SP & ((finalAddr >> 8) + 1));
            _bus.Write(finalAddr, valueToWrite);
        }
        private void SHY_AbsoluteX()
        {
            ushort finalAddr = AbsoluteXAddr(false);
            byte valueToWrite = (byte)(Y & ((finalAddr >> 8) + 1));
            _bus.Write(finalAddr, valueToWrite);
        }
        private void SHX_AbsoluteY()
        {
            ushort finalAddr = AbsoluteYAddr(false);
            byte valueToWrite = (byte)(X & ((finalAddr >> 8) + 1));
            _bus.Write(finalAddr, valueToWrite);
        }
        private void LAS_AbsoluteY()
        {
            byte memValue = AbsoluteY(true);
            byte result = (byte)(memValue & SP);
            A = result;
            X = result;
            SP = result;
            SetZeroNegative(A);
        }
        private void LXA_Immediate()
        {
            byte value = Immediate();
            A = (byte)(A & value);
            X = A;
            SetZeroNegative(A);
        }
        private void ARR_Immediate()
        {
            byte value = Immediate();
            A &= value;
            bool oldCarry = GetFlag(C_FLAG);
            A = (byte)((A >> 1) | (oldCarry ? 0x80 : 0));
            SetZeroNegative(A);
            bool bit6 = (A & 0x40) != 0;
            bool bit5 = (A & 0x20) != 0;
            SetFlag(C_FLAG, bit6);
            SetFlag(V_FLAG, bit6 ^ bit5);
        }
        private void SLO_Generic(ushort addr)
        {
            byte val = _bus.Read(addr);
            SetFlag(C_FLAG, (val & 0x80) != 0);
            val = (byte)(val << 1);
            _bus.Write(addr, val);
            A |= val;
            SetZeroNegative((byte)A);
        }
        private void SLO_ZeroPage() => SLO_Generic(ZeroPageAddr());
        private void SLO_ZeroPageX() => SLO_Generic(ZeroPageXAddr());
        private void SLO_Absolute() => SLO_Generic(AbsoluteAddr());
        private void SLO_AbsoluteX(bool checkPageCross) => SLO_Generic(AbsoluteXAddr(checkPageCross));
        private void SLO_AbsoluteY(bool checkPageCross) => SLO_Generic(AbsoluteYAddr(checkPageCross));
        private void SLO_IndirectX() => SLO_Generic(IndirectXAddr());
        private void SLO_IndirectY(bool checkPageCross) => SLO_Generic(IndirectYAddr(checkPageCross));

        private void RLA_Generic(ushort addr)
        {
            byte val = _bus.Read(addr);
            bool c = GetFlag(C_FLAG);
            SetFlag(C_FLAG, (val & 0x80) != 0);
            val = (byte)((val << 1) | (c ? 1 : 0));
            _bus.Write(addr, val);
            A &= val;
            SetZeroNegative((byte)A);
        }
        private void RLA_ZeroPage() => RLA_Generic(ZeroPageAddr());
        private void RLA_ZeroPageX() => RLA_Generic(ZeroPageXAddr());
        private void RLA_Absolute() => RLA_Generic(AbsoluteAddr());
        private void RLA_AbsoluteX(bool checkPageCross) => RLA_Generic(AbsoluteXAddr(checkPageCross));
        private void RLA_AbsoluteY(bool checkPageCross) => RLA_Generic(AbsoluteYAddr(checkPageCross));
        private void RLA_IndirectX() => RLA_Generic(IndirectXAddr());
        private void RLA_IndirectY(bool checkPageCross) => RLA_Generic(IndirectYAddr(checkPageCross));

        private void SRE_Generic(ushort addr)
        {
            byte val = _bus.Read(addr);
            SetFlag(C_FLAG, (val & 0x01) != 0);
            val = (byte)(val >> 1);
            _bus.Write(addr, val);
            A ^= val;
            SetZeroNegative((byte)A);
        }
        private void SRE_ZeroPage() => SRE_Generic(ZeroPageAddr());
        private void SRE_ZeroPageX() => SRE_Generic(ZeroPageXAddr());
        private void SRE_Absolute() => SRE_Generic(AbsoluteAddr());
        private void SRE_AbsoluteX(bool checkPageCross) => SRE_Generic(AbsoluteXAddr(checkPageCross));
        private void SRE_AbsoluteY(bool checkPageCross) => SRE_Generic(AbsoluteYAddr(checkPageCross));
        private void SRE_IndirectX() => SRE_Generic(IndirectXAddr());
        private void SRE_IndirectY(bool checkPageCross) => SRE_Generic(IndirectYAddr(checkPageCross));

        private void RRA_Generic(ushort addr)
        {
            byte val = _bus.Read(addr);
            bool oldC = GetFlag(C_FLAG);
            SetFlag(C_FLAG, (val & 0x01) != 0);
            val = (byte)((val >> 1) | (oldC ? 0x80 : 0));
            _bus.Write(addr, val);
            ADC(val);
        }
        private void RRA_ZeroPage() => RRA_Generic(ZeroPageAddr());
        private void RRA_ZeroPageX() => RRA_Generic(ZeroPageXAddr());
        private void RRA_Absolute() => RRA_Generic(AbsoluteAddr());
        private void RRA_AbsoluteX(bool checkPageCross) => RRA_Generic(AbsoluteXAddr(checkPageCross));
        private void RRA_AbsoluteY(bool checkPageCross) => RRA_Generic(AbsoluteYAddr(checkPageCross));
        private void RRA_IndirectX() => RRA_Generic(IndirectXAddr());
        private void RRA_IndirectY(bool checkPageCross) => RRA_Generic(IndirectYAddr(checkPageCross));

        private void DCP_Generic(ushort addr)
        {
            byte val = (byte)(_bus.Read(addr) - 1);
            _bus.Write(addr, val);
            CMP(val);
        }
        private void DCP_ZeroPage() => DCP_Generic(ZeroPageAddr());
        private void DCP_ZeroPageX() => DCP_Generic(ZeroPageXAddr());
        private void DCP_Absolute() => DCP_Generic(AbsoluteAddr());
        private void DCP_AbsoluteX(bool checkPageCross) => DCP_Generic(AbsoluteXAddr(checkPageCross));
        private void DCP_AbsoluteY(bool checkPageCross) => DCP_Generic(AbsoluteYAddr(checkPageCross));
        private void DCP_IndirectX() => DCP_Generic(IndirectXAddr());
        private void DCP_IndirectY(bool checkPageCross) => DCP_Generic(IndirectYAddr(checkPageCross));

        private void ISB_Generic(ushort addr)
        {
            byte val = (byte)(_bus.Read(addr) + 1);
            _bus.Write(addr, val);
            SBC(val);
        }
        private void ISB_ZeroPage() => ISB_Generic(ZeroPageAddr());
        private void ISB_ZeroPageX() => ISB_Generic(ZeroPageXAddr());
        private void ISB_Absolute() => ISB_Generic(AbsoluteAddr());
        private void ISB_AbsoluteX(bool checkPageCross) => ISB_Generic(AbsoluteXAddr(checkPageCross));
        private void ISB_AbsoluteY(bool checkPageCross) => ISB_Generic(AbsoluteYAddr(checkPageCross));
        private void ISB_IndirectX() => ISB_Generic(IndirectXAddr());
        private void ISB_IndirectY(bool checkPageCross) => ISB_Generic(IndirectYAddr(checkPageCross));

        #endregion
    }
}