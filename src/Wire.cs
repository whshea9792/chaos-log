// Chaos loot for players whose BH does not count it: the same rule as our BH's, fed with what the game
// server sends to this computer. Listening only: nothing is sent, and neither the game nor BH is touched. Needs Windows'
// administrator question once a start, because Windows lets only administrators see network traffic (Listener below).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

// one direction of one connection: segments in, the bytes in order out
class Order {
    readonly Dictionary<uint, byte[]> wait = new Dictionary<uint, byte[]>(); uint next; bool lost;
    public Order(uint first) { next = first; }
    public IEnumerable<byte[]> Add(uint seq, byte[] data) {
        if (lost || data.Length == 0) yield break;
        byte[] had; if (!wait.TryGetValue(seq, out had) || had.Length < data.Length) wait[seq] = data;
        for (bool again = true; again; ) {
            again = false;
            foreach (uint s in wait.Keys.ToList()) {
                int late = unchecked((int)(next - s)); byte[] d = wait[s];
                if (late < 0) continue;  // a piece before it is missing
                wait.Remove(s); if (late >= d.Length) continue;  // all of it seen before
                byte[] rest = new byte[d.Length - late]; Buffer.BlockCopy(d, late, rest, 0, rest.Length); unchecked { next += (uint)rest.Length; } again = true; yield return rest;
            }
        }
        if (wait.Count > 400) lost = true;  // never came: this game can not be read
    }
}

// the game server's messages of one connection
class Decoder {
    static readonly sbyte[] wide = { 1,8,1,12,1,1,1,6,6,11,6,6,9,13,12,16,16,8,26,14,18,11,-1,0,15,2,2,3,5,3,4,6,10,12,12,13,90,90,-1,40,103,97,15,0,8,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,-1,8,13,0,6,0,0,13,0,11,11,0,0,0,16,17,7,1,15,14,42,10,3,0,0,14,7,26,40,-1,5,6,38,5,7,2,7,21,0,7,7,16,21,12,12,16,16,10,1,1,1,1,1,32,10,13,6,2,21,6,13,8,6,18,5,10,0,20,29,0,0,0,0,0,0,2,6,6,11,7,10,33,13,26,6,8,-1,13,9,1,7,16,17,7,-1,-1,7,8,10,7,8,24,3,8,-1,7,-1,7,-1,7,-1,0,-1,-1,1,0,53,-1,5 };
    static readonly byte[] usual = Convert.FromBase64String("AQQGBwcGBwcHCAcICAcJCAgIBwYGBwgICAkJCgoIBwgICgoKCgkKCgkKCgoKCgoLCQkKCgoKCgoKCgoJCgoKCgkKCgkKCQoKCgoKCgkJCgsJCAkKCwkJCgkKCgoLCgoKCgoJCQkKCgcHBwoJCAcKCgoLCgoKCgoKCgoKCwoKCgoHCgoKCwsLCwsKCgsLCwsKCQsLCgsJCQkKCwsLCwsLCwoLCgsLCwsLCwsLCwsLCwsKCwsLCwsLCwoLCwsLCwsLCgsKCwsLCwsLCwsLCwsKCwsLCwsLCwsLCwsLCwsLCwsKCwoLCwsLCwoLCwsLCwsLCgsLCwsLCwsKCwsLCwsLBg==");
    readonly List<byte> have = new List<byte>(); static readonly int[] first = Book(usual); int[] book = first; bool begun, plain, bad;
    static int[] Book(byte[] len) {  // canonical code: length << 16 | code -> symbol, as a table over 15 bits
        int[] order = Enumerable.Range(0, 256).OrderByDescending(s => (int)len[s]).ThenBy(s => s).ToArray(), t = new int[1 << 15]; int code = 0;
        for (int i = 0; i < t.Length; i++) t[i] = -1;
        for (int i = 0; i < 256; i++) { if (i > 0) code = code + 1 >> len[order[i - 1]] - len[order[i]]; int n = len[order[i]]; for (int k = 0, a = code << 15 - n; k < 1 << 15 - n && a + k < t.Length; k++) t[a + k] = n << 16 | order[i]; }
        return t;
    }
    static byte[] Unpack(int[] t, byte[] d, int from, int to) {
        List<byte> o = new List<byte>((to - from) * 2); int bits = 0, n = 0;
        for (int i = from; ; ) {
            while (n < 15 && i < to) { bits = bits << 8 | d[i++]; n += 8; }
            if (n == 0) return o.ToArray();
            int v = t[(n >= 15 ? bits >> n - 15 : bits << 15 - n) & 0x7FFF], l = v >> 16; if (v < 0 || l > n) return o.ToArray();  // what is left is padding
            o.Add((byte)v); n -= l; bits &= (1 << n) - 1;
        }
    }
    static int U(byte[] d, int i) { return i + 1 < d.Length ? d[i] | d[i + 1] << 8 : 0; }
    static int Length(byte[] d, int i) {
        int op = d[i], left = d.Length - i, w = op < wide.Length ? wide[op] : 0; if (w >= 0) return w;
        Func<int, int> b = k => k < left ? d[i + k] : 0;
        switch (op) {
            case 0x16: case 0x5B: return U(d, i + 1);
            case 0x26: { int a = Array.IndexOf(d, (byte)0, Math.Min(i + 10, d.Length)), e = a < 0 ? -1 : Array.IndexOf(d, (byte)0, a + 1); return e < 0 ? 0 : e + 1 - i; }
            case 0x3E: return b(1);
            case 0x94: return 3 * (b(1) + 2);
            case 0x9C: case 0x9D: return b(2);
            case 0xA6: return U(d, i + 2);
            case 0xA8: case 0xAA: return b(6);
            case 0xAC: return b(12);
            case 0xAE: return (U(d, i + 1) > 0x1FD ? 0 : U(d, i + 1)) + 3;
            case 0xAF: return b(1) > 0 ? b(1) + 1 : 2;
            case 0xB3: return b(1) + 7;
        }
        return 0;
    }
    public IEnumerable<byte[]> Add(byte[] data) {
        if (bad) yield break; have.AddRange(data);  // bad: another program on the same port
        while (have.Count >= 2 && !bad) {
            if (!begun) { int n = have[1] > 0 ? have[1] + 1 : 2; if (have[0] != 0xAF) { bad = true; yield break; } if (have.Count < n) yield break; plain = have[1] == 0; have.RemoveRange(0, n); begun = true; continue; }
            byte[] m; if (plain) { m = have.ToArray(); have.Clear(); }
            else {
                int n = have[0] >= 0xF0 ? (have[0] & 15) << 8 | have[1] : have[0], pre = have[0] >= 0xF0 ? 2 : 1; if (n < pre) { bad = true; yield break; } if (have.Count < n) yield break;
                byte[] f = have.GetRange(0, n).ToArray(); have.RemoveRange(0, n); m = Unpack(book, f, pre, n);
            }
            for (int i = 0; i < m.Length; ) {
                int l = Length(m, i); if (l <= 0 || i + l > m.Length) { if (plain && l > 0) have.InsertRange(0, m.Skip(i)); break; }
                byte[] p = new byte[l]; Buffer.BlockCopy(m, i, p, 0, l); i += l;
                if (p[0] == 0xAF && l >= 130 && p[1] == 0x81) { byte[] c = new byte[256]; for (int k = 0; k < 128; k++) { c[2 * k] = (byte)((p[k + 1] & 15) + 1); c[2 * k + 1] = (byte)((p[k + 1] >> 4) + 1); } book = Book(c); }
                yield return p;
            }
            if (plain) yield break;
        }
    }
}

// the rule: who met, who asleep at the pop; experience and time in the River of Flame + Chaos. Times in ms.
class ChaosGame {
    public const int SLEEP = 5100;
    struct Spot { public int X, Y; } struct Gone { public long At; public Spot Spot; }
    readonly Dictionary<int, int> rooms = new Dictionary<int, int>();  // corner x << 16 | y, in steps -> level; a room is 40 x 40 from its own corner, not on a grid
    readonly HashSet<uint> known = new HashSet<uint>(), pets = new HashSet<uint>(); HashSet<uint> asleep = new HashSet<uint>();
    readonly Dictionary<uint, Spot> live = new Dictionary<uint, Spot>(); readonly Dictionary<uint, Gone> gone = new Dictionary<uint, Gone>(), leaving = new Dictionary<uint, Gone>();
    uint me; int level; long first = -1, last = -1; double? exp; const int ASLEEP = 60000;  // so long without a word from the server: the computer slept, or the connection is dead
    public bool Popped; public long PopAt; public int Met; public double Gained; public double Exp { get { return exp ?? 0; } } public long Ms; public string Name = ""; readonly Dictionary<uint, string> players = new Dictionary<uint, string>();
    public string Who { get { string s; return players.TryGetValue(me, out s) ? s : ""; } }  // my character
    public int Drops { get { return Met - asleep.Count; } }
    public long Length { get { return first < 0 ? 0 : last - first; } }
    public bool HasXp { get { return exp != null; } }
    public bool Idle { get { return HasXp && Gained == 0 && Exp < Stats.Next[98]; } }  // parked: it killed nothing. At level 99 nobody gets any
    // the kinds that are never loot: monstats.txt 1.13c, all that do not spawn by themselves or are on the players' side, and BH's own list
    static readonly HashSet<int> never = new HashSet<int>("34-37 106-109 146-159 175-185 190-205 210-211 217-228 230 242-246 250-260 264-272 283-294 296-297 318-331 333 338-344 348-353 355-359 363-369 377-378 392-393 401-406 408-431 450-452 484-491 511-523 526-527 534-545 556 559-561 570 680-681 704-711".Split(' ').SelectMany(r => { int[] v = r.Split('-').Select(int.Parse).ToArray(); return Enumerable.Range(v[0], v[v.Length - 1] - v[0] + 1); }));
    static int U(byte[] p, int i) { return p[i] | p[i + 1] << 8; }
    static uint Id(byte[] p, int i) { return BitConverter.ToUInt32(p, i); }
    static bool In(int room, int x, int y) { int rx = room >> 16, ry = room & 0xFFFF; return x >= rx && x < rx + 40 && y >= ry && y < ry + 40; }
    int LevelAt(int x, int y) { foreach (KeyValuePair<int, int> r in rooms) if (In(r.Key, x, y)) return r.Value; return 0; }
    void Move(uint id, int x, int y) { if (live.ContainsKey(id) && x > 0) live[id] = new Spot { X = x, Y = y }; }
    void Pet(uint id) { pets.Add(id); live.Remove(id); gone.Remove(id); leaving.Remove(id); if (!Popped) known.Remove(id); }
    public void Tick(long now) { if (first < 0) return; if (now - last > ASLEEP) first += now - last; else if (level == 107 || level == 108) Ms += now - last; last = now; }
    public void Message(byte[] p, long now) {
        Tick(now);
        switch (p[0]) {
            case 0x03: rooms.Clear(); level = 0; break;  // another act
            case 0x0B: me = Id(p, 2); break;
            case 0x59: { int e = 6; while (e < 22 && p[e] != 0) e++; players[Id(p, 1)] = new string(System.Text.Encoding.ASCII.GetString(p, 6, e - 6).Select(c => c == ',' || c < 32 ? ' ' : c).ToArray()); break; }  // a player: id, class, name
            case 0x15: if (first < 0) first = last = now; if (p[1] == 0 && Id(p, 2) == me) { int l = LevelAt(U(p, 6), U(p, 8)); if (l > 0) level = l; } break;
            case 0x1A: Add(p[1]); break;
            case 0x1B: Add(U(p, 1)); break;
            case 0x1C: { double v = Id(p, 1); if (exp == null) exp = v; else Add(v - exp.Value); break; }
            case 0x7A: if (p[1] == 1) Pet(Id(p, 9)); break;
            case 0x81: Pet(Id(p, 8)); break;
            case 0x67: case 0x68: Move(Id(p, 1), U(p, 6), U(p, 8)); break;
            case 0x6D: Move(Id(p, 1), U(p, 5), U(p, 7)); break;
            case 0x69: if (p[5] == 8 || p[5] == 9) live.Remove(Id(p, 1)); break;  // it dies in my sight
            case 0x07: {
                int room = U(p, 1) * 5 << 16 | U(p, 3) * 5; rooms[room] = p[5]; level = p[5];
                foreach (uint id in gone.Where(g => In(room, g.Value.Spot.X, g.Value.Spot.Y)).Select(g => g.Key).ToList()) gone.Remove(id);  // back in that room: its monsters are sent again, those not sent are no longer there
                break;
            }
            case 0x08: foreach (var l in leaving) if (now - l.Value.At < 100) gone[l.Key] = new Gone { At = now, Spot = l.Value.Spot }; leaving.Clear(); break;
            case 0x0A: { uint id = Id(p, 2); Spot s; if (p[1] == 1 && live.TryGetValue(id, out s)) { leaving[id] = new Gone { At = now, Spot = s }; live.Remove(id); } break; }
            case 0xAC: {
                uint id = Id(p, 1); int kind = U(p, 5), x = U(p, 7), y = U(p, 9), mode = p[13] & 15; bool dead = mode == 0 || mode == 12;
                gone.Remove(id); leaving.Remove(id); if (dead) asleep.Remove(id);  // its body: it did die
                if (never.Contains(kind) || pets.Contains(id) || LevelAt(x, y) != 108) break;
                if (!Popped) known.Add(id); if (!dead) live[id] = new Spot { X = x, Y = y }; break;
            }
            case 0x89: if (p[1] == 12 && !Popped) { Popped = true; PopAt = now; Met = known.Count; asleep = new HashSet<uint>(gone.Where(g => now - g.Value.At >= SLEEP).Select(g => g.Key)); } break;  // quest event 12: Chaos is cleared
        }
    }
    void Add(double v) { if (exp != null) exp += v; if (level == 107 || level == 108) Gained += v; }
}

// every game server connection of this computer, and the lines of chaos_loot.csv
class Recorder {
    class Link { public Order In; public Decoder Code = new Decoder(); public ChaosGame Game = new ChaosGame(); public string Line = ""; public bool Taken; public DateTime Pop; }
    readonly Dictionary<string, Link> links = new Dictionary<string, Link>(); readonly Action<string> write; readonly Func<string> main; string name = "";
    public readonly List<string> Boxes = new List<string>();  // the characters seen on this computer, the newest first: the player chooses the main one from them
    public Recorder(Action<string> writeLine, Func<string> mainBox = null) { write = writeLine; main = mainBox ?? (() => ""); }
    // one TCP segment; from the server when serverPort is where it comes from
    public void Segment(long ms, DateTime clock, string client, int serverPort, bool fromServer, uint seq, int flags, byte[] data) {
        if (serverPort == 6113) {  // the realm: the name of the game I join (its password follows; it is not read)
            for (int i = 0, n; !fromServer && i + 6 < data.Length; i += n) {  // messages: length, kind, ...; kind 4 = join a game
                n = data[i] | data[i + 1] << 8; if (n < 3 || i + n > data.Length) break; if (data[i + 2] != 4) continue;
                int e = Array.IndexOf(data, (byte)0, i + 5, n - 5); if (e > i + 5 && e - i - 5 <= 15) name = new string(Encoding.ASCII.GetString(data, i + 5, e - i - 5).Select(c => c == ',' || c < 32 ? ' ' : c).ToArray());
            }
            return;
        }
        Link l;
        if (fromServer && (flags & 2) != 0) { End(client, ms); links[client] = new Link { In = new Order(seq + 1) }; links[client].Game.Name = name; return; }
        if (!links.TryGetValue(client, out l)) return;  // began before I listened
        if (fromServer) foreach (byte[] b in l.In.Add(seq, data)) foreach (byte[] m in l.Code.Add(b)) { bool was = l.Game.Popped; try { l.Game.Message(m, ms); } catch (IndexOutOfRangeException) { } catch (ArgumentException) { } if (l.Game.Popped && !was) l.Pop = clock; }
        if ((flags & 5) != 0) End(client, ms);
    }
    public void Tick(long ms) {  // the lines, 3 s after the pop: the experience of the pop is in then
        foreach (string w in links.Values.Select(q => q.Game.Who).Where(w => w != "" && !Boxes.Contains(w)).ToList()) { Boxes.Insert(0, w); if (Boxes.Count > 16) Boxes.RemoveAt(16); }
        foreach (Link l in links.Values.Where(q => q.Game.Popped && !q.Taken && ms - q.Game.PopAt > 3000).ToList()) {
            if (l.Taken) continue;  // its game was written with another box
            string mine = main(); Link best = links.Values.Where(q => q.Game.Popped && Math.Abs(q.Game.PopAt - l.Game.PopAt) < 2000).OrderBy(q => q.Game.Idle).ThenByDescending(q => mine != "" && q.Game.Who == mine && q.Game.Met > 0).ThenByDescending(q => q.Game.Met).First();  // several boxes in one game: of those that fought the main one (chosen by the player), else the one that met most
            foreach (Link q in links.Values.Where(q => q.Game.Popped && Math.Abs(q.Game.PopAt - l.Game.PopAt) < 2000)) q.Taken = true;
            best.Line = "?"; Save(best);
        }
    }
    void End(string client, long ms) { Link l; if (!links.TryGetValue(client, out l)) return; l.Game.Tick(ms); Tick(ms + 4000); if (l.Line != "") Save(l); links.Remove(client); }
    void Save(Link l) {
        ChaosGame g = l.Game; if (g.Met == 0) return; System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture; if (g.Idle) return;
        int lv = g.HasXp ? Array.FindLastIndex(Stats.Next, x => x <= g.Exp) + 1 : 0;
        string s = l.Pop.ToString("yyyy-MM-dd HH:mm:ss", c) + "," + g.Drops + "," + g.Met + "," + g.Name + "," + g.Gained.ToString("0", c) + "," + (g.Ms / 1000.0).ToString("0.0", c) + "," + (g.Length / 1000.0).ToString("0.0", c) + "," + lv + "," + (lv > 0 && lv < 99 ? (Stats.Next[lv] - g.Exp).ToString("0", c) : "0") + "," + g.Who;
        if (s != l.Line) write(s); l.Line = s;
    }
}

// The listener: this program once more, started as administrator by "Count loot". It ends with the window that started it.
static class Listener {
    static readonly object one = new object(); static string log; static bool heard;
    static string said = ""; static List<string> boxes = new List<string>();
    static void Say(string s) { said = s; try { File.WriteAllLines(log, new[] { DateTime.Now.ToString("HH:mm:ss ", System.Globalization.CultureInfo.InvariantCulture) + s }.Concat(boxes)); } catch (Exception) { } }  // the window shows it; under it the characters seen
    public static List<string> Names(string home) { try { return Finder.ReadShared(Path.Combine(home, "loot_recorder.txt")).Split('\n').Skip(1).Select(x => x.Trim()).Where(x => x != "").ToList(); } catch (Exception) { return new List<string>(); } }
    public static string MainBox(string home) { try { return (Finder.ReadShared(Path.Combine(home, "window.txt")).Split('\n').FirstOrDefault(x => x.StartsWith("main=")) ?? "main=").Substring(5).Trim(); } catch (Exception) { return ""; } }  // the window's choice, "" = automatic
    static void Firewall(string what) {  // Windows' firewall hides incoming traffic from a listening program; open only for the two ports of the game's servers, only while listening
        System.Diagnostics.ProcessStartInfo p = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "netsh.exe"), "advfirewall firewall " + what) { UseShellExecute = false, CreateNoWindow = true };
        using (System.Diagnostics.Process q = System.Diagnostics.Process.Start(p)) q.WaitForExit(10000);
    }
    // an IPv4 packet as Windows hands it over; false = not of the game's servers
    public static bool Packet(Recorder r, byte[] b, int n, long ms, DateTime clock) {
        if (n < 40 || b[0] >> 4 != 4 || b[9] != 6 || ((b[6] & 0x3F) << 8 | b[7]) != 0) return false;  // IPv4, TCP, not a fragment
        int t = (b[0] & 15) * 4, all = Math.Min(n, b[2] << 8 | b[3]); if (all == 0) all = n; if (t + 20 > all) return false;
        int from = b[t] << 8 | b[t + 1], to = b[t + 2] << 8 | b[t + 3], data = t + (b[t + 12] >> 4) * 4; bool server = from == 4000 || from == 6113;
        if (!server && to != 4000 && to != 6113 || data > all) return false;
        byte[] d = new byte[all - data]; Buffer.BlockCopy(b, data, d, 0, d.Length); int ip = server ? 16 : 12;
        r.Segment(ms, clock, b[ip] + "." + b[ip + 1] + "." + b[ip + 2] + "." + b[ip + 3] + ":" + (server ? to : from), server ? from : to, server, (uint)(b[t + 4] << 24 | b[t + 5] << 16 | b[t + 6] << 8 | b[t + 7]), b[t + 13], d); return true;
    }
    static readonly Dictionary<string, Socket> on = new Dictionary<string, Socket>();  // the addresses of this computer that are listened to
    static void Hear(string a, Socket s, Recorder r, System.Diagnostics.Stopwatch w) {
        try {
            byte[] b = new byte[1 << 16];
            while (true) {
                int n = s.Receive(b), t = (b[0] & 15) * 4;
                lock (one) if (Packet(r, b, n, w.ElapsedMilliseconds, DateTime.Now) && !heard && (b[t] << 8 | b[t + 1]) == 4000) { heard = true; Say("on, server heard"); }  // from the server: what I send proves nothing
            }
        } catch (Exception) { } finally { s.Close(); lock (one) { Socket q; if (on.TryGetValue(a, out q) && q == s) on.Remove(a); } }  // the network went away: looked for again
    }
    static void Look(Recorder r, System.Diagnostics.Stopwatch w) {  // for addresses: new ones are listened to, those that went are left
        List<IPAddress> now = NetworkInterface.GetAllNetworkInterfaces().Where(f => f.OperationalStatus == OperationalStatus.Up && f.NetworkInterfaceType != NetworkInterfaceType.Loopback).SelectMany(f => f.GetIPProperties().UnicastAddresses).Select(u => u.Address).Where(q => q.AddressFamily == AddressFamily.InterNetwork).ToList();
        lock (one) {
            foreach (string gone in on.Keys.Where(k => now.All(q => q.ToString() != k)).ToList()) { on[gone].Close(); on.Remove(gone); } string why = "";
            foreach (IPAddress q in now.Where(q => !on.ContainsKey(q.ToString()))) {
                Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Raw, ProtocolType.IP); string a = q.ToString();
                try { s.Bind(new IPEndPoint(q, 0)); s.ReceiveBufferSize = 1 << 22; s.IOControl(IOControlCode.ReceiveAll, new byte[] { 3, 0, 0, 0 }, null); } catch (Exception e) { s.Close(); why = e.Message; continue; }  // 3: what this computer gets and sends, not other computers' traffic
                on[a] = s; new System.Threading.Thread(() => Hear(a, s, r, w)) { IsBackground = true }.Start();
            }
            if (!heard) Say(on.Count > 0 ? "on, waiting for a game" : "fault: " + (why == "" ? "no network" : why));
        }
    }
    // the lines that are not in the file yet: it can be open in another program, such as Excel
    static readonly List<string> todo = new List<string>(); static bool stuck;
    public static bool Put(string file, List<string> lines) {
        if (lines.Count == 0) return true;
        try {
            using (FileStream f = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite)) {
                string start = f.Length == 0 ? Stats.TITLES + "\r\n" : ""; if (f.Length > 0) { f.Seek(-1, SeekOrigin.End); if (f.ReadByte() != 10) start = "\r\n"; }  // the last line has no end: somebody wrote in it
                byte[] b = Encoding.ASCII.GetBytes(start + string.Join("\r\n", lines) + "\r\n"); f.Seek(0, SeekOrigin.End); f.Write(b, 0, b.Length);
            }
            lines.Clear(); return true;
        } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
    }
    static void Flush(string file) {
        bool ok = Put(file, todo); if (ok == !stuck) return; stuck = !ok; Say(stuck ? "fault: chaos_loot.csv is open elsewhere" : heard ? "on, server heard" : "on, waiting for a game");
    }
    // the window's word to stop: the number of a counter; it and those before it end. So a new one never takes the word that was for the old one, nor the other way round
    public static bool Told(string stop, long number) { long n; try { return File.Exists(stop) && long.TryParse(Finder.ReadShared(stop).Trim(), out n) && n >= number; } catch (Exception) { return false; } }
    public static int Run(string home, int parent, long number) {
        log = Path.Combine(home, "loot_recorder.txt"); string exe = System.Reflection.Assembly.GetExecutingAssembly().Location, stop = Path.Combine(home, "loot_stop.txt"), file = Path.Combine(home, "chaos_loot.csv"); boxes = Names(home); const string RULE = "name=\"Chaos Log loot counter\"";
        using (System.Threading.Mutex m = new System.Threading.Mutex(false, "ChaosLogListener")) {
            bool mine; try { mine = m.WaitOne(15000); } catch (System.Threading.AbandonedMutexException) { mine = true; }  // the one before is still ending
            if (!mine) { Say("fault: another Chaos Log counts already"); return 1; }
            try {
                System.Diagnostics.Process p = System.Diagnostics.Process.GetProcessById(parent);
                Say("on, starting"); Firewall("delete rule " + RULE); Firewall("add rule " + RULE + " dir=in action=allow program=\"" + exe + "\" protocol=TCP remoteport=4000,6113");
                Recorder r = new Recorder(todo.Add, () => MainBox(home)); r.Boxes.AddRange(boxes); System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew(); DateTime woke = DateTime.UtcNow;
                for (int i = 0; !p.HasExited && !Told(stop, number); i++) {
                    if ((DateTime.UtcNow - woke).TotalSeconds > 30) lock (one) { foreach (Socket s in on.Values) s.Close(); on.Clear(); i = 0; }  // the computer slept: old sockets may hear nothing any more
                    woke = DateTime.UtcNow; if (i % 20 == 0) Look(r, w);
                    lock (one) { r.Tick(w.ElapsedMilliseconds); Flush(file); if (!boxes.SequenceEqual(r.Boxes)) { boxes = r.Boxes.ToList(); Say(said); } }
                    System.Threading.Thread.Sleep(500);
                }
                lock (one) { r.Tick(w.ElapsedMilliseconds + 4000); for (int i = 0; i < 20 && !Put(file, todo); i++) System.Threading.Thread.Sleep(250); }  // a game that popped just now
                Say("off"); return 0;
            } catch (Exception e) { Say("fault: " + e.Message); return 1; } finally { Firewall("delete rule " + RULE); m.ReleaseMutex(); }
        }
    }
}
