// The looks. Four styles (user 2026-12-26), one layout: LoD = the game's own pictures, D2R / Day / Night = drawn here; Day and Night differ in colours only.
// LoD: Diablo II's own fonts, stone, frame and buttons, read from the player's d2data.mpq / d2exp.mpq when the app
// starts. Nothing of the game is kept in the app or in its zip; without the game's files plain fonts and colours are used.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

class Mpq : IDisposable {  // MPQ version 1, read only: encryption and PKWARE implode, all that the pictures need
    static readonly uint[] crypt = Crypt();
    readonly FileStream f; readonly long at; readonly int sector; readonly uint[] hash, block;
    static uint[] Crypt() {
        uint[] t = new uint[0x500]; uint s = 0x00100001;
        for (int i = 0; i < 0x100; i++) for (int k = 0, x = i; k < 5; k++, x += 0x100) {
            s = (s * 125 + 3) % 0x2AAAAB; uint a = (s & 0xFFFF) << 16; s = (s * 125 + 3) % 0x2AAAAB; t[x] = a | (s & 0xFFFF);
        }
        return t;
    }
    static uint Hash(string name, uint kind) {
        uint a = 0x7FED7FED, b = 0xEEEEEEEE;
        foreach (char c in name.ToUpperInvariant()) { a = crypt[(kind << 8) + c] ^ (a + b); b = c + a + b + (b << 5) + 3; }
        return a;
    }
    static void Decrypt(byte[] d, uint key) {
        uint s = 0xEEEEEEEE;
        for (int i = 0; i + 4 <= d.Length; i += 4) {
            s += crypt[0x400 + (key & 0xFF)]; uint v = BitConverter.ToUInt32(d, i) ^ (key + s);
            key = ((~key << 0x15) + 0x11111111) | (key >> 0x0B); s = v + s + (s << 5) + 3;
            d[i] = (byte)v; d[i + 1] = (byte)(v >> 8); d[i + 2] = (byte)(v >> 16); d[i + 3] = (byte)(v >> 24);
        }
    }
    byte[] Bytes(long from, int n) {
        byte[] b = new byte[n]; f.Position = from;
        for (int i = 0; i < n; ) { int k = f.Read(b, i, n - i); if (k <= 0) throw new InvalidDataException(); i += k; }
        return b;
    }
    uint[] Table(uint pos, uint entries, string name) {
        if (entries > 1 << 20) throw new InvalidDataException();
        byte[] b = Bytes(at + pos, (int)entries * 16); Decrypt(b, Hash(name, 3));
        uint[] t = new uint[b.Length / 4]; Buffer.BlockCopy(b, 0, t, 0, b.Length); return t;
    }
    public Mpq(string path) {
        f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        byte[] h = null;
        for (at = 0; at + 32 <= f.Length; at += 0x200) { h = Bytes(at, 32); if (BitConverter.ToUInt32(h, 0) == 0x1A51504D) break; h = null; }
        if (h == null) throw new InvalidDataException();
        sector = 512 << BitConverter.ToUInt16(h, 14);
        hash = Table(BitConverter.ToUInt32(h, 16), BitConverter.ToUInt32(h, 24), "(hash table)"); block = Table(BitConverter.ToUInt32(h, 20), BitConverter.ToUInt32(h, 28), "(block table)");
    }
    public void Dispose() { f.Dispose(); }
    public byte[] Read(string name) {
        uint n = (uint)hash.Length / 4, a = Hash(name, 1), b = Hash(name, 2), e = uint.MaxValue;
        for (uint i = Hash(name, 0) % n, k = 0; k < n; i = (i + 1) % n, k++) {
            uint q = hash[i * 4 + 3]; if (q == uint.MaxValue) return null;
            if (hash[i * 4] == a && hash[i * 4 + 1] == b && q < block.Length / 4) { e = q * 4; break; }
        }
        if (e == uint.MaxValue) return null;
        uint pos = block[e], flags = block[e + 3]; int packed = (int)block[e + 1], size = (int)block[e + 2]; bool enc = (flags & 0x10000) != 0;
        if (size > 1 << 24 || packed > 1 << 24 || (flags & 0x1000300) == 0 || (flags & 0x1000000) != 0) return null;  // none of the pictures is stored in another way
        uint key = Hash(name.Substring(name.LastIndexOf('\\') + 1), 3); if ((flags & 0x20000) != 0) key = (key + pos) ^ (uint)size;
        int parts = (size + sector - 1) / sector; byte[] t = Bytes(at + pos, (parts + 1) * 4), o = new byte[size]; if (enc) Decrypt(t, key - 1);
        for (int i = 0; i < parts; i++) {
            int from = BitConverter.ToInt32(t, i * 4), len = BitConverter.ToInt32(t, i * 4 + 4) - from, want = Math.Min(sector, size - i * sector);
            if (len < 0 || len > sector * 2) throw new InvalidDataException();
            byte[] s = Bytes(at + pos + from, len); if (enc) Decrypt(s, key + (uint)i);
            if (len < want) { int skip = 0; if ((flags & 0x200) != 0) { if (s[0] != 8) return null; skip = 1; } s = Explode(s, skip, want); }
            Buffer.BlockCopy(s, 0, o, i * sector, want);
        }
        return o;
    }
    // ---- PKWARE DCL explode, after Mark Adler's blast.c
    static readonly int[][] lit = Tree(11, 124, 8, 7, 28, 7, 188, 13, 76, 4, 10, 8, 12, 10, 12, 10, 8, 23, 8, 9, 7, 6, 7, 8, 7, 6, 55, 8, 23, 24, 12, 11, 7, 9, 11, 12, 6, 7, 22, 5, 7, 24, 6, 11, 9, 6, 7, 22, 7, 11, 38, 7, 9, 8, 25, 11, 8, 11, 9, 12, 8, 12, 5, 38, 5, 38, 5, 11, 7, 5, 6, 21, 6, 10, 53, 8, 7, 24, 10, 27, 44, 253, 253, 253, 252, 252, 252, 13, 12, 45, 12, 45, 12, 61, 12, 45, 44, 173),
        len = Tree(2, 35, 36, 53, 38, 23), dist = Tree(2, 20, 53, 230, 247, 151, 248);
    static readonly int[] first = { 3, 2, 4, 5, 6, 7, 8, 9, 10, 12, 16, 24, 40, 72, 136, 264 }, more = { 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 };
    static int[][] Tree(params int[] rep) {
        List<int> l = new List<int>(); foreach (int b in rep) for (int i = 0; i <= b >> 4; i++) l.Add(b & 15);
        int[] count = new int[14], off = new int[15], sym = new int[l.Count];
        foreach (int v in l) count[v]++;
        for (int i = 1; i < 14; i++) off[i + 1] = off[i] + count[i];
        for (int i = 0; i < l.Count; i++) if (l[i] > 0) sym[off[l[i]]++] = i;
        return new[] { count, sym };
    }
    static byte[] Explode(byte[] d, int p, int size) {
        byte[] o = new byte[size]; int n = 0, coded = d[p], bits = d[p + 1], q = p + 2, buf = 0, have = 0;
        Func<int, int> take = k => { while (have < k) { buf |= (q < d.Length ? d[q] : 0) << have; q++; have += 8; if (q > d.Length + 8) throw new InvalidDataException(); } int v = buf & ((1 << k) - 1); buf >>= k; have -= k; return v; };
        Func<int[][], int> code = t => {
            int c = 0, f1 = 0, ix = 0;
            for (int i = 1; i < 14; i++) { c |= take(1) ^ 1; int m = t[0][i]; if (c < f1 + m) return t[1][ix + c - f1]; ix += m; f1 = (f1 + m) << 1; c <<= 1; }
            throw new InvalidDataException();
        };
        while (n < size) {
            if (take(1) == 0) { o[n++] = (byte)(coded == 1 ? code(lit) : take(8)); continue; }
            int s = code(len), l = first[s] + take(more[s]); if (l == 519) break;
            int sh = l == 2 ? 2 : bits, back = (code(dist) << sh) + take(sh) + 1; if (back > n) throw new InvalidDataException();
            for (; l > 0 && n < size; l--, n++) o[n] = o[n - back];
        }
        return o;
    }
}

class D2Font {
    readonly Bitmap[] glyph; readonly byte[] wide = new byte[256]; readonly int[] frame = new int[256]; public readonly int High; readonly Font plain; readonly bool caps; public static List<string> Said;  // for the check that every style shows the same
    readonly Dictionary<int, Bitmap[]> tinted = new Dictionary<int, Bitmap[]>();
    public D2Font(Bitmap[] g, byte[] tbl, string family, FontStyle look, float size, int high, bool upper) {
        plain = new Font(family, size, look, GraphicsUnit.Pixel); High = high; caps = upper;  // also for a name the game's font has no letters for
        if (g == null || tbl == null) return;
        for (int i = 12; i + 14 <= tbl.Length; i += 14) { int c = BitConverter.ToUInt16(tbl, i); if (c < 256) { wide[c] = tbl[i + 3]; frame[c] = BitConverter.ToUInt16(tbl, i + 8); } }
        glyph = g; High = g[0].Height;
    }
    bool Has(string s) { return glyph != null && s.All(c => c < 256 && c >= 32 && wide[c] > 0 && frame[c] < glyph.Length); }
    public int Width(string s) { if (caps) s = s.ToUpperInvariant(); return Has(s) ? s.Sum(c => wide[c]) : System.Windows.Forms.TextRenderer.MeasureText(ruler, s, plain, new Size(int.MaxValue, int.MaxValue), System.Windows.Forms.TextFormatFlags.NoPadding | System.Windows.Forms.TextFormatFlags.NoPrefix).Width; }
    static readonly Graphics ruler = Graphics.FromImage(new Bitmap(1, 1));  // without one Windows forgets NoPadding and adds a margin that Draw does not have
    public string Cut(string s, int room) { if (Width(s) <= room) return s; while (s.Length > 1 && Width(s + "...") > room) s = s.Substring(0, s.Length - 1); return s + "..."; }
    // Color.Empty = the font's own colours (the big ones are gold)
    public void Draw(Graphics g, string s, int x, int y, Color c) {
        if (Said != null) Said.Add(s); if (caps) s = s.ToUpperInvariant();
        if (!Has(s)) { System.Windows.Forms.TextRenderer.DrawText(g, s, plain, new Point(x, y + (High - plain.Height) / 2), c.IsEmpty ? Art.Gold : c, System.Windows.Forms.TextFormatFlags.NoPadding | System.Windows.Forms.TextFormatFlags.NoPrefix); return; }
        Bitmap[] set;
        if (c.IsEmpty) set = glyph; else if (!tinted.TryGetValue(c.ToArgb(), out set)) tinted[c.ToArgb()] = set = new Bitmap[glyph.Length];
        foreach (char ch in s) {
            int i = frame[ch]; if (set[i] == null) set[i] = Art.Tint(glyph[i], c);
            g.DrawImageUnscaled(set[i], x, y); x += wide[ch];
        }
    }
}

static class Art {
    // headings; words; notes; left out; numbers; the three tones; lines; every second row; the light on the last 10; behind the words; a button's words and face; under the mouse; the row under the mouse
    public static Color Gold, Pale, Dim, Off, Value, Green, Yellow, Red, Line, Stripe, Glow, Under, Push, Face, Hot, Pick1, Pick2;
    public static readonly string[] Styles = { "LoD", "D2R", "Day", "Night" }; public static string Style = "LoD";
    static bool Lod { get { return Style == "LoD"; } } static bool Rem { get { return Style == "D2R"; } } static bool Day { get { return Style == "Day"; } } static bool Modern { get { return Day || Style == "Night"; } }
    static Color H(uint c) { return Color.FromArgb(c > 0xFFFFFF ? (int)(c >> 24) : 255, (int)(c >> 16 & 255), (int)(c >> 8 & 255), (int)(c & 255)); }
    static void Paint(params uint[] c) { Gold = H(c[0]); Pale = H(c[1]); Dim = H(c[2]); Off = H(c[3]); Value = H(c[4]); Green = H(c[5]); Yellow = H(c[6]); Red = H(c[7]); Line = H(c[8]); Stripe = H(c[9]); Glow = H(c[10]); Under = H(c[11]); Push = H(c[12]); Face = H(c[13]); Hot = H(c[14]); Pick1 = H(c[15]); Pick2 = H(c[16]); }
    public static int Sq { get { return Native ? 42 : Modern ? 34 : 38; } }  // the square buttons: ? and close, and back
    public static int BackWide { get { return Modern ? 76 : Sq; } }
    public static Point CloseAt, TabAt, NoteAt, TitleAt; public static int Box;  // Box: from a check box to its words
    static void Theme() {
        CloseAt = new Point(660 - 114, 25); TabAt = NoteAt = new Point(72, 34); TitleAt = new Point(330, 3); Box = 21;
        if (Lod) Paint(0xC7B377, 0xEBE6D7, 0x9E9480, 0x696358, 0xC7B377, 0x28EB1E, 0xFFF05A, 0xFF5A50, 0x54462A, 0x10FFEBBE, 0x2EEBCD82, 0x12100E, 0xFFE296, 0x3A342C, 0xFFFFFF, 0x96B08630, 0x46785A1E);
        else if (Rem) { Paint(0xD2AC68, 0xE9E1D2, 0xA3978A, 0x6B6259, 0xDCCFB4, 0x4FD84A, 0xF5DC6A, 0xF0685C, 0x4A3B28, 0x0CFFE6C8, 0x26D9A85A, 0x14110F, 0xEBCB8B, 0x2A211A, 0xFFF6DF, 0x78823A1E, 0x503C1A10); CloseAt = new Point(660 - 58, 20); TabAt = NoteAt = new Point(34, 38); TitleAt = new Point(330, 13); }
        else {
            if (Day) Paint(0x14181F, 0x1F2530, 0x5A6472, 0x9AA2AE, 0x2B3340, 0x0A7A3A, 0x8A5A00, 0xB80000, 0xDDE2E9, 0x08000000, 0x16000000, 0xFFFFFF, 0x1F2530, 0xBCD0EC, 0x1640A8, 0x403B7DE0, 0x403B7DE0);
            else Paint(0xF4F6FA, 0xE3E7EE, 0x98A1B0, 0x5F6775, 0xD5DAE3, 0x4ADE94, 0xF7C948, 0xFF7B72, 0x2F3540, 0x08FFFFFF, 0x1CFFFFFF, 0x1C2027, 0xE9ECF2, 0x2B313B, 0xFFFFFF, 0x405A8FE0, 0x405A8FE0);
            CloseAt = new Point(660 - 52, 14); TabAt = new Point(-1, 20); NoteAt = new Point(26, 40); TitleAt = new Point(-26, 10); Box = 35;
        }
    }
    // the words must be readable in every style: 4.5 : 1, and 2 : 1 for games that are left out
    static double Bright(Color c) { return new[] { c.R * .2126, c.G * .7152, c.B * .0722 }.Zip(new[] { c.R, c.G, c.B }, (w, v) => v == 0 ? 0 : w / v * Math.Pow(v / 255.0, 2.2)).Sum(); }
    static double Contrast(Color a, Color b) { double x = Bright(a) + .05, y = Bright(b) + .05; return Math.Max(x, y) / Math.Min(x, y); }
    public static string Unreadable() {
        string was = Style; try { foreach (string s in Styles) { Style = s; Theme(); foreach (Color c in new[] { Gold, Pale, Dim, Value, Green, Yellow, Red, Hot }) if (Contrast(c, Under) < 4.5) return s + " " + c; if (Contrast(Push, Face) < 4.5 || Contrast(Hot, Face) < 4.5 || Modern && (Contrast(Hot, Over) < 4.5 || Contrast(Here, Chosen) < 4.5)) return s + " button"; if (Contrast(Off, Under) < 2) return s + " off"; } return ""; } finally { Style = was; Theme(); }
    }
    public static D2Font Text, Small, Head, Big, Title;  // the table; dates and notes; headings; the main number; the name
    public static Bitmap[] Help, Stone, ButtonArt, Check, Square; public static System.Windows.Forms.Cursor Hand;
    public static bool Native;  // the game's own pictures are there

    public static Bitmap Tint(Bitmap b, Color c) {
        Bitmap o = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb);
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) {
            Color p = b.GetPixel(x, y); if (p.A == 0) continue;
            int l = Math.Min(255, Math.Max(p.R, Math.Max(p.G, p.B)) * 5 / 4); o.SetPixel(x, y, Color.FromArgb(c.R * l / 255, c.G * l / 255, c.B * l / 255));
        }
        return o;
    }
    static Bitmap[] Dc6(byte[] b, byte[] pal) {
        int n = BitConverter.ToInt32(b, 16) * BitConverter.ToInt32(b, 20); Bitmap[] o = new Bitmap[n];
        for (int k = 0; k < n; k++) {
            int at = BitConverter.ToInt32(b, 24 + k * 4), w = BitConverter.ToInt32(b, at + 4), h = BitConverter.ToInt32(b, at + 8), p = at + 32, end = p + BitConverter.ToInt32(b, at + 28), x = 0, y = h - 1;
            int[] px = new int[w * h];
            while (p < end) {
                int c = b[p++];
                if (c == 0x80) { x = 0; y--; } else if ((c & 0x80) != 0) x += c & 0x7F;
                else for (; c > 0; c--, x++) { int i = b[p++] * 3; if (x < w && y >= 0) px[y * w + x] = unchecked((int)0xFF000000) | pal[i + 2] << 16 | pal[i + 1] << 8 | pal[i]; }
            }
            Bitmap m = new Bitmap(w, h, PixelFormat.Format32bppPArgb); BitmapData d = m.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, m.PixelFormat);
            Marshal.Copy(px, 0, d.Scan0, px.Length); m.UnlockBits(d); o[k] = m;
        }
        return o;
    }
    [StructLayout(LayoutKind.Sequential)] struct IconInfo { public bool Icon; public int X, Y; public IntPtr Mask, Color; }
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr icon, out IconInfo i);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref IconInfo i);
    static System.Windows.Forms.Cursor Glove(Bitmap b) {  // the game's glove points with its top left corner
        IconInfo i; if (!GetIconInfo(b.GetHicon(), out i)) return null;
        i.Icon = false; i.X = i.Y = 1; IntPtr c = CreateIconIndirect(ref i); return c == IntPtr.Zero ? null : new System.Windows.Forms.Cursor(c);
    }
    public static void Load(string folder) {
        Native = false; Hand = null; Theme(); if (!Lod) folder = null; List<Mpq> from = new List<Mpq>(); Dictionary<string, Bitmap[]> got = new Dictionary<string, Bitmap[]>(); Dictionary<string, byte[]> tbl = new Dictionary<string, byte[]>();
        try {
            foreach (string n in new[] { "d2exp.mpq", "d2data.mpq" }) if (folder != null && File.Exists(Path.Combine(folder, n))) from.Add(new Mpq(Path.Combine(folder, n)));
            Func<string, byte[]> read = n => from.Select(m => m.Read(n)).FirstOrDefault(d => d != null);
            byte[] pal = read(@"data\global\palette\ACT1\pal.dat");
            if (pal != null && pal.Length >= 768) {
                foreach (string n in new[] { "fontformal11", "fontformal10", "font16", "fontformal12", "font24" }) { got[n] = Dc6(read(@"data\local\font\latin\" + n + ".dc6"), pal); tbl[n] = read(@"data\local\font\latin\" + n + ".tbl"); }
                foreach (string n in new[] { @"MENU\helpborder", @"FrontEnd\PopUpLarge", @"FrontEnd\MediumButtonBlank", @"FrontEnd\clickbox", @"PANEL\buysellbtn", @"CURSOR\ohand" }) got[n] = Dc6(read(@"data\global\ui\" + n + ".dc6"), pal);
                Help = got[@"MENU\helpborder"]; Stone = got[@"FrontEnd\PopUpLarge"]; ButtonArt = got[@"FrontEnd\MediumButtonBlank"]; Check = got[@"FrontEnd\clickbox"]; Square = got[@"PANEL\buysellbtn"]; Hand = Glove(got[@"CURSOR\ohand"][0]);
                Native = Help.Length >= 8 && Stone.Length >= 2 && ButtonArt.Length >= 2 && Check.Length >= 2 && Square.Length >= 14;
            }
        } catch (Exception) { Native = false; }  // another version of the files, or one missing: plain looks
        foreach (Mpq m in from) m.Dispose();
        string body = Rem ? "Palatino Linotype" : Modern ? "Segoe UI" : "Segoe UI Semibold", heads = Modern ? "Segoe UI Semibold" : body; float more = Rem ? 1 : 0;
        Func<string, float, int, D2Font> font = (n, size, high) => { bool head = n == "font16" || n == "font24" || n == "fontformal12"; return new D2Font(Native ? got[n] : null, Native ? tbl[n] : null, head ? heads : body, head && Rem ? FontStyle.Bold : FontStyle.Regular, size + (head && Rem ? 0 : more), high, Rem && head && n != "fontformal12"); };
        Text = font("fontformal11", 13, 16); Small = font("fontformal10", Rem ? 11.5f : 12, 15); Head = font("font16", 13, 16); Big = font("fontformal12", 17, 20); Title = font("font24", 20, 26);
    }
    // the window's back: dark stone and the frame of the game's Help screen, closed at the foot with its own top turned over
    static Bitmap slot;  // the gold frame round the X in the game's border, 36 x 36, taken from there
    static void Framed(Graphics g, Rectangle r, Bitmap button) {
        InterpolationMode was = g.InterpolationMode; PixelOffsetMode off = g.PixelOffsetMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; float k = r.Width / 36f;
        if (slot != null) g.DrawImage(slot, r); g.DrawImage(button, new RectangleF(r.X + 2 * k, r.Y + 2 * k, 32 * k, 32 * k), new RectangleF(0, 0, 32, 32), GraphicsUnit.Pixel); g.InterpolationMode = was; g.PixelOffsetMode = off;
    }
    public static Bitmap Back(int w, int h) {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b)) {
            if (Rem) { Forged(g, w, h); return b; }
            if (Modern) { g.Clear(Day ? Color.FromArgb(241, 243, 247) : Color.FromArgb(18, 21, 26)); using (Pen p = new Pen(Day ? Color.FromArgb(176, 184, 196) : Line)) g.DrawRectangle(p, 0, 0, w - 1, h - 1); return b; }
            g.Clear(Color.FromArgb(18, 16, 14));
            if (!Native) { using (Pen p = new Pen(Color.FromArgb(120, 98, 52), 2)) g.DrawRectangle(p, 5, 5, w - 11, h - 11); return b; }
            using (Bitmap s = Stone[0].Clone(new Rectangle(8, 8, 246, 240), PixelFormat.Format32bppPArgb)) using (TextureBrush t = new TextureBrush(s, WrapMode.TileFlipXY)) g.FillRectangle(t, 0, 0, w, h);
            using (Bitmap top = new Bitmap(w, 256, PixelFormat.Format32bppPArgb)) {
                using (Graphics q = Graphics.FromImage(top)) {
                    q.DrawImageUnscaled(Help[0], 0, 0);
                    q.SetClip(new Rectangle(w - 320, 0, 320, 256)); q.DrawImageUnscaled(Help[4], w - 320, 0); q.DrawImageUnscaled(Help[5], w - 64, 0);
                }
                for (int y = 256; y < h - 256; y += 60) g.DrawImage(top, new Rectangle(0, y, w, Math.Min(60, h - 256 - y)), new Rectangle(0, 180, w, Math.Min(60, h - 256 - y)), GraphicsUnit.Pixel);
                g.DrawImageUnscaled(top, 0, 0);
                slot = b.Clone(new Rectangle(CloseAt.X - 2, CloseAt.Y - 2, 36, 36), PixelFormat.Format32bppPArgb); Rectangle hole = new Rectangle(w - 142, 14, 80, 60);  // the slot of the X: kept for the buttons that are drawn, taken out of the border
                using (Graphics q = Graphics.FromImage(top)) { q.CompositingMode = CompositingMode.SourceCopy; q.FillRectangle(Brushes.Transparent, hole); }
                using (Bitmap s = Stone[0].Clone(new Rectangle(8, 8, 246, 240), PixelFormat.Format32bppPArgb)) using (TextureBrush t = new TextureBrush(s, WrapMode.TileFlipXY)) g.FillRectangle(t, hole); g.SetClip(hole); g.DrawImageUnscaled(top, 0, 0); g.ResetClip();
                top.RotateFlip(RotateFlipType.RotateNoneFlipY); g.DrawImageUnscaled(top, 0, h - 256);
            }
            g.DrawRectangle(Pens.Black, 0, 0, w - 1, h - 1);
        }
        return b;
    }
    static readonly Color Bronze = Color.FromArgb(150, 112, 62), Shade = Color.FromArgb(70, 50, 28);
    static void Smooth(Graphics g, Action a) { SmoothingMode m = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; a(); g.SmoothingMode = m; }
    static void Gem(Graphics g, float x, float y, float r) { PointF[] q = { new PointF(x, y - r), new PointF(x + r, y), new PointF(x, y + r), new PointF(x - r, y) }; using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(x - r, y - r, 2 * r + 1, 2 * r + 1), Color.FromArgb(240, 205, 135), Color.FromArgb(104, 68, 30), 60f)) g.FillPolygon(b, q); g.DrawPolygon(Pens.Black, q); }
    static void Forged(Graphics g, int w, int h) {  // the feel of Diablo II: Resurrected: warm black, thin bronze, small gems; no picture of that game is used
        using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(36, 29, 25), Color.FromArgb(12, 10, 9), 90f)) g.FillRectangle(b, 0, 0, w, h);
        using (GraphicsPath e = new GraphicsPath()) { e.AddEllipse(-w / 4, -h / 5, w * 3 / 2, h * 7 / 5); using (PathGradientBrush b = new PathGradientBrush(e) { CenterColor = Color.FromArgb(40, 120, 84, 52), SurroundColors = new[] { Color.Transparent } }) g.FillPath(b, e); }
        Smooth(g, () => {
            using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, 0, w, h), Color.FromArgb(196, 152, 88), Color.FromArgb(84, 60, 32), 60f)) using (Pen p = new Pen(b, 3)) g.DrawRectangle(p, 4, 4, w - 9, h - 9);
            using (Pen p = new Pen(Shade)) { g.DrawRectangle(p, 0, 0, w - 1, h - 1); g.DrawRectangle(p, 9, 9, w - 19, h - 19); }
            foreach (int x in new[] { 9, w - 10 }) foreach (int y in new[] { 9, h - 10 }) { int sx = x < w / 2 ? 1 : -1, sy = y < h / 2 ? 1 : -1; using (Pen p = new Pen(Bronze, 1.5f)) { g.DrawLines(p, new[] { new Point(x, y + 34 * sy), new Point(x + 8 * sx, y + 26 * sy), new Point(x + 8 * sx, y + 8 * sy), new Point(x + 26 * sx, y + 8 * sy), new Point(x + 34 * sx, y) }); } Gem(g, x, y, 6); }
            foreach (int s in new[] { -1, 1 }) using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(w / 2 - 231, 0, 462, 1), s < 0 ? Color.Transparent : Bronze, s < 0 ? Bronze : Color.Transparent, 0f)) using (Pen p = new Pen(b, 1.5f)) g.DrawLine(p, w / 2 + s * 90, 24, w / 2 + s * 230, 24);
            Gem(g, w / 2 - 88, 24, 4); Gem(g, w / 2 + 88, 24, 4);
        });
    }
    static GraphicsPath Round(RectangleF r, float k) { GraphicsPath p = new GraphicsPath(); k *= 2; p.AddArc(r.X, r.Y, k, k, 180, 90); p.AddArc(r.Right - k, r.Y, k, k, 270, 90); p.AddArc(r.Right - k, r.Bottom - k, k, k, 0, 90); p.AddArc(r.X, r.Bottom - k, k, k, 90, 90); p.CloseFigure(); return p; }
    static void Soft(Graphics g, RectangleF r, float k, Color c) { Smooth(g, () => { using (GraphicsPath p = Round(r, k)) using (Brush b = new SolidBrush(c)) g.FillPath(b, p); }); }
    static void Cut(Graphics g, Rectangle r, Color top, Color foot, Color edge) {  // a plate with its corners cut
        int k = r.Height < 20 ? 2 : 5; Point[] q = { new Point(r.X + k, r.Y), new Point(r.Right - k, r.Y), new Point(r.Right, r.Y + k), new Point(r.Right, r.Bottom - k), new Point(r.Right - k, r.Bottom), new Point(r.X + k, r.Bottom), new Point(r.X, r.Bottom - k), new Point(r.X, r.Y + k) };
        Smooth(g, () => { using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), top, foot, 90f)) g.FillPolygon(b, q); using (Pen p = new Pen(edge, 1.4f)) g.DrawPolygon(p, q); });
    }
    static Color Over { get { return Day ? Color.FromArgb(168, 194, 231) : Color.FromArgb(60, 68, 82); } } static readonly Color Chosen = Color.FromArgb(44, 104, 196);
    public static Color Here { get { return Modern ? Color.White : Green; } }  // the words on the button of what is open
    public static void Button(Graphics g, Rectangle r, bool down, bool hot, bool here = false) {
        Bitmap a = Native ? ButtonArt[down ? 1 : 0] : null; if (a != null && r.Height == a.Height) { g.DrawImageUnscaled(a, r.Location); return; }
        if (a != null) {  // a larger one: both ends of the game's button in their own proportions, met in the middle of the stone
            float k = (float)r.Height / a.Height; int half = r.Width / 2; InterpolationMode was = g.InterpolationMode; PixelOffsetMode off = g.PixelOffsetMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(a, new RectangleF(r.X, r.Y, half, r.Height), new RectangleF(0, 0, half / k, a.Height), GraphicsUnit.Pixel); g.DrawImage(a, new RectangleF(r.X + half, r.Y, half, r.Height), new RectangleF(a.Width - half / k, 0, half / k, a.Height), GraphicsUnit.Pixel); g.InterpolationMode = was; g.PixelOffsetMode = off; return;
        }
        if (Lod) { using (Brush b = new SolidBrush(down ? Color.FromArgb(40, 52, 44) : Face)) g.FillRectangle(b, r); Well(g, r); return; }
        r.Inflate(-2, -2); if (Rem) { Cut(g, r, down ? Color.FromArgb(24, 18, 14) : hot ? Color.FromArgb(74, 52, 34) : Color.FromArgb(54, 42, 33), Color.FromArgb(24, 18, 14), hot ? Color.FromArgb(214, 170, 100) : Bronze); return; }
        Soft(g, r, 8, here ? Chosen : down ? Day ? Color.FromArgb(150, 180, 222) : Color.FromArgb(34, 39, 47) : hot ? Over : Face);
    }
    // on = a green mark, off = a grey X
    public static void Tick(Graphics g, int x, int y, bool on) {
        float cx = x + 7.5f, cy = y + 8.5f; Color grey = Color.FromArgb(150, 150, 150);
        if (Native) { g.DrawImageUnscaled(Check[0], x, y); cy = y + 8; }
        else if (Modern) { Soft(g, new RectangleF(x, y + 1, 28, 15), 7, on ? Color.FromArgb(34, 160, 94) : Day ? Color.FromArgb(204, 210, 219) : Color.FromArgb(62, 69, 81)); cx = x + (on ? 20.5f : 7.5f); Smooth(g, () => g.FillEllipse(on ? Brushes.White : Brushes.Transparent, cx - 5.5f, y + 3, 11, 11)); if (on) return; grey = Day ? Color.FromArgb(104, 113, 126) : Color.FromArgb(178, 186, 199); }
        else if (Rem) Cut(g, new Rectangle(x, y + 1, 14, 14), Color.FromArgb(20, 15, 12), Color.FromArgb(38, 29, 22), Bronze);
        else Well(g, new Rectangle(x, y + 1, 15, 15));
        Smooth(g, () => { using (Pen p = new Pen(on ? Green : grey, on ? 2.4f : 1.8f)) if (on) g.DrawLines(p, new[] { new PointF(cx - 4, cy), new PointF(cx - 1, cy + 3), new PointF(cx + 4, cy - 4) }); else { g.DrawLine(p, cx - 3, cy - 3, cx + 3, cy + 3); g.DrawLine(p, cx - 3, cy + 3, cx + 3, cy - 3); } });
    }
    public static void Arrow(Graphics g, int x, int y, bool open, Color c) { Smooth(g, () => { using (Brush b = new SolidBrush(c)) g.FillPolygon(b, open ? new[] { new Point(x, y + 1), new Point(x + 9, y + 1), new Point(x + 4, y + 7) } : new[] { new Point(x + 1, y - 1), new Point(x + 7, y + 4), new Point(x + 1, y + 9) }); }); }
    public static void Back(Graphics g, Rectangle r, bool down, bool hot) {  // LoD: the arrow button of the game's own panels; D2R: the same, drawn; Day and Night: a framed button (user)
        if (Native) { Framed(g, r, Square[down ? 13 : 12]); return; }
        if (Modern) {
            Plate(g, r, hot ? Color.FromArgb(40, 90, 143, 224) : Face, hot ? Hot : Dim);
            List<string> said = D2Font.Said; D2Font.Said = null; Text.Draw(g, "Back", r.X + 29, r.Y + r.Height / 2 - 8, hot ? Hot : Push); D2Font.Said = said;  // a word only these two styles have
        } else if (Rem) Cut(g, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), hot ? Color.FromArgb(74, 52, 34) : Color.FromArgb(54, 42, 33), Color.FromArgb(24, 18, 14), hot ? Color.FromArgb(214, 170, 100) : Bronze); else Well(g, r);
        int x = r.X + (Modern ? 12 : r.Width / 2 - 8), y = r.Y + r.Height / 2; Smooth(g, () => { using (Brush b = new SolidBrush(hot ? Hot : Push)) if (Modern) using (Pen p = new Pen(b, 2)) { g.DrawLine(p, x, y, x + 11, y); g.DrawLines(p, new[] { new Point(x + 5, y - 5), new Point(x, y), new Point(x + 5, y + 5) }); }
            else g.FillPolygon(b, new[] { new Point(x, y), new Point(x + 8, y - 7), new Point(x + 8, y - 3), new Point(x + 16, y - 3), new Point(x + 16, y + 3), new Point(x + 8, y + 3), new Point(x + 8, y + 7) }); });
    }
    public static void Ask(Graphics g, Rectangle r, bool down, bool hot) {  // LoD: the "?" button of the game's shops; else the same, drawn
        if (Native) { Framed(g, r, Square[down ? 9 : 8]); return; }
        Plain(g, r, hot); Quiet(() => Big.Draw(g, "?", r.X + r.Width / 2 - Big.Width("?") / 2, r.Y + r.Height / 2 - 10, hot ? Hot : Push));
    }
    public static void Tips(Graphics g, Rectangle r, bool down, bool hot) {  // LoD: the empty button of the game's shops, with a word on it
        if (Native) Framed(g, r, Square[down ? 1 : 0]); else Plain(g, r, hot); int x = r.X + r.Width / 2 - Small.Width("Tips") / 2 - (down ? 1 : 0), y = r.Y + r.Height / 2 - 8 + (down ? 1 : 0);
        Quiet(() => { if (Native) foreach (Point p in new[] { new Point(-1, 0), new Point(1, 0), new Point(0, -1), new Point(0, 1), new Point(1, 1) }) Small.Draw(g, "Tips", x + p.X, y + p.Y, Color.FromArgb(12, 10, 8)); Small.Draw(g, "Tips", x, y, hot ? Hot : Push); });
    }
    static void Plate(Graphics g, Rectangle r, Color face, Color edge) { Smooth(g, () => { using (GraphicsPath p = Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), 7)) using (Brush b = new SolidBrush(face)) using (Pen q = new Pen(edge, 1.2f)) { g.FillPath(b, p); g.DrawPath(q, p); } }); }  // Day and Night: a framed button (user)
    static void Plain(Graphics g, Rectangle r, bool hot) { if (Rem) Cut(g, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), hot ? Color.FromArgb(74, 52, 34) : Color.FromArgb(54, 42, 33), Color.FromArgb(24, 18, 14), hot ? Color.FromArgb(214, 170, 100) : Bronze); else if (Lod) Well(g, r); else Plate(g, r, hot ? Color.FromArgb(40, 90, 143, 224) : Face, hot ? Hot : Dim); }
    static void Quiet(Action a) { List<string> said = D2Font.Said; D2Font.Said = null; a(); D2Font.Said = said; }  // words that are part of a button's look
    public static void Cross(Graphics g, Rectangle r, bool down, bool hot) {
        if (Native) { Framed(g, r, Square[down ? 11 : 10]); return; }
        if (Rem) Cut(g, new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), Color.FromArgb(hot ? 110 : 66, 26, 18), Color.FromArgb(30, 12, 9), Bronze); else if (Lod) Well(g, r); else Plate(g, r, hot ? Color.FromArgb(200, 52, 48) : Face, hot ? Color.FromArgb(200, 52, 48) : Dim);
        float m = r.Width * 11 / 32f; Smooth(g, () => { using (Pen p = new Pen(hot && !Rem && !Lod ? Color.White : Rem ? Push : Pale, 2)) { g.DrawLine(p, r.X + m, r.Y + m, r.Right - m, r.Bottom - m); g.DrawLine(p, r.X + m, r.Bottom - m, r.Right - m, r.Y + m); } });
    }
    public static void Bar(Graphics g, Color c, float x, float y, float w, float h) {
        using (Brush b = new SolidBrush(c)) if (!Rem || h < 3) g.FillRectangle(b, x, y, w, h); else using (LinearGradientBrush q = new LinearGradientBrush(new RectangleF(x, y - 1, w, h + 2), System.Windows.Forms.ControlPaint.Light(c, .3f), Color.FromArgb(c.R / 2, c.G / 2, c.B / 2), 90f)) g.FillRectangle(q, x, y, w, h);
        if (Lod) foreach (var e in new[] { Tuple.Create(System.Windows.Forms.ControlPaint.Light(c, .6f), x, y, w, 1f), Tuple.Create(System.Windows.Forms.ControlPaint.Light(c, .3f), x, y, 1f, h), Tuple.Create(Color.FromArgb(90, 0, 0, 0), x + w - 1, y + 1, 1f, h - 1) }) using (Brush b = new SolidBrush(e.Item1)) g.FillRectangle(b, e.Item2, e.Item3, e.Item4, e.Item5);
    }
    public static void Experience(Graphics g, Rectangle r) {
        Color a = Lod ? Color.FromArgb(240, 226, 180) : Rem ? Color.FromArgb(236, 190, 104) : Color.FromArgb(90, 143, 224), z = Lod ? Color.FromArgb(120, 100, 56) : Rem ? Color.FromArgb(120, 66, 22) : a;
        using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(0, r.Y - 2, 1, 14), a, z, 90f)) g.FillRectangle(b, r);
    }
    public static void Well(Graphics g, Rectangle r) {  // LoD: sunk into the stone, as the slots of the stash
        if (Rem) { using (LinearGradientBrush b = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(200, 8, 6, 5), Color.FromArgb(140, 16, 12, 10), 90f)) g.FillRectangle(b, r); using (Pen p = new Pen(Color.FromArgb(94, 70, 40))) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); return; }
        if (Modern) { Soft(g, new RectangleF(r.X, r.Y, r.Width, r.Height), Math.Min(8, r.Height / 2f), Under); if (Day) Smooth(g, () => { using (GraphicsPath p = Round(new RectangleF(r.X, r.Y, r.Width - 1, r.Height - 1), Math.Min(8, (r.Height - 1) / 2f))) using (Pen q = new Pen(Line)) g.DrawPath(q, p); }); return; }
        using (Brush b = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillRectangle(b, r);
        using (Pen dark = new Pen(Color.FromArgb(84, 70, 42))) using (Pen lit = new Pen(Color.FromArgb(120, 112, 98))) {
            g.DrawLine(dark, r.Left, r.Top, r.Right - 1, r.Top); g.DrawLine(dark, r.Left, r.Top, r.Left, r.Bottom - 1);
            g.DrawLine(lit, r.Left, r.Bottom - 1, r.Right - 1, r.Bottom - 1); g.DrawLine(lit, r.Right - 1, r.Top, r.Right - 1, r.Bottom - 1);
        }
    }
}
