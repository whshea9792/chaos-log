// "Chaos Log" v1.0-20261226 (user 2026-12-24, native Diablo II looks 2026-12-26). Pages.cs = what is drawn, Tests.cs = the checks, Data.cs = the numbers, Sessions.cs = names for stretches of games, Wire.cs = loot without our BH, Art.cs = the looks, Notes.cs = the words.
// Our BH starts it as ChaosLoot.exe; for other players the same program is ChaosLog.exe. Build: build.cmd (runs --selftest).
// Picture for checking: ChaosLog.exe --test <folder with the data> <png> [game folder] [over=N] [page=N] [river] [plain] [style=D2R]
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
[assembly: System.Reflection.AssemblyTitle("Chaos Log")]
[assembly: System.Reflection.AssemblyProduct("Chaos Log")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.2026.1226")]

struct Cell { public string Text; public Color Ink; public Cell(string t, Color c) { Text = t; Ink = c; } }
class Col { public string Group, Name; public int Wide; public Func<Game, Cell> One; public Func<List<Game>, Cell> Mean, Best; }
class Lane { public string Name; public Func<Game, double?> Of; public Func<List<Game>, double?> Mean; public Func<double?, string> Show; public Color Ink; public double Top; }

partial class Tracker : Form {
    const int W = 660, H = 746, X0 = 24, X1 = W - 24, HEAD = 64, ROW = 21, LANE = 34, BARS = 50, CHART = 178, LIST = 398, FOOT = 620, SIDE = 204, SFOOT = H - 130;
    readonly Finder find; readonly string settings; readonly bool live; bool sick;  // sick: the choices could not be read
    List<Game> games = new List<Game>(); Source source; string file, stamp = "", person = "", mainBox = ""; long newest;  // games: newest first; person: the character that is shown, "" = the one played last, "*" = all; mainBox: the one that counts when several boxes are in a game, "" = found by itself
    bool off, bhCounts, loot; int ask; string bh, game; long since, before; System.Diagnostics.Process counter; long number; string heard = ""; DateTime looked; readonly GameClock clock = new GameClock();  // since: the time of the last reset, before: of the one before it; ask: "reset?" is open, 1 = the first question, 2 = the second, 3 = "delete this game?", 4 = name a session, 5 = "delete this session?", 6 = start: new or an old group; loot: "Count loot" is on
    int page = 0, tour; bool tips = true; DateTime? over, drop; readonly HashSet<long> gone = new HashSet<long>();  // tour: the step of the tour that is shown, 0 = none; tips: it opens with the window; drop: the game that "Delete this game?" is about; gone: the deleted ones (the lines stay in the files, they are BH's)
    Bitmap back; string pressed = "", hot = "";
    Sessions log; Session open, edit; bool fresh; int scroll, more; long mark; List<string> runs = new List<string>(); bool ticks, blocked; readonly List<long[]> silent = new List<long[]>(); string chartOf; bool chart = true; bool? shift = null; bool only, take = true, whoOpen, mainList, rowOpen; int styled; string rowGroup = ""; readonly HashSet<string> opened = new HashSet<string>(); string wide = ""; readonly Dictionary<string, Action> rights = new Dictionary<string, Action>(); TextBox nameBox, groupBox;  // open: the session whose games are shown; edit: the one being named, fresh = not in the list yet; mark: the game ticked last; wide: the line whose games are shown; rights: what a right click does; runs: the files of BH, one a character; ticks: the clock runs, there is nothing better; blocked: one of the files could not be read just now; silent: the times Count loot was off with a BH that counts by itself, from and to, 0 = until now; chart, chartOf: the chart of a group on the session page; whoOpen, rowOpen: the list of characters (mainList: to choose the main one), of what the second line shows, is open; rowGroup: the group the second line of the first page shows, "" = today; opened: the groups that show their sessions; take: a session that is started also gets the games just played without one; only: the first page shows the running session and its group, not all games
    // the group in the dialog: chosen from a list, or typed; old: the group that is being renamed. Dragging a line of the sessions: its key, where it began. zones: which group is where
    string pickGroup = "", oldGroup, dragKey = ""; bool typeGroup, listOpen, dragging; Point dragAt, mouse; readonly List<Tuple<Rectangle, string>> zones = new List<Tuple<Rectangle, string>>();
    readonly Stack<Tuple<string, List<string>, string>> undo = new Stack<Tuple<string, List<string>, string>>();  // what was done, and all as it was before: the sessions, the deleted games, the reset. Until the window closes
    readonly List<Tuple<string, Rectangle, Action>> hits = new List<Tuple<string, Rectangle, Action>>();

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.Style |= 0x20000; return p; } }  // can be minimized from the taskbar
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, IntPtr b);

    public Tracker(string home, bool isLive) {
        find = new Finder(home); live = isLive; log = new Sessions(home); settings = Path.Combine(home, "window.txt");
        file = find.ClockFile; Text = "Chaos Log"; FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None; ClientSize = new Size(W, H); DoubleBuffered = true; StartPosition = FormStartPosition.Manual; BackColor = Color.Black;
        Rectangle s = Screen.PrimaryScreen.WorkingArea; Location = new Point(s.Right - W - 12, Math.Max(s.Top, s.Bottom - H - 12));
        if (!live) return;
        Icon = new Icon(GetType().Assembly.GetManifestResourceStream("app.ico")); Restore(); if (tips && !sick) tour = 1;
        ResizeEnd += delegate { Save(); };
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 1000 }; t.Tick += delegate { if (Read() | Heard()) Invalidate(); }; t.Start();
    }
    public void Dress(string folder) { Art.Load(folder); back = Art.Back(W, H); BackColor = Art.Under; if (live) Cursor = Art.Hand ?? Cursors.Default; }
    static List<long> Ticks(string s) { long v; return s.Split(' ').Where(x => long.TryParse(x, out v)).Select(long.Parse).ToList(); }
    void Restore() {  // "left,top,width,height,on top", then name=value lines; before v1.0 only the first line
        if (!File.Exists(settings)) return; string[] l; try { l = File.ReadAllLines(settings); } catch (Exception) { sick = true; return; }  // can not be read now: never written over
        foreach (string x in l.Skip(1)) {
            int i = x.IndexOf('='); if (i < 0) continue; string q = x.Substring(i + 1); bool on = q == "1";
            switch (x.Substring(0, i)) {
                case "folder": find.Folder = q; break;
                case "river": Game.Whole = !on; break;
                case "lobby": Stats.Lobby = on; break;
                case "person": person = q; break;
                case "main": mainBox = q; break;
                case "since": since = Ticks(q).FirstOrDefault(); break;
                case "before": before = Ticks(q).FirstOrDefault(); break;
                case "loot": loot = on; break;
                case "deleted": gone.UnionWith(Ticks(q)); break;
                case "only": only = on; break;
                case "chart": chart = on; break;
                case "tips": tips = on; break;
                case "row": rowGroup = q; break;
                case "silent": silent.AddRange(q.Split(' ').Select(s => Ticks(s.Replace('-', ' ')).ToArray()).Where(s => s.Length == 2)); break;
                case "style": q = q == "Modern" ? "Night" : q == "Basic" ? "Day" : q; if (Art.Styles.Contains(q)) Art.Style = q; break;
            }
        }
        int[] v = l.Length == 0 ? new int[0] : l[0].Split(',').Select(s => { int n; return int.TryParse(s, out n) ? n : 0; }).ToArray(); if (v.Length < 5) return;
        TopMost = v[4] == 1; if (!Screen.AllScreens.Any(q => q.WorkingArea.IntersectsWith(new Rectangle(v[0] + 40, v[1], W - 80, 30)))) return;  // that screen is gone: the corner
        Rectangle a = Screen.FromPoint(new Point(v[0] + W / 2, v[1] + 20)).WorkingArea; Location = new Point(Math.Min(v[0], Math.Max(a.Left, a.Right - W)), Math.Max(a.Top, Math.Min(v[1], a.Bottom - H)));
    }
    void Save() {
        if (!live || sick) return; Point p = WindowState == FormWindowState.Normal ? Location : RestoreBounds.Location; Func<bool, int> n = x => x ? 1 : 0;
        try {
            Finder.Write(settings, new[] { string.Join(",", p.X, p.Y, W, H, n(TopMost)), "river=" + n(!Game.Whole), "lobby=" + n(Stats.Lobby), "person=" + person, "main=" + mainBox, "since=" + since, "before=" + before, "loot=" + n(loot), "deleted=" + string.Join(" ", gone), "only=" + n(only), "chart=" + n(chart), "tips=" + n(tips), "row=" + rowGroup,
                "silent=" + string.Join(" ", silent.Select(v => v[0] + "-" + v[1])), "style=" + Art.Style, "folder=" + find.Folder });
        } catch (Exception) { }  // the next change writes all of it again
    }

    // ---- the data
    bool Read() {
        try {
            if (live && ticks) {
                List<string> on = GameClock.Connections(); Tuple<DateTime, double> g = on == null ? null : clock.Tick(DateTime.Now, on);
                if (g != null && g.Item2 > 5) File.AppendAllText(find.ClockFile, g.Item1.ToString("yyyy-MM-dd HH:mm:ss", C) + "," + g.Item2.ToString("0", C) + "\r\n");
            }
            if ((DateTime.Now - looked).TotalSeconds > 5) {  // which files: a look every 5 s
                looked = DateTime.Now; off = false; bh = find.Bh(out bhCounts); game = find.Game(); if (bhCounts && Counting) StopCounting();  // not both
                bool own = File.Exists(find.OwnFile) && new FileInfo(find.OwnFile).Length > 0; runs = own && bhCounts ? new List<string>() : find.RunFiles(out off); ticks = runs.Count == 0 && !(own && bhCounts);
                source = own ? Source.Seals : runs.Count > 0 ? Source.Runs : Source.Clock; file = own ? find.OwnFile : runs.Count > 0 ? runs[0] : find.ClockFile;
            }
            bool alone = source == Source.Seals && bhCounts; List<string> all = alone ? new List<string> { file } : new[] { find.OwnFile }.Concat(runs).Concat(new[] { find.ClockFile }).ToList(); string now = string.Join("|", all.Select(f => f + Stamp(f)));
            if (now == stamp) { if (live && log.Settle(games, DateTime.Now)) { log.Save(); return true; } return false; }
            // the best there is for every game: its loot, else BH's own line, else its time. All characters: a session has the games of all
            blocked = false; string own1 = File.Exists(find.OwnFile) ? Finder.ReadShared(find.OwnFile) : ""; if (live && own1 != "" && char.IsDigit(own1[0])) Stats.Title(find.OwnFile); games = Stats.Seals(own1); if (!alone) games = Stats.Join(Stats.Join(games, runs.SelectMany(GamesOf).ToList()), GamesOf(find.ClockFile));
            Hush(); stamp = blocked ? "" : now; long last = games.Where(g => g.From != Source.Clock).Select(g => g.At.Ticks).FirstOrDefault(); if (last != newest) { if (newest != 0 && person != "*") person = ""; newest = last; }  // a new game: its character
            if (live && log.Settle(games, DateTime.Now)) log.Save(); return true;
        } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }  // next second
    }
    void Hush() { foreach (Game g in games) g.Hide = g.From == Source.Seals && silent.Any(v => g.At.Ticks > v[0] && (v[1] == 0 || g.At.Ticks <= v[1])); }
    // Count loot, on and off. It is for the games from now on: what is on the page stays as it is (user)
    bool Looting { get { return Counting || bh != null && bhCounts && silent.All(v => v[1] != 0); } }
    void ToggleLoot() {
        if (Counting) { StopCounting(); return; } if (bh == null) return; if (!bhCounts) { Count(); return; }
        if (Looting) silent.Add(new[] { DateTime.Now.Ticks, 0 }); else foreach (long[] v in silent.Where(v => v[1] == 0)) v[1] = DateTime.Now.Ticks; Save(); Invalidate();
    }
    List<string> State() { return new[] { since + " " + before, string.Join(" ", gone) }.Concat(log.Lines()).ToList(); }
    void Do(string what, Action change) { List<string> was = State(); string line = rowGroup; change(); if (!was.SequenceEqual(State())) undo.Push(Tuple.Create(what, was, line)); log.Save(); Save(); Invalidate(); }
    void Revert() {
        if (undo.Count == 0) return; string line = undo.Peek().Item3; List<string> l = undo.Pop().Item2; int id = open == null ? 0 : open.Id; since = long.Parse(l[0].Split(' ')[0]); before = long.Parse(l[0].Split(' ')[1]); gone.Clear(); foreach (string s in l[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) gone.Add(long.Parse(s));
        log.Put(l.Skip(2)); if (RowGroup == "") rowGroup = line; open = log.All.FirstOrDefault(s => s.Id == id); if (page == -2 && open == null) page = -1; log.Save(); Save(); Invalidate();
    }
    static string Stamp(string f) { FileInfo i = new FileInfo(f); return i.Exists ? i.LastWriteTimeUtc.Ticks + ":" + i.Length : ""; }
    // a run file or the clock's: read again only when it changed
    readonly Dictionary<string, Tuple<string, List<Game>>> known = new Dictionary<string, Tuple<string, List<Game>>>();
    List<Game> GamesOf(string f) {
        string now = Stamp(f); if (now == "") return new List<Game>(); Tuple<string, List<Game>> had; if (known.TryGetValue(f, out had) && had.Item1 == now) return had.Item2;
        string text; try { text = Finder.ReadShared(f); } catch (Exception) { blocked = true; return had == null ? new List<Game>() : had.Item2; }  // next second
        List<Game> l = f == find.ClockFile ? Stats.Clock(text) : Stats.Runs(text); if (f != find.ClockFile) foreach (Game g in l) g.Who = Path.GetFileNameWithoutExtension(f); known[f] = Tuple.Create(now, l); return l;
    }
    List<Game> Pool() { return games.Where(g => !gone.Contains(g.At.Ticks) && (g.From != Source.Runs || g.Chaos)).ToList(); }  // BH's run details also hold games in other places: never shown (user); sessions keep their games after a reset
    bool Only { get { return only && log.Running != null; } }
    List<Game> Mine() { Session r = log.Running; return Pool().Where(q => { Session s = log.Of(q); return s != null && (s == r || r.Group != "" && s.Group == r.Group); }).ToList(); }  // the running session with its whole group
    List<Game> InView() { return ByWho(Only ? Mine() : Listed()); }  // the first page
    // the characters, the one played last first. The first page shows one of them: each has its own level. The clock does not know whose its games are: they count for all
    List<string> Chars() { return Pool().Where(g => g.Who != "").Select(g => g.Who).Distinct().ToList(); }
    string Who() { Game last = Pool().FirstOrDefault(g => g.From != Source.Clock); return last == null || person == "*" ? "" : Chars().Contains(person) ? person : Front(last).Who; }
    // of the boxes that were in the newest game the main one: chosen, else the one with the loot, else the one with the most kills
    Game Front(Game last) { return Pool().Where(g => g.From != Source.Clock && g.Who != "" && g.Name == last.Name && last.At - g.At < TimeSpan.FromMinutes(10)).OrderByDescending(g => mainBox != "" && g.Who == mainBox).ThenByDescending(g => g.From == Source.Seals).ThenByDescending(g => g.Kills ?? 0).FirstOrDefault() ?? last; }
    List<Game> ByWho(List<Game> l) { string w = Who(); return w == "" ? l : l.Where(g => g.Who == w || g.From == Source.Clock).ToList(); }
    static string Names(IEnumerable<Game> l) { return string.Join(", ", l.Select(g => g.Who).Where(w => w != "").Distinct()); }
    List<Game> JustPlayed() { List<Game> l = log.Loose(Listed()).FirstOrDefault(); return l != null && DateTime.Now - l[0].At < TimeSpan.FromTicks(Sessions.BREAK) ? l : new List<Game>(); }  // Start was forgotten: the stretch that is still going on
    void Began() { only = ByWho(Mine()).Count > 0; over = null; Save(); Invalidate(); }  // an old group: its games at once; a new one has none yet
    List<Game> Listed() { return Pool().Where(g => g.At.Ticks > since).ToList(); }
    // ---- loot for a BH that does not count it: Wire.cs, as administrator
    bool Counting { get { try { return counter != null && !counter.HasExited; } catch (Exception) { return counter != null; } } }
    public void Count() {
        if (bh == null || bhCounts || Counting) return; heard = "";
        try {
            counter = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath, "--listen \"" + find.Home.TrimEnd('\\') + "\\.\" " + System.Diagnostics.Process.GetCurrentProcess().Id + " " + (number = DateTime.UtcNow.Ticks)) { UseShellExecute = true, Verb = "runas" }); loot = true;  // the dot: a backslash before the quote would swallow it
            foreach (long[] v in silent.Where(v => v[1] == 0)) v[1] = DateTime.Now.Ticks;
        } catch (Exception) { counter = null; loot = false; }  // the player said no to Windows' question
        Save(); Invalidate();
    }
    void StopCounting() {  // it is the administrator's: it can only be asked to stop
        try { File.WriteAllText(Path.Combine(find.Home, "loot_stop.txt"), number.ToString(C)); } catch (Exception) { return; } counter = null; loot = false; heard = ""; Save(); Invalidate();
    }
    bool Heard() {  // what the counter says; when it ended by itself: why
        if (counter == null) return false; bool ended = !Counting; string s = heard; try { s = Finder.ReadShared(Path.Combine(find.Home, "loot_recorder.txt")); s = s.Length > 9 ? s.Split('\n')[0].Trim().Substring(9) : ""; if (s == "off") s = ""; } catch (Exception) { }
        if (ended) { counter = null; if (!s.StartsWith("fault")) s = ""; } if (s == heard && !ended) return false; heard = s; return true;
    }
    void Again() { looked = DateTime.MinValue; stamp = ""; Read(); Save(); Invalidate(); }

    // ---- the mouse
    Tuple<string, Rectangle, Action> At(Point p) { return hits.LastOrDefault(x => x.Item2.Contains(p)); }
    protected override void OnMouseDown(MouseEventArgs e) {
        if ((whoOpen || rowOpen) && (At(e.Location) == null || e.Button != MouseButtons.Left)) { whoOpen = rowOpen = false; Invalidate(); return; }  // beside the list: it closes
        if (e.Button != MouseButtons.Left) return;
        Tuple<string, Rectangle, Action> h = At(e.Location); if (h != null && h.Item3 != null) { pressed = h.Item1; if (page == -1 && ask == 0 && h.Item1.StartsWith("row") && !h.Item1.StartsWith("rowg")) { dragKey = h.Item1.Substring(3); dragAt = e.Location; } Invalidate(); return; }
        ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);  // anywhere else: move the window
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        string p = pressed, k = dragKey; pressed = dragKey = ""; Invalidate(); if (dragging) { dragging = false; Dropped(k, Zone(e.Location)); return; }
        Tuple<string, Rectangle, Action> h = At(e.Location);
        if (e.Button == MouseButtons.Right && h != null && (h.Item1.StartsWith("game") || h.Item1.StartsWith("tick"))) { drop = new DateTime(long.Parse(h.Item1.Substring(4))); ask = 3; return; }  // right click on a game, in the chart or in a list (user)
        Action other; if (e.Button == MouseButtons.Right && h != null && rights.TryGetValue(h.Item1, out other)) { other(); return; }
        if (e.Button == MouseButtons.Left && p != "" && h != null && h.Item1 == p && h.Item3 != null) h.Item3();
    }
    protected override void OnMouseMove(MouseEventArgs e) {
        if (dragKey != "") { if (Math.Abs(e.X - dragAt.X) + Math.Abs(e.Y - dragAt.Y) > 6) dragging = true; mouse = e.Location; if (dragging) { Invalidate(); return; } }
        Tuple<string, Rectangle, Action> q = At(e.Location); string h = q == null ? "" : q.Item1; if (h == hot) return;
        hot = h; over = h.StartsWith("game") ? new DateTime(long.Parse(h.Substring(4))) : (DateTime?)null; Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e) { hot = ""; over = null; Invalidate(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { if (dragging) { dragging = false; dragKey = ""; } else if (tour > 0) tour = 0; else if (whoOpen || rowOpen) whoOpen = rowOpen = false; else if (ask > 0) CloseAsk(); else page = page == -2 ? -1 : 0; Invalidate(); } }
    protected override void OnMouseWheel(MouseEventArgs e) { if (page < 0 && ask == 0) { scroll = Math.Max(0, Math.Min(scroll + more, scroll - Math.Sign(e.Delta) * (page == -2 ? 5 : 3))); Invalidate(); } }
    void Hit(string name, Rectangle r, Action a) { hits.Add(Tuple.Create(name, r, a)); }
    protected override void OnPaint(PaintEventArgs e) { Draw(e.Graphics); }

    void OpenData() { string f = source == Source.Runs ? runs.FirstOrDefault(x => Path.GetFileNameWithoutExtension(x) == Who()) ?? file : file; if (File.Exists(f)) try { System.Diagnostics.Process.Start("notepad.exe", "\"" + f + "\""); } catch (Exception) { } }
    void PickFolder() {
        using (FolderBrowserDialog d = new FolderBrowserDialog { Description = "Choose your Diablo II folder (the one with Game.exe and BH.dll)", ShowNewFolderButton = false })
        {
            if (game != null) d.SelectedPath = game; if (d.ShowDialog(this) != DialogResult.OK) return;
            if (!Finder.IsGame(d.SelectedPath)) { MessageBox.Show(this, "There is no Game.exe in that folder. Nothing was changed.", "Chaos Log"); return; }
            find.Folder = d.SelectedPath; Dress(find.Art()); Again();
        }
    }
    void PickMain(string s) { mainBox = s; PickWho(""); }
    void PickWho(string s) { if (s == "\n") { mainList = true; Invalidate(); return; } person = s; whoOpen = false; over = null; Save(); Invalidate(); }

    // one window at a time (user): a second start brings the first one to the front, unless BH started it with the game
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr w, int m, IntPtr a, IntPtr b);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int process);
    [DllImport("kernel32.dll")] static extern void GetStartupInfo([Out] byte[] info);
    static readonly int SHOW = RegisterWindowMessage("ChaosLogShow");
    static bool ByGame() { byte[] b = new byte[IntPtr.Size == 8 ? 104 : 68]; GetStartupInfo(b); int i = IntPtr.Size == 8 ? 60 : 44; return (b[i] & 1) != 0 && BitConverter.ToInt16(b, i + 4) == 4; }  // BH asks for a window that does not take the focus
    protected override void WndProc(ref Message m) { if (m.Msg == SHOW && live) { if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal; Activate(); return; } base.WndProc(ref m); }

    [STAThread] static int Main(string[] a) {
        try {
            if (a.Length > 0 && a[0] == "--selftest") { SelfTest(); return 0; }
            if (a.Length == 4 && a[0] == "--fuzz") { for (int i = int.Parse(a[1]); i < int.Parse(a[2]); i++) Fuzz(i, int.Parse(a[3])); return 0; }
            if (a.Length > 1 && a[0] == "--readme") { File.WriteAllText(a[1], Notes.Readme()); return 0; }
            if (a.Length > 2 && a[0] == "--test") return Picture(a);
            if (a.Length == 4 && a[0] == "--listen") return Listener.Run(a[1], int.Parse(a[2]), long.Parse(a[3]));
        } catch (Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(), "chaoslog-test.txt"), e.ToString()); return 1; }
        bool first;
        using (Mutex m = new Mutex(true, "ChaosLogWindow", out first)) {
            if (!first && a.Length == 0) { if (!ByGame()) { AllowSetForegroundWindow(-1); PostMessage((IntPtr)0xFFFF, SHOW, IntPtr.Zero, IntPtr.Zero); } return 0; }  // one window, for all boxes and folders; with any word after the name (a check) a second one
            Application.EnableVisualStyles(); Tracker t = new Tracker(Finder.HomeFor(AppDomain.CurrentDomain.BaseDirectory, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChaosLog")), true); t.Dress(t.find.Art()); t.Read(); if (t.loot) t.Shown += delegate { t.Count(); }; Application.Run(t);
        }
        return 0;
    }
}
