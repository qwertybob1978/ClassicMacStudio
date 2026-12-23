namespace ClassicMacIde.Core.Tests.Sound;

/// <summary>
/// A minimal documented-opcode 6502 core used to run the exported SID players deterministically and record every write to
/// $D400-$D7FF with its cycle-free sequence number (the register trace the tests compare with the SID address map).
/// </summary>
public sealed class Mos6502
{
    public readonly byte[] Memory = new byte[65536];
    public readonly List<(int Address, byte Value)> SidWrites = [];
    public int A, X, Y, Sp = 0xFD, Pc;
    private bool _c, _z, _i, _d, _v, _n;
    public long Steps;

    public void Load(byte[] data, int address) => Array.Copy(data, 0, Memory, address, data.Length);

    private int Rd(int a) => Memory[a & 0xFFFF];

    private void Wr(int a, int v)
    {
        a &= 0xFFFF;
        Memory[a] = (byte)v;
        if (a is >= 0xD400 and < 0xD800) { SidWrites.Add((a, (byte)v)); }
    }

    private int Fetch() => Rd(Pc++);
    private int Fetch16() { var lo = Fetch(); return lo | Fetch() << 8; }
    private void Push(int v) { Memory[0x100 + Sp] = (byte)v; Sp = (Sp - 1) & 0xFF; }
    private int Pull() { Sp = (Sp + 1) & 0xFF; return Memory[0x100 + Sp]; }
    private int Nz(int v) { v &= 0xFF; _z = v == 0; _n = (v & 0x80) != 0; return v; }
    private int Status(bool b) => (_c ? 1 : 0) | (_z ? 2 : 0) | (_i ? 4 : 0) | (_d ? 8 : 0) | (b ? 0x10 : 0) | 0x20 | (_v ? 0x40 : 0) | (_n ? 0x80 : 0);
    private void SetStatus(int p) { _c = (p & 1) != 0; _z = (p & 2) != 0; _i = (p & 4) != 0; _d = (p & 8) != 0; _v = (p & 0x40) != 0; _n = (p & 0x80) != 0; }

    /// <summary>Calls the subroutine at <paramref name="address"/> and runs until it returns.</summary>
    public void Call(int address, int a = 0, int maxSteps = 5_000_000)
    {
        A = a;
        Push(0xFF); Push(0xFE); // return address $FFFF
        Pc = address;
        var start = Steps;
        while (Pc != 0xFFFF)
        {
            Step();
            if (Steps - start > maxSteps) { throw new InvalidOperationException("6502 did not return from $" + address.ToString("X4")); }
        }
    }

    private int Zp(int off) => (Fetch() + off) & 0xFF;
    private int ZpIndX() { var z = (Fetch() + X) & 0xFF; return Rd(z) | Rd((z + 1) & 0xFF) << 8; }
    private int ZpIndY() { var z = Fetch(); return ((Rd(z) | Rd((z + 1) & 0xFF) << 8) + Y) & 0xFFFF; }

    private void Adc(int m)
    {
        if (_d) { throw new NotSupportedException("decimal mode"); }
        var sum = A + m + (_c ? 1 : 0);
        _v = ((A ^ sum) & (m ^ sum) & 0x80) != 0;
        _c = sum > 0xFF;
        A = Nz(sum);
    }

    private void Cmp(int r, int m) { _c = r >= m; Nz(r - m); }

    private void Branch(bool cond) { var off = (sbyte)Fetch(); if (cond) { Pc += off; } }

    public void Step()
    {
        Steps++;
        var op = Fetch();
        int addr;
        switch (op)
        {
            case 0xA9: A = Nz(Fetch()); break;
            case 0xA5: A = Nz(Rd(Zp(0))); break;
            case 0xB5: A = Nz(Rd(Zp(X))); break;
            case 0xAD: A = Nz(Rd(Fetch16())); break;
            case 0xBD: A = Nz(Rd(Fetch16() + X)); break;
            case 0xB9: A = Nz(Rd(Fetch16() + Y)); break;
            case 0xA1: A = Nz(Rd(ZpIndX())); break;
            case 0xB1: A = Nz(Rd(ZpIndY())); break;
            case 0xA2: X = Nz(Fetch()); break;
            case 0xA6: X = Nz(Rd(Zp(0))); break;
            case 0xB6: X = Nz(Rd(Zp(Y))); break;
            case 0xAE: X = Nz(Rd(Fetch16())); break;
            case 0xBE: X = Nz(Rd(Fetch16() + Y)); break;
            case 0xA0: Y = Nz(Fetch()); break;
            case 0xA4: Y = Nz(Rd(Zp(0))); break;
            case 0xB4: Y = Nz(Rd(Zp(X))); break;
            case 0xAC: Y = Nz(Rd(Fetch16())); break;
            case 0xBC: Y = Nz(Rd(Fetch16() + X)); break;
            case 0x85: Wr(Zp(0), A); break;
            case 0x95: Wr(Zp(X), A); break;
            case 0x8D: Wr(Fetch16(), A); break;
            case 0x9D: Wr(Fetch16() + X, A); break;
            case 0x99: Wr(Fetch16() + Y, A); break;
            case 0x81: Wr(ZpIndX(), A); break;
            case 0x91: Wr(ZpIndY(), A); break;
            case 0x86: Wr(Zp(0), X); break;
            case 0x96: Wr(Zp(Y), X); break;
            case 0x8E: Wr(Fetch16(), X); break;
            case 0x84: Wr(Zp(0), Y); break;
            case 0x94: Wr(Zp(X), Y); break;
            case 0x8C: Wr(Fetch16(), Y); break;
            case 0xAA: X = Nz(A); break;
            case 0xA8: Y = Nz(A); break;
            case 0x8A: A = Nz(X); break;
            case 0x98: A = Nz(Y); break;
            case 0xBA: X = Nz(Sp); break;
            case 0x9A: Sp = X; break;
            case 0x48: Push(A); break;
            case 0x68: A = Nz(Pull()); break;
            case 0x08: Push(Status(true)); break;
            case 0x28: SetStatus(Pull()); break;
            case 0x18: _c = false; break;
            case 0x38: _c = true; break;
            case 0x58: _i = false; break;
            case 0x78: _i = true; break;
            case 0xB8: _v = false; break;
            case 0xD8: _d = false; break;
            case 0xF8: _d = true; break;
            case 0xEA: break;
            case 0xE8: X = Nz(X + 1); break;
            case 0xCA: X = Nz(X - 1); break;
            case 0xC8: Y = Nz(Y + 1); break;
            case 0x88: Y = Nz(Y - 1); break;
            case 0xE6: addr = Zp(0); Wr(addr, Nz(Rd(addr) + 1)); break;
            case 0xF6: addr = Zp(X); Wr(addr, Nz(Rd(addr) + 1)); break;
            case 0xEE: addr = Fetch16(); Wr(addr, Nz(Rd(addr) + 1)); break;
            case 0xFE: addr = Fetch16() + X; Wr(addr, Nz(Rd(addr) + 1)); break;
            case 0xC6: addr = Zp(0); Wr(addr, Nz(Rd(addr) - 1)); break;
            case 0xD6: addr = Zp(X); Wr(addr, Nz(Rd(addr) - 1)); break;
            case 0xCE: addr = Fetch16(); Wr(addr, Nz(Rd(addr) - 1)); break;
            case 0xDE: addr = Fetch16() + X; Wr(addr, Nz(Rd(addr) - 1)); break;
            case 0x29: A = Nz(A & Fetch()); break;
            case 0x25: A = Nz(A & Rd(Zp(0))); break;
            case 0x35: A = Nz(A & Rd(Zp(X))); break;
            case 0x2D: A = Nz(A & Rd(Fetch16())); break;
            case 0x3D: A = Nz(A & Rd(Fetch16() + X)); break;
            case 0x39: A = Nz(A & Rd(Fetch16() + Y)); break;
            case 0x09: A = Nz(A | Fetch()); break;
            case 0x05: A = Nz(A | Rd(Zp(0))); break;
            case 0x15: A = Nz(A | Rd(Zp(X))); break;
            case 0x0D: A = Nz(A | Rd(Fetch16())); break;
            case 0x1D: A = Nz(A | Rd(Fetch16() + X)); break;
            case 0x19: A = Nz(A | Rd(Fetch16() + Y)); break;
            case 0x49: A = Nz(A ^ Fetch()); break;
            case 0x45: A = Nz(A ^ Rd(Zp(0))); break;
            case 0x4D: A = Nz(A ^ Rd(Fetch16())); break;
            case 0x69: Adc(Fetch()); break;
            case 0x65: Adc(Rd(Zp(0))); break;
            case 0x75: Adc(Rd(Zp(X))); break;
            case 0x6D: Adc(Rd(Fetch16())); break;
            case 0x7D: Adc(Rd(Fetch16() + X)); break;
            case 0x79: Adc(Rd(Fetch16() + Y)); break;
            case 0xE9: Adc(Fetch() ^ 0xFF); break;
            case 0xE5: Adc(Rd(Zp(0)) ^ 0xFF); break;
            case 0xED: Adc(Rd(Fetch16()) ^ 0xFF); break;
            case 0xFD: Adc(Rd(Fetch16() + X) ^ 0xFF); break;
            case 0xF9: Adc(Rd(Fetch16() + Y) ^ 0xFF); break;
            case 0xC9: Cmp(A, Fetch()); break;
            case 0xC5: Cmp(A, Rd(Zp(0))); break;
            case 0xD5: Cmp(A, Rd(Zp(X))); break;
            case 0xCD: Cmp(A, Rd(Fetch16())); break;
            case 0xDD: Cmp(A, Rd(Fetch16() + X)); break;
            case 0xD9: Cmp(A, Rd(Fetch16() + Y)); break;
            case 0xE0: Cmp(X, Fetch()); break;
            case 0xE4: Cmp(X, Rd(Zp(0))); break;
            case 0xEC: Cmp(X, Rd(Fetch16())); break;
            case 0xC0: Cmp(Y, Fetch()); break;
            case 0xC4: Cmp(Y, Rd(Zp(0))); break;
            case 0xCC: Cmp(Y, Rd(Fetch16())); break;
            case 0x24: { var m = Rd(Zp(0)); _z = (A & m) == 0; _n = (m & 0x80) != 0; _v = (m & 0x40) != 0; break; }
            case 0x2C: { var m = Rd(Fetch16()); _z = (A & m) == 0; _n = (m & 0x80) != 0; _v = (m & 0x40) != 0; break; }
            case 0x0A: _c = (A & 0x80) != 0; A = Nz(A << 1); break;
            case 0x06: addr = Zp(0); { var m = Rd(addr); _c = (m & 0x80) != 0; Wr(addr, Nz(m << 1)); } break;
            case 0x16: addr = Zp(X); { var m = Rd(addr); _c = (m & 0x80) != 0; Wr(addr, Nz(m << 1)); } break;
            case 0x0E: addr = Fetch16(); { var m = Rd(addr); _c = (m & 0x80) != 0; Wr(addr, Nz(m << 1)); } break;
            case 0x4A: _c = (A & 1) != 0; A = Nz(A >> 1); break;
            case 0x46: addr = Zp(0); { var m = Rd(addr); _c = (m & 1) != 0; Wr(addr, Nz(m >> 1)); } break;
            case 0x4E: addr = Fetch16(); { var m = Rd(addr); _c = (m & 1) != 0; Wr(addr, Nz(m >> 1)); } break;
            case 0x2A: { var c = _c ? 1 : 0; _c = (A & 0x80) != 0; A = Nz(A << 1 | c); break; }
            case 0x26: addr = Zp(0); { var m = Rd(addr); var c = _c ? 1 : 0; _c = (m & 0x80) != 0; Wr(addr, Nz(m << 1 | c)); } break;
            case 0x2E: addr = Fetch16(); { var m = Rd(addr); var c = _c ? 1 : 0; _c = (m & 0x80) != 0; Wr(addr, Nz(m << 1 | c)); } break;
            case 0x6A: { var c = _c ? 0x80 : 0; _c = (A & 1) != 0; A = Nz(A >> 1 | c); break; }
            case 0x66: addr = Zp(0); { var m = Rd(addr); var c = _c ? 0x80 : 0; _c = (m & 1) != 0; Wr(addr, Nz(m >> 1 | c)); } break;
            case 0x6E: addr = Fetch16(); { var m = Rd(addr); var c = _c ? 0x80 : 0; _c = (m & 1) != 0; Wr(addr, Nz(m >> 1 | c)); } break;
            case 0x4C: Pc = Fetch16(); break;
            case 0x6C: { var p = Fetch16(); Pc = Rd(p) | Rd((p & 0xFF00) | ((p + 1) & 0xFF)) << 8; break; }
            case 0x20: { var target = Fetch16(); var ret = Pc - 1; Push(ret >> 8); Push(ret & 0xFF); Pc = target; break; }
            case 0x60: { var lo = Pull(); Pc = (lo | Pull() << 8) + 1; break; }
            case 0x40: SetStatus(Pull()); { var lo = Pull(); Pc = lo | Pull() << 8; } break;
            case 0x10: Branch(!_n); break;
            case 0x30: Branch(_n); break;
            case 0x50: Branch(!_v); break;
            case 0x70: Branch(_v); break;
            case 0x90: Branch(!_c); break;
            case 0xB0: Branch(_c); break;
            case 0xD0: Branch(!_z); break;
            case 0xF0: Branch(_z); break;
            default: throw new NotSupportedException($"6502 opcode ${op:X2} at ${Pc - 1:X4}");
        }
    }
}
