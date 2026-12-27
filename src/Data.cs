// The numbers. Three places they can come from, the best one there is used:
//   Seals  chaos_loot.csv next to the app, written by a BH that counts the loot of the Chaos seals:
//          "time,dropped,met,game,xp,seconds,length,level,left,character"; the last line with the same time and character counts, old lines are shorter
//   Runs   the "Save Run Details" file of the Slashdiablo BH (since December 2020), one line a game, columns found by their heading
//   Clock  no such BH: the app itself notes when Diablo II joins and leaves a game server (Windows' list of connections)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

enum Source { Seals, Runs, Clock }

class Game {
    public static bool Whole = true;  // xp per second: over the whole game, or over the time in the River of Flame + Chaos only
    public Source From; public DateTime At; public string Name = "", Area = "", Who = ""; public int Drops, Met, Level; public double Left, Secs, Len; public double? Xp, Kills;  // Secs, Len 0 = not recorded; Who: the character, "" = not recorded
    public bool Hide;  // Count loot was off: its loot is not shown
    public double? Pct { get { return Met > 0 && !Hide ? 100.0 * Drops / Met : (double?)null; } }
    public double Basis { get { return From == Source.Seals && !Whole ? Secs : Len; } }
    public double? Rate { get { return Xp != null && Basis > 0 ? Xp / Basis : null; } }
    public bool Counts { get { return From == Source.Seals ? Met >= Stats.FEW : Len >= Stats.SHORT; } }
    public bool Chaos { get { string a = Area.ToLowerInvariant(); return a == "" || a.Contains("chaos sanct") || a.Contains("river of flame") || a.Contains("pandemonium fortress"); } }
}

static class Stats {
    public const int FEW = 50, SHORT = 30, SHOWN = 10;  // fewer monsters met, or a shorter game: came late or left at once, not a run; the last games listed
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    static bool Num(string s, out double v) { return double.TryParse(s, NumberStyles.Float, C, out v) && Math.Abs(v) < 1e11; }  // no number of the game is larger: not NaN, not a broken line

    // also as Excel writes it when the player saved the file there: in Windows' own way, mostly without seconds
    static bool When(string s, out DateTime t) { return (DateTime.TryParseExact(s, "yyyy-MM-dd HH:mm:ss", C, DateTimeStyles.None, out t) || s.Length > 11 && s.Contains(":") && DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.None, out t)) && t.Year >= 2000 && t.Year < 2100; }
    static double Seconds(double v) { return v > 0 && v < 7 * 86400 ? v : 0; }  // a broken line must not give a game of a hundred years
    // newest first. The time is what tells games apart (deleted games, sessions): of two that ended in the same second, two windows, the later one in the files is moved by the smallest step there is
    static List<Game> Sorted(IEnumerable<Game> l) {
        HashSet<long> taken = new HashSet<long>(); List<Game> o = new List<Game>();
        foreach (Game g in l) { while (!taken.Add(g.At.Ticks)) g.At = g.At.AddTicks(1); o.Add(g); }
        return o.OrderByDescending(g => g.At).ToList();
    }
    public const string TITLES = "Date and time,Dropped,Met,Game,XP,River+Chaos sec,Length sec,Level,XP to next level,Character";
    // the titles on top of a file that has none: BH writes lines only (user). The file is closed to others for that moment; open elsewhere = next time
    public static void Title(string file) {
        try {
            File.Copy(file, file + ".bak", true); using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
                byte[] b = new byte[f.Length]; int n = 0, k; while (n < b.Length && (k = f.Read(b, n, b.Length - n)) > 0) n += k; if (n == 0 || !char.IsDigit((char)b[0])) return;
                b = System.Text.Encoding.ASCII.GetBytes(TITLES + "\r\n").Concat(b).ToArray(); f.Position = 0; f.Write(b, 0, b.Length);
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static List<Game> Seals(string text) {
        Dictionary<string, Game> byTime = new Dictionary<string, Game>(); Dictionary<string, int> order = new Dictionary<string, int>();  // by time and character; where it stands in the file
        foreach (string line in text.Split('\n')) {
            string[] p = line.Trim('\r', ' ', '\uFEFF').Split(','); Game g = new Game(); double xp;
            if (p.Length < 3 || !When(p[0], out g.At)
                || !int.TryParse(p[1], out g.Drops) || !int.TryParse(p[2], out g.Met) || g.Met <= 0 || g.Drops < 0 || g.Drops > g.Met) continue;
            g.Name = p.Length > 3 ? p[3] : "";
            if (p.Length > 5 && Num(p[4], out xp) && Num(p[5], out g.Secs) && (g.Secs = Seconds(g.Secs)) > 0) g.Xp = xp; else g.Secs = 0;
            if (p.Length > 6 && Num(p[6], out g.Len)) g.Len = Seconds(g.Len); else g.Len = 0;
            if (p.Length < 9 || !int.TryParse(p[7], out g.Level) || !Num(p[8], out g.Left) || g.Left <= 0 || g.Level < 1 || g.Level > 98) { g.Level = 0; g.Left = 0; }
            if (p.Length > 9) g.Who = p[9].Trim(); string key = p[0] + "," + g.Who;
            if (g.Xp == 0 && p.Length > 7 && p[7] != "99") { byTime.Remove(key); continue; }  // no experience at all: a parked character, it killed nothing. At level 99 nobody gets any
            if (!order.ContainsKey(key)) order[key] = order.Count; byTime[key] = g;
        }
        return Sorted(byTime.OrderBy(k => order[k.Key]).Select(k => k.Value));
    }

    static List<string> Fields(string line) {
        List<string> o = new List<string>(); StringBuilder b = new StringBuilder(); bool q = false;
        foreach (char c in line.TrimEnd('\r')) if (c == '"') q = !q; else if (c == ',' && !q) { o.Add(b.ToString().Trim()); b.Clear(); } else b.Append(c);
        o.Add(b.ToString().Trim()); return o;
    }
    static double Span(string s) {  // seconds, or h:mm:ss
        double v; if (Num(s, out v)) return v;
        string[] p = s.Split(':'); int h, m, x; return p.Length == 3 && int.TryParse(p[0], out h) && int.TryParse(p[1], out m) && int.TryParse(p[2], out x) ? h * 3600 + m * 60 + x : 0;
    }
    // the headings are the player's own words in BH_settings.cfg: these are the ones of the packages and the likely others
    public static List<Game> Runs(string text) {
        List<Game> l = new List<Game>(); Dictionary<string, int> col = null; int cols = 0;
        foreach (string line in text.TrimStart('\uFEFF').Split('\n')) {
            if (line.Trim() == "") continue;
            List<string> f = Fields(line);
            if (col == null || f.Count == cols && f.Any(x => x.Equals("date", StringComparison.OrdinalIgnoreCase)) && !f.Any(x => Regex.IsMatch(x, @"^\d{4}-\d\d-\d\d$"))) {
                cols = f.Count; col = new Dictionary<string, int>();
                for (int i = 0; i < cols; i++) col[Regex.Replace(f[i].ToLowerInvariant(), "[^a-z0-9]", "")] = i;
                continue;
            }
            if (f.Count < cols) continue;  // half a line, still being written
            Func<string, string> get = names => { int i; foreach (string n in names.Split(' ')) if (col.TryGetValue(n, out i) && f[i] != "") return f[i]; return ""; };
            Game g = new Game { From = Source.Runs, Name = get("gamename game name runname") }; double v; string t = get("time jointime starttime"), area = get("area map location zone"), level = get("level");
            if (t.Length < 8 || !When(get("date joindate") + " " + t.Substring(0, 8), out g.At)) continue;
            g.Len = Seconds(Span(get("runlengthsec runlength seconds lengthsec gametimesec lastgametimesec length gametime lastgametime duration")));
            g.At = g.At.AddSeconds(g.Len);  // BH notes when the game was joined; here a game's time is its end
            if (area != "") g.Area = area; else if (!Num(level, out v)) g.Area = level;
            if (Num(get("xpsec xps xppersec xppersecond"), out v)) g.Xp = v * g.Len;
            else if (Num(get("xpgained xp"), out v)) g.Xp = v > 3.6e9 ? v - 4294967296.0 : v;  // a death: old BHs write the loss without its sign
            if (Num(get("totalkills kills totalkilled"), out v)) g.Kills = v; if (g.Kills == 0) continue;  // a mule or parked game (user): not a run
            if (Num(get("endgamexp currentxp endxp currentcharxp"), out v) && v > 0) { g.Level = Array.FindLastIndex(Next, x => x <= v) + 1; g.Left = g.Level < 99 ? Next[g.Level] - v : 0; if (g.Level >= 99) g.Level = 0; }
            l.Add(g);
        }
        return Sorted(l);
    }
    public static List<Game> Clock(string text) {
        List<Game> l = new List<Game>();
        foreach (string line in text.Split('\n')) {
            string[] p = line.Trim('\r', ' ').Split(','); Game g = new Game { From = Source.Clock };
            if (p.Length == 2 && When(p[0], out g.At) && Num(p[1], out g.Len) && (g.Len = Seconds(g.Len)) > 0) l.Add(g);
        }
        return Sorted(l);
    }

    // games of BH's run files (or of the clock) beside those whose loot was counted. A game that is in both counts once, with its loot:
    // every counted game takes out the one of the others that was going on then, of its own character if that is known
    public static List<Game> Join(List<Game> counted, List<Game> others) {
        List<Game> o = others.OrderBy(r => r.At).ToList(); HashSet<Game> twin = new HashSet<Game>(); HashSet<string> names = new HashSet<string>(o.Select(r => r.Who));  // names: a run file can be called something else than its character
        foreach (Game s in counted.OrderBy(x => x.At)) {
            Game best = null; double near = 30; int lo = 0, hi = o.Count; DateTime from = s.At.AddSeconds(-30), to = s.At.AddHours(12);
            while (lo < hi) { int m = (lo + hi) / 2; if (o[m].At < from) lo = m + 1; else hi = m; }
            for (int i = lo; i < o.Count && o[i].At < to; i++) {
                Game r = o[i]; if (twin.Contains(r) || s.Who != "" && r.Who != "" && s.Who != r.Who && names.Contains(s.Who)) continue;
                double off = s.At < r.At.AddSeconds(-r.Len - 2) ? near : Math.Max(0, (s.At - r.At).TotalSeconds); if (off < near) { near = off; best = r; }
            }
            if (best != null) twin.Add(best);
        }
        return Sorted(counted.Concat(o.Where(r => !twin.Contains(r))));
    }
    public static double? Mean(IEnumerable<Game> l, Func<Game, double?> of) { List<double> v = l.Where(g => g.Counts).Select(of).Where(x => x != null).Select(x => x.Value).ToList(); return v.Count == 0 ? (double?)null : v.Average(); }
    // xp per second over all of them: every second counts the same, so a long game weighs more than a short one
    public static double? Rate(IEnumerable<Game> l) { List<Game> c = l.Where(g => g.Counts && g.Rate != null).ToList(); return c.Count == 0 ? (double?)null : c.Sum(g => g.Xp.Value) / c.Sum(g => g.Basis); }
    public static double? Length(IEnumerable<Game> l) { return Mean(l, g => g.Len > 0 ? g.Len : (double?)null); }
    public static bool Lobby = true;  // games an hour: with the time in the lobby, or as if one game followed the other (user)
    // games an hour, lobby and loading included: from game to game; a gap over 5 minutes is a break (user) and does not count. Whose games are long: over their usual length and 2 minutes
    public static double? PerHour(IEnumerable<Game> l) {
        List<Game> t = l.OrderBy(g => g.At).ToList(); double pause = Math.Max(300, 120 + (Length(t) ?? 0));
        List<double> gap = t.Zip(t.Skip(1), (a, b) => new { All = (b.At - a.At).TotalSeconds, In = b.Len }).Where(s => s.All <= pause && s.All >= SHORT && (Lobby || s.In > 0)).Select(s => Lobby ? s.All : Math.Min(s.All, s.In)).ToList();  // the same games both ways: without the lobby it is never less
        return gap.Count == 0 ? (double?)null : 3600 / gap.Average();
    }
    // games to the next level at the speed of the last 10 games
    public static double? ToLevel(List<Game> newestFirst, Game now = null) {  // now: the game that knows the xp still needed
        double? xp = Mean(newestFirst.Where(g => g.Counts && g.Xp != null).Take(SHOWN), g => g.Xp);
        now = now ?? newestFirst.FirstOrDefault(); return now == null || now.Left <= 0 || xp == null || xp <= 0 ? (double?)null : Math.Ceiling(now.Left / xp.Value);
    }
    public static double Progress(Game g) { double a = Next[g.Level - 1], b = Next[g.Level]; return Math.Max(0, Math.Min(1, 1 - g.Left / (b - a))); }
    // experience at which level i + 1 starts
    public static readonly double[] Next = { 0,500,1500,3750,7875,14175,22680,32886,44396,57715,72144,90180,112725,140906,176132,220165,275207,344008,430010,537513,671891,839864,1049830,1312287,1640359,2050449,2563061,3203826,3902260,4663553,5493363,6397855,7383752,8458379,9629723,10906488,12298162,13815086,15468534,17270791,19235252,21376515,23710491,26254525,29027522,32050088,35344686,38935798,42850109,47116709,51767302,56836449,62361819,68384473,74949165,82104680,89904191,98405658,107672256,117772849,128782495,140783010,153863570,168121381,183662396,200602101,219066380,239192444,261129853,285041630,311105466,339515048,370481492,404234916,441026148,481128591,524840254,572485967,624419793,681027665,742730244,809986056,883294891,963201521,1050299747,1145236814,1248718217,1361512946,1484459201,1618470619,1764543065,1923762030,2097310703,2286478756,2492671933,2717422497,2962400612,3229426756,3520485254,3837739017 };
}

// Games by the clock, for players without such a BH: Windows lists every connection with its program; a game server is on port 4000.
// Nothing of the game itself is read. In two recordings this was BH's own game length + 4 s (loading), median.
class GameClock {
    string now; DateTime since; string last = "";
    // the connections there are, "program:port of mine"; a finished game or null
    public Tuple<DateTime, double> Tick(DateTime t, List<string> on) {
        Tuple<DateTime, double> done = null;
        if (now != null && !on.Contains(now)) { done = Tuple.Create(t, (t - since).TotalSeconds); now = null; }
        if (now == null && on.Count > 0) { now = on.FirstOrDefault(x => x.Split(':')[0] == last) ?? on[0]; last = now.Split(':')[0]; since = t; }  // several boxes: keep to the same one
        return done;
    }
    [DllImport("iphlpapi.dll")] static extern uint GetExtendedTcpTable(byte[] table, ref int size, bool order, int family, int kind, int zero);
    public static List<string> Connections() {
        List<string> o = new List<string>(); int size = 0; GetExtendedTcpTable(null, ref size, false, 2, 5, 0); size += 4096; byte[] b = new byte[size];
        if (GetExtendedTcpTable(b, ref size, false, 2, 5, 0) != 0) return null;
        for (int i = 0, n = BitConverter.ToInt32(b, 0), p = 4; i < n && p + 24 <= b.Length; i++, p += 24) {  // state, my address, my port, other address, other port, program
            if (BitConverter.ToInt32(b, p) != 5 || b[p + 12] == 127 || (b[p + 16] << 8 | b[p + 17]) != 4000) continue;
            int id = BitConverter.ToInt32(b, p + 20); string name;
            try { name = System.Diagnostics.Process.GetProcessById(id).ProcessName.ToLowerInvariant(); } catch (Exception) { continue; }
            if (name.Contains("game") || name.Contains("diablo") || name.Contains("d2")) o.Add(id + ":" + (b[p + 8] << 8 | b[p + 9]));
        }
        return o;
    }
}

// Where things are: the game's folder (for its pictures and BH's settings) and the file with the games
class Finder {
    public readonly string Home; public string Folder;  // Folder: chosen by the player, or null
    public Finder(string home) { Home = home; }
    public string OwnFile { get { return Path.Combine(Home, "chaos_loot.csv"); } }
    public string ClockFile { get { return Path.Combine(Home, "game_clock.csv"); } }
    IEnumerable<string> Folders() {
        List<string> l = new List<string> { Folder, Home, Path.GetDirectoryName(Home.TrimEnd('\\')), Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')) };
        foreach (string k in new[] { @"HKEY_CURRENT_USER\Software\Blizzard Entertainment\Diablo II", @"HKEY_LOCAL_MACHINE\SOFTWARE\Blizzard Entertainment\Diablo II", @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Blizzard Entertainment\Diablo II" })
            try { l.Add(Microsoft.Win32.Registry.GetValue(k, "InstallPath", null) as string); } catch (Exception) { }
        l.Add(@"C:\Program Files (x86)\Diablo II"); l.Add(@"C:\Diablo II");
        return l.Where(x => !string.IsNullOrEmpty(x)).Distinct();
    }
    public string Art() { return Folders().FirstOrDefault(d => { try { return File.Exists(Path.Combine(d, "d2data.mpq")); } catch (Exception) { return false; } }); }
    public static bool IsGame(string d) { try { return !string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "Game.exe")); } catch (Exception) { return false; } }
    public string Game() { return Folders().FirstOrDefault(IsGame); }  // null: the player has to add it
    // the folder with BH.dll, or null: loot is counted only for players who have BH (user). counts = that BH does it by itself
    public string Bh(out bool counts) {
        counts = false;
        foreach (string d in Folders()) try {
            if (!File.Exists(Path.Combine(d, "BH.dll"))) { if (File.Exists(Path.Combine(d, "Game.exe"))) return null; continue; }  // this game has no BH; a BH of another game on this computer does not matter
            string cfg = Path.Combine(d, "BH_settings.cfg");
            counts = File.Exists(cfg) && Regex.IsMatch(ReadShared(cfg), @"^[ \t]*Chaos Loot App[ \t]*:[ \t]*\S", RegexOptions.Multiline | RegexOptions.IgnoreCase); return d;
        } catch (Exception) { }
        return null;
    }
    // the run files of BH, one a character, newest first; off = BH is there but does not save them
    public List<string> RunFiles(out bool off) {
        off = false;
        foreach (string d in Folders()) try {
            if (File.Exists(Path.Combine(d, "Game.exe")) && !File.Exists(Path.Combine(d, "BH.dll"))) break;  // as in Bh: not the games of another BH
            string cfg = Path.Combine(d, "BH_settings.cfg"); if (!File.Exists(cfg)) cfg = Path.Combine(d, "BH.cfg"); if (!File.Exists(cfg)) continue;
            string text = ReadShared(cfg); Match on = Regex.Match(text, @"^[ \t]*Save Run Details[ \t]*:[ \t]*(\w+)", RegexOptions.Multiline | RegexOptions.IgnoreCase), at = Regex.Match(text, @"^[ \t]*Save Run Details Location[ \t]*:[ \t]*([^\r\n]+)", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            if (!on.Success || !on.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase)) { off = true; continue; }
            string p = at.Success ? at.Groups[1].Value.Trim().Trim('"').Replace('/', '\\') : @"data\%CHARNAME%.csv"; bool deep = false;
            string name = Regex.Replace(p.Substring(p.LastIndexOf('\\') + 1), "%[^%]*%", "*"), dir = Path.Combine(d, p.Contains("\\") ? p.Substring(0, p.LastIndexOf('\\')) : "");
            if (dir.Contains("%")) { dir = dir.Substring(0, dir.IndexOf('%')); dir = dir.Substring(0, dir.LastIndexOf('\\')); deep = true; }
            dir = Path.GetFullPath(dir); if (!Directory.Exists(dir)) continue;
            List<string> f = Directory.GetFiles(dir, name, deep ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Where(x => new FileInfo(x).Length > 0).OrderByDescending(File.GetLastWriteTimeUtc).ToList();
            if (f.Count > 0) { off = false; return f; }
        } catch (Exception) { }  // a folder that can not be read: the next one
        return new List<string>();
    }
    public static string ReadShared(string file) {
        using (FileStream f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (StreamReader r = new StreamReader(f, Encoding.UTF8)) return r.ReadToEnd();
    }
    // whole or not at all: a file of the player's choices is never left half written
    public static void Write(string file, IEnumerable<string> lines) {
        string n = file + ".new"; File.WriteAllLines(n, lines); if (File.Exists(file)) File.Replace(n, file, file + ".bak"); else File.Move(n, file);
    }
    // where the files go: beside the program; in a folder Windows protects, such as Program Files, in the player's own one
    public static string HomeFor(string beside, string own) {
        try { string t = Path.Combine(beside, "write.tmp"); File.WriteAllText(t, ""); File.Delete(t); return beside; } catch (Exception) { }
        Directory.CreateDirectory(own); return own;
    }
}
