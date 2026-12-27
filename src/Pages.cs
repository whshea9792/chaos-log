// Everything that is drawn: the first page, the sessions, the notes, the questions.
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

partial class Tracker {
    // ---- words
    static readonly CultureInfo C = CultureInfo.InvariantCulture;
    static string Hour(double? v) { return v == null ? "-" : v.Value.ToString("0.0", C); }
    static string Num(double? v) { return v == null ? "-" : v.Value.ToString("#,0", C); }
    static string Short(double? n) { if (n == null) return "-"; double v = n.Value; return Math.Abs(v) >= 1e6 ? (v / 1e6).ToString("0.00", C) + "M" : Math.Abs(v) >= 1e3 ? (v / 1e3).ToString("0", C) + "K" : v.ToString("0", C); }
    static string Clock(double? s) { if (s == null || s <= 0) return "-"; int n = (int)Math.Round(s.Value); return n / 60 + ":" + (n % 60).ToString("00"); }
    static string Pct(double? p) { return p == null ? "-" : p.Value.ToString("0.0", C) + "%"; }
    static Color Faded(Color c) { Color u = Art.Under; return Color.FromArgb((c.R * 55 + u.R * 45) / 100, (c.G * 55 + u.G * 45) / 100, (c.B * 55 + u.B * 45) / 100); }
    static Color Tone(double? v, double good, double fair) { return v == null ? Art.Value : v >= good ? Art.Green : v >= fair ? Art.Yellow : Art.Red; }
    static double? Max(List<Game> l, Func<Game, double?> f) { return l.Where(g => g.Counts).Select(f).Max(); }
    static double? Min(List<Game> l, Func<Game, double?> f) { return l.Where(g => g.Counts).Select(f).Min(); }

    static readonly Color Loot = Color.FromArgb(31, 163, 122), Xp = Color.FromArgb(201, 133, 0), Time = Color.FromArgb(90, 143, 224);  // told apart by colour-blind eyes too (validated)
    Col One(string group, string name, int wide, Func<Game, double?> f, Func<double?, string> show, bool least) {
        return new Col { Group = group, Name = name, Wide = wide, One = g => new Cell(show(f(g)), Art.Value), Mean = l => new Cell(show(Stats.Mean(l, f)), Art.Value), Best = l => new Cell(show(least ? Min(l, f) : Max(l, f)), Art.Value) };
    }
    Source Look(List<Game> all) { return source == Source.Seals && all.Count > 0 && all.All(g => g.From != Source.Seals) ? all.Any(g => g.From == Source.Runs) ? Source.Runs : Source.Clock : source; }  // only games without loot: the columns they always had
    List<Col> Cols(List<Game> all) {
        Source look = Look(all);
        double usual = Math.Round(Stats.Rate(all) ?? 0); Func<double?, Color> speed = v => Tone(v == null ? v : Math.Round(v.Value), usual, usual * .85), loot = v => Tone(v, 90, 75);
        Func<Game, double?> len = g => g.Len > 0 ? g.Len : (double?)null; List<Col> c = new List<Col>();
        if (look == Source.Seals) {
            Func<double, double, string> pair = (a, b) => a.ToString("0") + "/" + b.ToString("0");
            c.Add(new Col { Group = "Loot", Name = "loot", Wide = 66, One = g => new Cell(Pct(g.Pct), loot(g.Pct)), Mean = l => new Cell(Pct(Stats.Mean(l, g => g.Pct)), loot(Stats.Mean(l, g => g.Pct))), Best = l => new Cell(Pct(Max(l, g => g.Pct)), loot(Max(l, g => g.Pct))) });
            c.Add(new Col { Group = "Loot", Name = "dropped", Wide = 66, One = g => g.Pct != null ? new Cell(pair(g.Drops, g.Met), Art.Value) : new Cell(g.Kills != null ? Num(g.Kills) + " kills" : "-", Art.Dim),
                Mean = l => { List<Game> q = l.Where(g => g.Counts && g.Pct != null).ToList(); return new Cell(q.Count == 0 ? "-" : pair(q.Average(g => g.Drops), q.Average(g => g.Met)), Art.Value); },
                Best = l => { Game g = l.Where(x => x.Counts && x.Pct != null).OrderByDescending(x => x.Pct).FirstOrDefault(); return new Cell(g == null ? "-" : pair(g.Drops, g.Met), Art.Value); } });
        }
        if (look == Source.Runs) { c.Add(One("Kills", "total", 66, g => g.Kills, Num, false)); }
        if (look != Source.Clock) {
            c.Add(new Col { Group = "XP", Name = "per sec", Wide = 66, One = g => new Cell(Num(g.Rate), speed(g.Rate)), Mean = l => new Cell(Num(Stats.Rate(l)), speed(Stats.Rate(l))), Best = l => new Cell(Num(Max(l, g => g.Rate)), speed(Max(l, g => g.Rate))) });
            c.Add(One("XP", "per game", 66, g => g.Xp, Short, false));
        }
        if (look == Source.Seals) c.Add(One("Time", "R + Chaos", 70, g => g.Secs > 0 ? g.Secs : (double?)null, Clock, true));
        c.Add(One("Time", "length", 54, len, Clock, true));
        c.Add(new Col { Group = "Time", Name = "per hour", Wide = 62, One = g => new Cell("", Art.Value), Mean = l => new Cell(Hour(Stats.PerHour(l)), Art.Value), Best = l => new Cell("", Art.Value) });
        return c;
    }
    List<Lane> Lanes(List<Game> all) {
        Source look = Look(all);
        List<Lane> l = new List<Lane>();
        if (look == Source.Seals) l.Add(new Lane { Name = "Loot", Of = g => g.Pct, Mean = q => Stats.Mean(q, g => g.Pct), Show = Pct, Ink = Loot, Top = 100 });
        if (look == Source.Runs) l.Add(new Lane { Name = "Kills", Of = g => g.Kills, Mean = q => Stats.Mean(q, g => g.Kills), Show = Num, Ink = Loot });
        if (look != Source.Clock) l.Add(new Lane { Name = "XP per sec", Of = g => g.Rate, Mean = Stats.Rate, Show = Num, Ink = Xp });
        l.Add(new Lane { Name = "Game length", Of = g => g.Len, Mean = Stats.Length, Show = Clock, Ink = Time });
        return l;
    }

    void DrawWho(Graphics g) {  // the characters, the one played last first. ponytail: 17 at most, they fill the window. Under them the way to the main one
        if (mainList) {
            List<Tuple<string, string, string>> m = new List<Tuple<string, string, string>> { Tuple.Create("", "Automatic", "the one that fights most") }; m.AddRange(new[] { mainBox }.Concat(Chars()).Concat(Listener.Names(find.Home)).Where(c => c != "").Distinct().Take(17).Select(c => Tuple.Create(c, c, "")));
            Pull(g, "main ", HEAD + 28, m, mainBox, PickMain); return;
        }
        List<Game> pool = Pool(); List<Tuple<string, string, string>> l = Chars().Take(17).Select(c => { List<Game> of = pool.Where(q => q.Who == c).ToList(); int lv = of.Select(q => q.Level).FirstOrDefault(v => v > 0); return Tuple.Create(c, c, (lv > 0 ? "level " + lv + ", " : "") + Many(of.Count(q => q.Counts), "game")); }).ToList();
        l.Add(Tuple.Create("*", "All characters", Many(pool.Count(q => q.Counts), "game"))); l.Add(Tuple.Create("\n", "Main character", mainBox == "" ? "automatic" : Art.Small.Cut(mainBox, 150))); Pull(g, "who ", HEAD + 28, l, Who() == "" ? "*" : Who(), PickWho);
    }
    void Pull(Graphics g, string kind, int top, List<Tuple<string, string, string>> l, string now, Action<string> pick) {  // l: key, name, note
        Rectangle r = new Rectangle(X0 + 4, top, 300, l.Count * 26 + 2); hits.Clear(); Fill(g, Art.Gold, r.X, r.Y, r.Width, r.Height); int y = r.Y + 1;
        foreach (var t in l) { string mine = t.Item1, id = kind + mine; Fill(g, Art.Under, r.X + 1, y, r.Width - 2, 26); if (hot == id) Fill(g, Art.Pick2, r.X + 1, y, r.Width - 2, 26); Art.Text.Draw(g, Art.Text.Cut(t.Item2, r.Width - 30 - Art.Small.Width(t.Item3)), r.X + 9, y + 5, hot == id ? Art.Hot : mine == now ? Art.Green : Art.Pale); Far(g, Art.Small, t.Item3, r.Right - 9, y + 6, Art.Dim); Hit(id, new Rectangle(r.X, y, r.Width, 26), () => pick(mine)); y += 26; }
    }
    // the second line of the first page: today, or a group of sessions, all its games of the character that is shown (also those before a reset, as on the session page)
    string RowGroup { get { return log.Groups.Contains(rowGroup) ? rowGroup : ""; } }
    List<Game> InGroup(string k) { return ByWho(Pool()).Where(q => { Session s = log.Of(q); return s != null && s.Group == k; }).ToList(); }
    void DrawRow(Graphics g) {
        List<Tuple<string, string, string>> l = new List<Tuple<string, string, string>> { Tuple.Create("", "Today", "") }; l.AddRange(log.Groups.Take(18).Select(k => Tuple.Create(k, k, Many(InGroup(k).Count(q => q.Counts), "game"))));
        Pull(g, "line ", HEAD + 38 + 51, l, RowGroup, k => { rowGroup = k; rowOpen = false; over = null; Save(); Invalidate(); });
    }

    // ---- the window
    static void Far(Graphics g, D2Font f, string s, int x, int y, Color c) { f.Draw(g, s, x - f.Width(s), y, c); }
    static void Mid(Graphics g, D2Font f, string s, int x, int y, Color c) { f.Draw(g, s, x - f.Width(s) / 2, y, c); }
    static void Fill(Graphics g, Color c, float x, float y, float w, float h) { using (Brush b = new SolidBrush(c)) g.FillRectangle(b, x, y, w, h); }
    void PushButton(Graphics g, string text, int x, int y, Action a, bool here = false, int size = 0, string id = null) {  // a null: grey, nothing to do now; here: the page or the look that is open, pressed in; size 1: large, its words on two lines; more: small and so wide
        bool large = size == 1; id = id ?? text;
        Rectangle r = large ? new Rectangle(x, y, SIDE, 64) : size > 1 ? new Rectangle(x, y, size, 26) : new Rectangle(x, y, 128, 35); bool down = here || pressed == id && hot == id;
        Art.Button(g, r, down, a != null && hot == id, here); int tx = r.X + r.Width / 2 - (down ? 1 : 0), ty = y + (large ? Art.Native ? 7 : 12 : size > 1 ? 5 : 9) + (down ? 1 : 0); D2Font f = large ? Art.Big : size > 1 ? Art.Small : Art.Text;
        Action<int, int, Color> put = (px, py, c) => { if (!large) Mid(g, f, text, px, py, c); else { string[] two = text.Split(new[] { ' ' }, 2); Mid(g, f, two[0], px, py, c); Mid(g, f, two[1], px, py + (Art.Native ? 18 : 20), c); } };
        if (Art.Native) foreach (Point p in new[] { new Point(-1, 0), new Point(1, 0), new Point(0, -1), new Point(0, 1), new Point(1, 1), new Point(-1, 1), new Point(1, 2) }) put(tx + p.X, ty + p.Y, Color.FromArgb(12, 10, 8));  // light letters with a dark edge: the game's own carved ones were hard to read (user)
        put(tx, ty, a == null ? Art.Off : hot == id && !here ? Art.Hot : here ? Art.Here : Art.Push); Hit(id, r, a);
    }
    int CheckBox(Graphics g, string text, int x, int y, bool on, Action a) {
        int w = Art.Text.Width(text) + Art.Box + 1; Art.Tick(g, x, y, on); Art.Text.Draw(g, text, x + Art.Box, y, hot == text ? Art.Hot : on ? Art.Green : Art.Dim); Hit(text, new Rectangle(x, y, w, 17), a); return x + w + 18;
    }

    public void Draw(Graphics g) {
        hits.Clear(); rights.Clear(); g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImageUnscaled(back, 0, 0);
        if (Art.TitleAt.X < 0) Art.Title.Draw(g, "Chaos Log", -Art.TitleAt.X, Art.TitleAt.Y, Art.Gold); else Mid(g, Art.Title, "Chaos Log", Art.TitleAt.X, Art.TitleAt.Y, Art.Gold);
        int z = Art.Sq; Func<int, Rectangle> top = n => new Rectangle(Art.CloseAt.X + 16 - z / 2 - n * (z + 3), Art.CloseAt.Y + 16 - z / 2, z, z);  // the square buttons at the top right, the first in the corner
        if (page == 0) styled = DrawStyles(g);
        else if (page < 0) {  // the session pages: back, in the middle below (user)
            int bw = Art.BackWide; Rectangle k = new Rectangle((W - bw) / 2, SFOOT + 3, bw, z); Art.Back(g, k, pressed == "Back", hot == "Back"); Hit("Back", k, () => { page = page == -2 ? -1 : 0; scroll = 0; Invalidate(); });
        }
        if (page == 0) { Rectangle x = top(0); Art.Cross(g, x, pressed == "close", hot == "close"); Hit("close", x, Close); }  // on the first page only (user)
        if (page == 0) { Rectangle q = top(1); Art.Ask(g, q, pressed == "?", hot == "?"); Hit("?", q, () => { page = 1; Invalidate(); }); q = top(2); Art.Tips(g, q, pressed == "Tips", hot == "Tips"); Hit("Tips", q, () => { tour = 1; Invalidate(); }); }  // on the first page only (user)
        if (page > 0) {  // what "?" holds (user): the readme, the release notes, the change log
            int bx = top(0).Right, by = Art.TitleAt.X < 0 ? top(0).Y + z / 2 - 13 : Art.NoteAt.Y - 5; Action<string, int, int, bool> tab = (s, wide, to, here) => { bx -= wide; PushButton(g, s, bx, by, () => { page = to; Invalidate(); }, here, wide); bx -= 3; };
            tab("Change log", 92, Notes.HELP + 2, page == Notes.HELP + 2); tab("Release notes", 104, Notes.HELP + 1, page == Notes.HELP + 1); tab("Readme", 72, 1, page <= Notes.HELP);
        }
        if (page > 0) DrawNotes(g); else if (page == -1) DrawSessions(g); else if (page == -2) DrawGames(g); else DrawLog(g);
        if (whoOpen && page == 0) DrawWho(g); if (rowOpen && page == 0) DrawRow(g); if (ask == 4) DrawName(g); else if (ask == 6) DrawStart(g); else if (ask > 0) DrawAsk(g); else if (tour > 0 && page == 0) DrawTour(g);
    }
    void DrawTour(Graphics g) {  // step by step: what it is about stays light, the rest goes dark
        Func<string, bool> session = x => x.Contains("ession") || x.StartsWith("word "); List<Rectangle> light = tour == 2 ? new List<Rectangle> { new Rectangle(X0 - 4, HEAD - 2, X1 - X0 + 8, 172) } : tour == 3 ? new List<Rectangle> { new Rectangle(X0 - 4, 238, X1 - X0 + 8, 376) }
            : hits.Where(h => tour == 1 ? h.Item1.StartsWith("style ") || h.Item1 == "Tips" || h.Item1 == "?" : h.Item2.Y > FOOT - 12 && h.Item2.Bottom <= H && !h.Item1.StartsWith("game") && session(h.Item1) == (tour == 4)).Select(h => Rectangle.Inflate(h.Item2, 3, 3)).ToList();
        using (Region dark = new Region(new Rectangle(0, 0, W, H))) using (Brush b = new SolidBrush(Color.FromArgb(185, 0, 0, 0))) { foreach (Rectangle q in light) dark.Exclude(q); g.FillRegion(b, dark); }
        string[][] items = Notes.Tour[tour - 1].Value.Where(q => q[0] != "XP/s" || hits.Any(h => h.Item1.StartsWith(q[0]))).ToArray();  // a switch that not everybody has
        hits.Clear(); rights.Clear(); const int WIDE = 500, LINE = 18; int col = items.Max(q => Art.Text.Width(q[0])) + 16, room = WIDE - 40;
        List<List<string>> text = items.Select(q => Notes.Wrap(q[1], t => Art.Text.Width(t) <= room - (q[0] == "" ? 0 : col))).ToList(); int high = 50 + text.Sum(l => l.Count * LINE + 6) + 44, bx = (W - WIDE) / 2, y = light.Min(q => q.Top) > high + 20 ? light.Min(q => q.Top) - high - 14 : light.Max(q => q.Bottom) + 14;
        Fill(g, Art.Under, bx, y, WIDE, high); using (Pen p = new Pen(Art.Gold)) { g.DrawRectangle(p, bx, y, WIDE, high); if (Art.Style == "LoD" || Art.Style == "D2R") g.DrawRectangle(p, bx + 3, y + 3, WIDE - 6, high - 6); }
        Art.Head.Draw(g, Notes.Tour[tour - 1].Key, bx + 20, y + 18, Art.Gold); Far(g, Art.Small, tour + " / " + Notes.Tour.Length, bx + WIDE - 20, y + 18, Art.Dim); int ty = y + 46;
        List<string> said = D2Font.Said; D2Font.Said = null; for (int i = 0; i < items.Length; i++) { Art.Text.Draw(g, items[i][0], bx + 20, ty, Art.Green); foreach (string l in text[i]) { Art.Text.Draw(g, l, bx + 20 + (items[i][0] == "" ? 0 : col), ty, Art.Pale); ty += LINE; } ty += 6; }
        D2Font.Said = said; if (said != null) foreach (string[] q in items) said.AddRange(q);  // each style breaks the lines at another word
        int by = y + high - 38; bool last = tour == Notes.Tour.Length; CheckBox(g, "Do not show again", bx + 20, by + 5, !tips, () => { tips = !tips; Save(); Invalidate(); });
        if (!last) PushButton(g, "Skip", bx + WIDE - 212, by, () => { tour = 0; Invalidate(); }, false, 60); PushButton(g, "Back", bx + WIDE - 148, by, tour == 1 ? (Action)null : () => { tour--; Invalidate(); }, false, 60); PushButton(g, last ? "Done" : "Next", bx + WIDE - 84, by, () => { tour = last ? 0 : tour + 1; Invalidate(); }, false, 64);
    }
    int DrawStyles(Graphics g) {  // the four looks as buttons of the look in use, that one pressed in; where they end
        int x = Art.TabAt.X >= 0 ? Art.TabAt.X - 8 : -Art.TitleAt.X + Art.Title.Width("Chaos Log") + 20;
        foreach (string s in Art.Styles) { string mine = s; PushButton(g, s, x, Art.TabAt.Y - 4, () => Restyle(mine), s == Art.Style, 49, "style " + s); x += 51; }
        return x;
    }
    void Restyle(string s) { Art.Style = s; Dress(find.Art()); Save(); Invalidate(); }
    void DrawNotes(Graphics g) {
        Art.Head.Draw(g, Notes.Pages[page - 1].Key, Art.NoteAt.X, Art.NoteAt.Y, Art.Gold); int y = HEAD + 10;
        string[] all = Notes.Pages[page - 1].Value;
        Func<string, bool, int> put = (p, draw) => {  // one paragraph; its height
            bool title = p.StartsWith("# "), dot = p.StartsWith("* "); string s = title || dot ? p.Substring(2) : p; int left = X0 + (dot ? 18 : 4), h = title ? 5 : 0; D2Font f = title ? Art.Head : Art.Text;
            if (draw && dot) Fill(g, Art.Gold, X0 + 7, y + 6, 4, 4);
            foreach (string l in Notes.Wrap(s, t => f.Width(t) <= X1 - 6 - left)) { if (draw) f.Draw(g, l, left, y + h, title ? Art.Gold : Art.Pale); h += title ? 20 : 17; }
            return h + (title ? 1 : 4);
        };
        foreach (string p in all) y += put(p, true);
        Foot = y; Action<string, int, int> push = (s, col, to) => PushButton(g, s, W / 2 - 195 + col * 131, H - 64, () => { page = to; Invalidate(); });
        if (page > Notes.HELP) { push("Home", 1, 0); push("How to use", 2, 2); return; }
        Mid(g, Art.Text, page + " / " + Notes.HELP, W / 2, H - 86, Art.Gold); if (page > 1) push("Previous page", 0, page - 1); push("Home", 1, 0); if (page < Notes.HELP) push("Next page", 2, page + 1);
    }
    public int Foot;  // where the notes ended (the test looks at it)

    int askWide;  // the widest line of the question, for the test
    void DrawAsk(Graphics g) {  // over everything: only its own two buttons work
        Game asked = ask == 3 ? games.FirstOrDefault(q => q.At == drop) : null; if (ask == 3 && asked == null) { ask = 0; return; }  // it left the file meanwhile
        hits.Clear(); Fill(g, Color.FromArgb(170, 0, 0, 0), 0, 0, W, H); Rectangle r = new Rectangle(W / 2 - 170, 250, 340, 150); Fill(g, Art.Under, r.X, r.Y, r.Width, r.Height); using (Pen p = new Pen(Art.Gold)) { g.DrawRectangle(p, r); if (Art.Style == "LoD" || Art.Style == "D2R") g.DrawRectangle(p, r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6); }
        int n = Listed().Count; string[] say = ask == 1 ? new[] { "Reset all data?", "The window starts from zero.", "Files stay. Undo works until your next game." } : ask == 3 ? new[] { "Delete this game?", Art.Text.Cut(Tell(asked), 326), "It no longer counts in your averages." } : ask == 5 ? new[] { "Delete this session?", Art.Text.Cut(open.Name, 326), "Its games stay. Only the name goes." } : new[] { "Are you sure?", n + (n == 1 ? " game leaves" : " games leave") + " the window.", "Sessions keep their games." };
        askWide = say.Skip(1).Max(x => Art.Text.Width(x)); Mid(g, Art.Head, say[0], W / 2, r.Y + 18, Art.Gold); Mid(g, Art.Text, say[1], W / 2, r.Y + 44, Art.Pale); Mid(g, Art.Text, say[2], W / 2, r.Y + 64, Art.Pale);
        Action no = CloseAsk, yes = () => { ask = 0; Do("reset: " + Many(Listed().Count, "game") + " left the window", () => { before = since; since = DateTime.Now.Ticks; }); }; int left = W / 2 - 134, right = W / 2 + 6;
        if (ask == 1) { PushButton(g, "Reset", left, r.Y + 98, () => { ask = 2; Invalidate(); }); PushButton(g, "Cancel", right, r.Y + 98, no); }
        else if (ask == 5) { PushButton(g, "Delete", right, r.Y + 98, () => { page = -1; scroll = 0; no(); Do("deleted the session " + open.Name + ", its games stay", () => log.Remove(open)); }); PushButton(g, "Keep", left, r.Y + 98, no); }
        else if (ask == 3) { PushButton(g, "Delete", right, r.Y + 98, () => { over = null; no(); Do("deleted the game " + Tell(asked), () => gone.Add(drop.Value.Ticks)); }); PushButton(g, "Keep", left, r.Y + 98, no); }
        else { PushButton(g, "Keep my data", left, r.Y + 98, no); PushButton(g, "Yes, reset", right, r.Y + 98, yes); }  // the other way round: a double click on Reset keeps the data
    }

    static int[] Ends(List<Col> cols) { int[] end = new int[cols.Count]; for (int i = cols.Count - 1, e = X1 - 6; i >= 0; e -= cols[i].Wide, i--) end[i] = e; return end; }
    static List<int> Heads(Graphics g, List<Col> cols, int[] end, int y) {
        Dictionary<string, Color> ink = new Dictionary<string, Color> { { "Loot", Loot }, { "Kills", Loot }, { "XP", Xp }, { "Time", Time } }; List<int> bars = new List<int>();
        for (int i = 0; i < cols.Count; ) {
            int k = i; while (k + 1 < cols.Count && cols[k + 1].Group == cols[i].Group) k++;
            int l = end[i] - cols[i].Wide + 8, r = end[k]; Mid(g, Art.Head, cols[i].Group, (l + r) / 2, y, Art.Pale); Fill(g, ink[cols[i].Group], l, y + 17, r - l, 2); if (i > 0) bars.Add(l - 5); i = k + 1;
        }
        for (int i = 0; i < cols.Count; i++) Far(g, Art.Small, cols[i].Name, end[i], y + 21, Art.Dim);
        return bars;
    }
    // ---- sessions
    void CloseAsk() { ask = 0; oldGroup = null; if (nameBox != null) { nameBox.Visible = groupBox.Visible = false; if (live) Focus(); } Invalidate(); }
    void Rename(Session s, bool isNew) {
        edit = s; fresh = isNew; ask = 4; listOpen = false; pickGroup = s.Group; typeGroup = oldGroup == null && log.Groups.Count == 0;
        if (nameBox == null) foreach (int k in new[] { 0, 1 }) {
            TextBox t = new TextBox { BorderStyle = BorderStyle.FixedSingle, MaxLength = 24, Font = new Font("Segoe UI", 15, GraphicsUnit.Pixel), Bounds = new Rectangle(W / 2 - 80, 268 + k * 34, 226, 26), Visible = false };
            t.KeyDown += (o, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Named(); } else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; CloseAsk(); } }; Controls.Add(t); if (k == 0) nameBox = t; else groupBox = t;
        }
        foreach (TextBox t in new[] { nameBox, groupBox }) { t.BackColor = Art.Under; t.ForeColor = Art.Pale; } nameBox.Visible = true; groupBox.Visible = typeGroup; nameBox.Text = s.Name; groupBox.Text = s.Group; if (live) { nameBox.Focus(); nameBox.SelectAll(); } Invalidate();
    }
    void Named() {
        string n = Sessions.Clean(nameBox.Text), k = typeGroup ? Sessions.Clean(groupBox.Text) : pickGroup, was = oldGroup; Session s = edit; bool isNew = fresh; if (typeGroup) k = log.Groups.FirstOrDefault(x => x.Equals(k, StringComparison.OrdinalIgnoreCase)) ?? k;  // "night" is "Night"
        List<Game> just = isNew && s.End == 0 && take ? JustPlayed() : new List<Game>(), stretch = isNew && s.End != 0 ? log.Loose(Listed()).FirstOrDefault(x => x.Last().At.Ticks == s.Start) : null; CloseAsk();
        if (was != null) {
            if (n == "" || n == was) return; if (was == "") { if (!log.Groups.Any(x => x.Equals(n, StringComparison.OrdinalIgnoreCase))) Do("made the group " + n, () => log.Made.Add(n)); return; }
            n = log.Groups.FirstOrDefault(x => x != was && x.Equals(n, StringComparison.OrdinalIgnoreCase)) ?? n; string line = rowGroup; if (chartOf == was) chartOf = n; if (opened.Remove(was)) opened.Add(n); Do("renamed the group " + was + " to " + n, () => { log.Regroup(was, n); if (line == was) rowGroup = n; }); return;
        }
        if (n == "") n = Sessions.Suggest(s.Start == 0 ? DateTime.Now : new DateTime(s.Start));
        Do(isNew ? (s.End == 0 ? "started " : "made the session ") + n + (k == "" ? "" : " in " + k) + With(just) : string.Join(", ", new[] { n != s.Name ? "renamed " + s.Name + " to " + n : "", k != s.Group ? "moved " + n + " from " + Group(s.Group) + " to " + Group(k) : "" }.Where(x => x != "")), () => { s.Name = n; s.Group = k; if (!isNew) return; if (s.End == 0) { s.Start = DateTime.Now.Ticks; if (log.Running != null) log.Running.End = s.Start - 1; } log.Make(s, stretch ?? just, games); }); if (isNew && s.End == 0) Began();
    }
    // one click starts: a new session is named after the day, the name can wait (user)
    void DrawStart(Graphics g) {
        List<string> old = log.Groups.Take(12).ToList(); List<Game> pool = Pool(); List<Game> just = JustPlayed(); int h = 134 + (just.Count > 0 ? 30 : 0) + (old.Count > 0 ? 28 : 0) + (old.Count + 1) * 38;  // ponytail: the 12 groups played last; more would need the wheel here
        hits.Clear(); Fill(g, Color.FromArgb(170, 0, 0, 0), 0, 0, W, H); Rectangle r = new Rectangle(W / 2 - 190, (H - h) / 2, 380, h); Fill(g, Art.Under, r.X, r.Y, r.Width, r.Height); using (Pen p = new Pen(Art.Gold)) g.DrawRectangle(p, r);
        Mid(g, Art.Head, log.Running == null ? "Start session" : "Change session", W / 2, r.Y + 14, Art.Gold); int y = r.Y + 40;
        Action<string, string, string, Color, Action> row = (id, name, note, c, a) => {
            if (hot == id) Fill(g, Art.Pick2, r.X + 1, y, r.Width - 2, 38); Art.Text.Draw(g, Art.Text.Cut(name, r.Width - 36), r.X + 18, y + 3, hot == id ? Art.Hot : c); Art.Small.Draw(g, note, r.X + 18, y + 20, Art.Dim); Fill(g, Art.Line, r.X + 1, y + 37, r.Width - 2, 1); Hit(id, new Rectangle(r.X, y, r.Width, 38), a); y += 38; };
        Action<string> begin = k => { CloseAsk(); Do("started " + (k == "" ? log.Fresh(DateTime.Now) : "playing in " + k) + With(take ? just : new List<Game>()), () => { Session s = log.Begin(k, games, DateTime.Now); if (take) foreach (Game q in just) log.Hand[q.At.Ticks] = s.Id; }); Began(); };
        if (just.Count > 0) { CheckBox(g, "Include the " + Many(just.Count, "game") + " just played", r.X + 18, y + 4, take, () => { take = !take; Invalidate(); }); y += 30; }
        row("start new", "New session", "Named " + log.Fresh(DateTime.Now) + ". You can rename it later.", Art.Pale, () => begin(""));
        if (old.Count > 0) { Art.Small.Draw(g, "Or play on in a group:", r.X + 18, y + 8, Art.Dim); y += 28; }
        foreach (string k in old) { string mine = k; List<Game> l = pool.Where(q => { Session s = log.Of(q); return s != null && s.Group == mine; }).ToList(); row("start in " + k, k, Many(log.All.Count(s => s.Group == mine), "session") + ", " + Many(l.Count, "game") + (l.Count > 0 ? ", last " + l[0].At.ToString("MM-dd HH:mm", C) : ""), k == old[0] ? Art.Green : Art.Pale, () => begin(mine)); }
        Word(g, "New group...", r.X + 18, r.Bottom - 38, Art.Gold, () => { CloseAsk(); Rename(new Session { Name = log.Fresh(DateTime.Now) }, true); typeGroup = groupBox.Visible = true; if (live) groupBox.Focus(); Invalidate(); }); PushButton(g, "Cancel", r.Right - 140, r.Bottom - 46, CloseAsk);
    }
    void DrawName(Graphics g) {
        hits.Clear(); Fill(g, Color.FromArgb(170, 0, 0, 0), 0, 0, W, H); Rectangle r = new Rectangle(W / 2 - 170, 222, 340, 232); Fill(g, Art.Under, r.X, r.Y, r.Width, r.Height); using (Pen p = new Pen(Art.Gold)) g.DrawRectangle(p, r);
        Mid(g, Art.Head, oldGroup == "" ? "New session group" : oldGroup != null ? "Name of the group" : !fresh ? "Name and group" : edit.End == 0 ? "Start a session" : "New session", W / 2, r.Y + 16, Art.Gold); Art.Text.Draw(g, "Name", r.X + 24, 273, Art.Pale);
        List<string> old = log.Groups; Rectangle f = new Rectangle(W / 2 - 80, 302, 226, 26);
        if (oldGroup == null) {
            Art.Text.Draw(g, "Group", r.X + 24, 307, Art.Pale); if (typeGroup) Art.Small.Draw(g, "Optional, such as Night or Casual MF", r.X + 24, 340, Art.Dim);
            else { Fill(g, Art.Line, f.X, f.Y, f.Width, f.Height); Fill(g, Art.Under, f.X + 1, f.Y + 1, f.Width - 2, f.Height - 2); Art.Text.Draw(g, pickGroup == "" ? "No group" : Art.Text.Cut(pickGroup, f.Width - 34), f.X + 7, f.Y + 5, hot == "pick" ? Art.Hot : Art.Pale); Art.Arrow(g, f.Right - 18, f.Y + 9, true, hot == "pick" ? Art.Hot : Art.Gold); Hit("pick", f, () => { listOpen = !listOpen; Invalidate(); }); }
        }
        if (!fresh && oldGroup == null) { Session s = edit; Word(g, "Choose games", r.X + 24, 366, Art.Gold, () => { CloseAsk(); open = s; page = -2; mark = 0; scroll = Math.Max(0, Pool().FindIndex(q => log.Of(q) == s) - 2); }); Word(g, "Delete session", r.Right - 24 - Art.Small.Width("Delete session"), 366, Art.Red, () => { CloseAsk(); open = s; ask = 5; }); }
        if (!string.IsNullOrEmpty(oldGroup)) { string k = oldGroup; Word(g, "Delete group, keep its sessions", r.Right - 24 - Art.Small.Width("Delete group, keep its sessions"), 366, Art.Red, () => { CloseAsk(); Do("deleted the group " + k + ", its sessions stay", () => log.Regroup(k, "")); }); }
        PushButton(g, fresh && edit.End == 0 ? "Start" : "Save", W / 2 - 134, r.Y + 176, Named); PushButton(g, "Cancel", W / 2 + 6, r.Y + 176, CloseAsk);
        if (listOpen) {  // over the buttons. ponytail: 16 groups at most, the newest; more would need a wheel here
            List<string> all = new[] { "" }.Concat(old.Take(16)).Concat(new[] { "\n" }).ToList(); int y = f.Bottom - 1; Fill(g, Art.Gold, f.X, y, f.Width, all.Count * 24 + 2); hits.RemoveAll(h => h.Item2.IntersectsWith(new Rectangle(f.X, y + 1, f.Width, all.Count * 24)) && h.Item1 != "pick"); y++;
            foreach (string s in all) { string mine = s, id = "pick " + s; Fill(g, Art.Under, f.X + 1, y, f.Width - 2, 24); if (hot == id) Fill(g, Art.Pick2, f.X + 1, y, f.Width - 2, 24); Art.Text.Draw(g, s == "" ? "No group" : s == "\n" ? "New group..." : Art.Text.Cut(s, f.Width - 16), f.X + 7, y + 4, s == "\n" ? Art.Green : s == pickGroup ? Art.Gold : Art.Pale);
                Hit(id, new Rectangle(f.X, y, f.Width, 24), () => { listOpen = false; if (mine == "\n") { typeGroup = true; groupBox.Text = ""; groupBox.Visible = true; if (live) groupBox.Focus(); } else pickGroup = mine; Invalidate(); }); y += 24; }
        }
    }
    void Word(Graphics g, string s, int x, int y, Color c, Action a) { int w = Art.Small.Width(s); Art.Small.Draw(g, s, x, y, hot == "word " + s ? Art.Hot : c); Hit("word " + s, new Rectangle(x - 5, y - 4, w + 10, 23), a); }  // not the bare text: a session may be called "game 1"
    static string Many(int n, string s) { return n + " " + s + (n == 1 ? "" : "s"); }
    static string When(List<Game> l) { return l.Count == 0 ? "no games yet" : l.Min(q => q.At).ToString("MM-dd HH:mm", C) + ", " + Many(l.Count, "game"); }
    static string Group(string s) { return s == "" ? "no group" : s; }
    static string With(List<Game> l) { return l.Count == 0 ? "" : ", with the " + Many(l.Count, "game") + " just played"; }
    void Dropped(string key, string group) {
        if (group == null) return; string to = Group(group);
        if (key[0] == 's') { Session s = log.All.FirstOrDefault(x => "s" + x.Id == key); if (s != null) Do("moved " + s.Name + " from " + Group(s.Group) + " to " + to, () => s.Group = group); return; }
        List<Game> l = log.Loose(Listed()).FirstOrDefault(x => "l" + x.Last().At.Ticks == key); if (l == null) return;  // games without a session: they become one
        string n = Sessions.Suggest(l.Last().At); Do("moved " + n + " (" + Many(l.Count, "game") + ") to " + to, () => log.Make(new Session { Start = l.Last().At.Ticks, End = l[0].At.Ticks, Name = n, Group = group }, l, games));
    }
    string Zone(Point p) { Tuple<Rectangle, string> z = zones.FirstOrDefault(x => x.Item1.Contains(p)); return z == null ? null : z.Item2; }
    class Row { public int Kind; public string Key = "", Name, Note = "", Group; public List<Game> Games; public Action Right; }  // kind: 0 a heading, 1 a group, 2 a session, 3 games without one, 4 a game of the line above, 5 the button for a new group. Group null = nothing can be dropped here
    void DrawSessions(Graphics g) {  // left click shows the games, right click names, dragging changes the group (user)
        Art.Head.Draw(g, "Sessions", Art.NoteAt.X, Art.NoteAt.Y, Art.Gold); List<Game> pool = Pool(); List<Col> cols = Cols(pool); int[] end = Ends(cols); int y = HEAD, room = end[0] - cols[0].Wide + 2 - X0 - 10; Heads(g, cols, end, y); y += 38; zones.Clear();
        ILookup<Session, Game> of = pool.ToLookup(q => log.Of(q)); List<Row> rows = new List<Row>(); List<string> groups = log.Groups;
        Func<string, bool> played = k => log.All.Any(s => s.Group == k && of[s].Any(q => q.Counts)); string which = chartOf != null && groups.Contains(chartOf) && played(chartOf) ? chartOf : groups.FirstOrDefault(played); List<Session> drawn = log.All.Where(s => which == null || s.Group == which).Where(s => of[s].Any(q => q.Counts)).OrderBy(s => s.Start).ToList(); bool draw = chart && drawn.Count > 0; int foot = draw ? SFOOT - 176 : SFOOT;
        Action<Row> put = x => { rows.Add(x); if (wide == x.Key) foreach (Game q in x.Games) rows.Add(new Row { Kind = 4, Key = "tick" + q.At.Ticks, Name = q.Name, Group = x.Group, Games = new List<Game> { q } }); };
        foreach (string k in groups.Concat(new[] { "" })) {
            List<Session> l = log.All.Where(s => s.Group == k).OrderByDescending(s => s.Start).ToList(); List<Game> all = l.SelectMany(s => of[s]).OrderByDescending(q => q.At).ToList(); string mine = k;
            if (k != "") rows.Add(new Row { Kind = 1, Key = "g" + k, Name = k, Note = l.Count == 0 ? "no sessions yet" : Many(l.Count, "session") + ", " + Many(all.Count, "game"), Group = k, Games = all, Right = () => { oldGroup = mine; Rename(new Session { Name = mine, Start = 1, End = 1 }, false); } });
            else if (groups.Count > 0) rows.Add(new Row { Name = l.Count > 0 ? "No group" : "No group: drag a session here", Group = "" });
            if (k == "" || opened.Contains(k)) foreach (Session s in l) { Session one = s; List<Game> games = of[s].ToList(); put(new Row { Kind = 2, Key = "s" + s.Id, Name = s.Name, Note = s.End == 0 ? "running, " + Many(games.Count, "game") : When(games), Group = k, Games = games, Right = () => Rename(one, false) }); }
        }
        rows.Add(new Row { Kind = 5, Key = "+" });
        List<List<Game>> loose = log.Loose(Listed()); if (loose.Count > 0) rows.Add(new Row { Name = "Not in a session yet: right click one to name it" + (groups.Count > 0 ? ", or drag it to a group" : "") });
        foreach (List<Game> l in loose) { List<Game> mine = l; string name = Sessions.Suggest(l.Last().At); put(new Row { Kind = 3, Key = "l" + l.Last().At.Ticks, Name = name, Note = When(l), Games = l, Right = () => Rename(new Session { Start = mine.Last().At.Ticks, End = mine[0].At.Ticks, Name = name }, true) }); }
        Art.Well(g, new Rectangle(X0, y, X1 - X0, foot - y)); y++; int n = 0; scroll = Math.Min(scroll, Math.Max(0, rows.Count - 1)); string full = "", target = dragging ? Zone0(rows, y, foot) : null;
        for (int i = scroll; i < rows.Count; i++, n++) {
            Row q = rows[i]; int h = High(q); if (y + h > foot) break; Rectangle r = new Rectangle(X0 + 1, y, X1 - X0 - 2, h); string id = q.Kind == 4 ? q.Key : "row" + q.Key; bool on = hot == id && !dragging;
            if (q.Group != null) zones.Add(Tuple.Create(r, q.Group)); if (q.Kind == 1) Fill(g, Art.Glow, r.X, y, r.Width, h); if (q.Kind == 4) Fill(g, Art.Stripe, r.X, y, r.Width, h);
            if (on || q.Kind == 2 && hot == "sec" + q.Key || target != null && q.Group == target || dragging && q.Key == dragKey) Fill(g, Art.Pick2, r.X, y, r.Width, h);
            if (q.Kind == 5) { PushButton(g, "Add a session group", X0 + 8, y + 4, () => { oldGroup = ""; Rename(new Session { Start = 1, End = 1 }, false); }, false, 150); y += h; continue; }
            if (q.Kind == 0) { Art.Small.Draw(g, q.Name, X0 + 8, y + 6, Art.Dim); y += h; continue; }
            if (q.Kind == 4) {
                Game one = q.Games[0]; Art.Small.Draw(g, one.At.ToString("MM-dd HH:mm", C), X0 + 30, y + 3, Art.Dim); int nx = X0 + 36 + Art.Small.Width("00-00 00:00"); Art.Text.Draw(g, Art.Text.Cut(one.Name, X0 + 8 + room - nx), nx, y + 3, one.Counts ? Art.Value : Art.Off);
                for (int k = 0; k < cols.Count; k++) { Cell v = cols[k].One(one); Far(g, Art.Text, v.Text, end[k], y + 3, one.Counts ? v.Ink : Art.Off); } Hit(id, r, null); y += h; continue;
            }
            Fill(g, Art.Line, r.X, y + h - 1, r.Width, 1); bool more1 = q.Kind == 1 ? opened.Contains(q.Name) : wide == q.Key; int x = X0 + (q.Kind > 1 && groups.Count > 0 ? 24 : 18); Art.Arrow(g, x - 13, y + 7, more1, on ? Art.Hot : q.Kind == 1 ? Art.Gold : Art.Dim);
            Color c = q.Kind == 1 ? !more1 && log.Running != null && log.Running.Group == q.Name ? Art.Green : Art.Gold : q.Note.StartsWith("running") ? Art.Green : q.Kind == 3 ? Art.Dim : Art.Pale; string name = Art.Text.Cut(q.Name, room - x + X0 + 8), by = Names(q.Games); if (on && (name != q.Name || by != "")) full = q.Name + (by == "" ? "" : "  (" + by + ")"); Art.Text.Draw(g, name, x, y + 2, c); Art.Small.Draw(g, Art.Small.Cut(q.Note, room - x + X0 + 20), x, y + 18, Art.Dim);
            for (int k = 0; k < cols.Count; k++) { Cell v = cols[k].Mean(q.Games); Far(g, Art.Text, v.Text, end[k], y + 10, v.Ink); }
            string key = q.Key; Hit(id, r, q.Kind == 1 ? () => { chartOf = key.Substring(1); if (!opened.Remove(chartOf)) opened.Add(chartOf); Invalidate(); } : (Action)(() => { wide = wide == key ? "" : key; Invalidate(); })); rights[id] = q.Right; y += h;
        }
        More(g, rows.Count - scroll - n, foot); if (rows.Count == 1) { Mid(g, Art.Text, "No sessions yet.", W / 2, LIST - 60, Art.Pale); Mid(g, Art.Text, "Click Start session on the first page.", W / 2, LIST - 36, Art.Dim); }
        else if (dragging) Art.Small.Draw(g, target == null ? "Drop it on a group." : "Drop: " + (target == "" ? "no group" : target), X0 + 40, SFOOT + 47, target == null ? Art.Dim : Art.Green); else Art.Small.Draw(g, full != "" ? full : "Left click: open. Right click: name. Drag: other group.", X0 + 40, SFOOT + 47, full != "" ? Art.Pale : Art.Dim);
        if (draw) DrawChart(g, which ?? "All sessions", drawn, of, foot + 8); if (drawn.Count > 0) CheckBox(g, "Chart", X1 - 40 - Art.Text.Width("Chart") - Art.Box, SFOOT + 15, chart, () => { chart = !chart; Save(); Invalidate(); });
        DrawRevert(g); Row d = dragging ? rows.FirstOrDefault(x => x.Key == dragKey) : null;
        if (d != null) { int w = Art.Text.Width(d.Name) + 20, bx = Math.Min(mouse.X + 14, W - w - 8), by = Math.Min(mouse.Y + 10, H - 34); Fill(g, Art.Gold, bx, by, w, 26); Fill(g, Art.Under, bx + 1, by + 1, w - 2, 24); Art.Text.Draw(g, d.Name, bx + 10, by + 5, Art.Pale); }
    }
    // the games of a group, one part a session, the oldest at the left; the dashed line is the average of that session. Many games: a bar is the average of a few
    void DrawChart(Graphics g, string title, List<Session> l, ILookup<Session, Game> of, int y) {
        const int GAP = 4, MIN = 32; int c0 = CHART, room = X1 - 2 - c0; l = l.Skip(Math.Max(0, l.Count - (room + GAP) / (MIN + GAP))).ToList(); int free = room - GAP * (l.Count - 1) - MIN * l.Count;
        List<List<Game>> games1 = l.Select(s => of[s].Where(q => q.Counts).OrderBy(q => q.At).ToList()).ToList(); double total = games1.Sum(q => q.Count); List<Game> all = games1.SelectMany(q => q).ToList(); List<Lane> lanes = Lanes(all); int high = 118 / lanes.Count - 4, pick = l.FindIndex(s => hot == "secs" + s.Id || hot == "rows" + s.Id);
        Art.Head.Draw(g, Art.Head.Cut(title, 260), X0 + 6, y, Art.Gold); string say = pick < 0 ? "" : l[pick].Name + "  " + string.Join("  ", lanes.Select(k => k.Show(k.Mean(games1[pick]))));
        if (pick >= 0) Far(g, Art.Small, Art.Small.Cut(say, 330), X1 - 4, y + 1, Art.Pale); y += 20; int top = y;
        foreach (Lane k in lanes) {
            Art.Well(g, new Rectangle(c0 - 2, y, X1 - c0 + 2, high)); double avg = k.Mean(all) ?? 0, max = k.Top > 0 ? k.Top : Math.Max(1, Math.Min(all.Select(q => k.Of(q) ?? 0).DefaultIfEmpty(0).Max(), avg > 0 ? avg * 2 : double.MaxValue)); float x = c0;
            Fill(g, k.Ink, X0 + 4, y + 1, 3, high - 2); Art.Text.Draw(g, k.Name, X0 + 14, y + high / 2 - 17, Art.Pale); Art.Small.Draw(g, "average " + k.Show(k.Mean(all)), X0 + 14, y + high / 2, Art.Dim);
            for (int i = 0; i < l.Count; i++) {
                List<Game> q = games1[i]; float w = MIN + (float)(free * q.Count / total); int n = Math.Max(1, Math.Min(q.Count, (int)(w / 3))); float step = w / Math.Max(n, 6); bool lit = pick < 0 ? i % 2 == 0 : i == pick; Color c = k.Ink;
                if (!lit) c = Faded(c);
                for (int j = 0; j < n; j++) { double v = q.Skip(j * q.Count / n).Take((j + 1) * q.Count / n - j * q.Count / n).Select(k.Of).Where(o => o != null).Select(o => o.Value).DefaultIfEmpty(0).Average(); if (v <= 0) continue; int t = Math.Max(2, (int)Math.Round((high - 5) * Math.Min(1, v / max))); Art.Bar(g, c, x + j * step, y + high - 1 - t, Math.Max(1, step - 1), t); }
                double mean = k.Mean(q) ?? 0; if (mean > 0) using (Pen p = new Pen(Art.Pale) { DashStyle = DashStyle.Dash }) { float m = y + high - 1 - (float)((high - 5) * Math.Min(1, mean / max)); g.DrawLine(p, x, m, x + w - 1, m); }
                if (k == lanes[0]) Hit("secs" + l[i].Id, new Rectangle((int)x, top, (int)w, 118 + 18), null); x += w + GAP;
            }
            y += high + 4;
        }
        List<string> said = D2Font.Said; D2Font.Said = null; float at = c0; for (int i = 0; i < l.Count; i++) { float w = MIN + (float)(free * games1[i].Count / total); string s = Art.Small.Cut(l[i].Name, (int)w); if (w > 44) Art.Small.Draw(g, s, (int)at, y - 1, i == pick ? Art.Pale : Art.Dim); at += w + GAP; } D2Font.Said = said;  // the styles cut the names at other places
    }
    static int High(Row q) { return q.Kind == 0 ? 25 : q.Kind == 5 ? 34 : q.Kind == 4 ? ROW : 36; }
    string Zone0(List<Row> rows, int y, int foot) { for (int i = scroll; i < rows.Count; i++) { int h = High(rows[i]); if (y + h > foot) break; if (mouse.Y >= y && mouse.Y < y + h && mouse.X > X0 && mouse.X < X1) return rows[i].Group; y += h; } return null; }  // the group under the mouse, before the lines are drawn
    void DrawRevert(Graphics g) {  // the last change of the sessions, a deleted game or a reset, in full
        if (undo.Count == 0) return; PushButton(g, "Revert change", X0 + 44, H - 64, Revert); List<string> l = Notes.Wrap("Last change: " + undo.Peek().Item1, t => Art.Small.Width(t) <= 384).Take(3).ToList();
        List<string> said = D2Font.Said; D2Font.Said = null; for (int i = 0; i < l.Count; i++) Art.Small.Draw(g, l[i], X0 + 184, H - 47 - l.Count * 8 + i * 16, Art.Pale);
        D2Font.Said = said; if (said != null) said.Add(undo.Peek().Item1);  // each style breaks the line at another word
    }
    void More(Graphics g, int left, int foot) {
        more = Math.Max(0, left); if (scroll == 0 && more == 0) return; string t = (scroll > 0 ? scroll + " above" : "") + (scroll > 0 && more > 0 ? ", " : "") + (more > 0 ? more + " below" : "") + ": turn the wheel"; Far(g, Art.Small, t, X1 - 40, SFOOT + 47, Art.Dim);
    }
    void DrawGames(Graphics g) {  // the games of one session: ticked = in it
        Art.Head.Draw(g, Art.Head.Cut(open.Name, 300), Art.NoteAt.X, Art.NoteAt.Y, Art.Gold); List<Game> pool = Pool(); List<Col> cols = Cols(pool); cols.RemoveAll(c => c.Name == "R + Chaos"); cols[cols.Count - 1].Wide = 126; int[] end = Ends(cols); int y = HEAD, foot = SFOOT; Heads(g, cols.Take(cols.Count - 1).ToList(), end, y); Far(g, Art.Small, "other session", end[cols.Count - 1], y + 21, Art.Dim); y += 38;
        int inside = pool.Count(q => log.Of(q) == open); Art.Small.Draw(g, Many(inside, "game"), X0 + 8, HEAD + 21, Art.Pale); Art.Well(g, new Rectangle(X0, y, X1 - X0, foot - y)); y++; int n = 0, d0 = X0 + 8 + Art.Box; scroll = Math.Min(scroll, Math.Max(0, pool.Count - 1));
        for (int i = scroll; i < pool.Count && y + ROW <= foot; i++, n++, y += ROW) {
            Game q = pool[i]; Session s = log.Of(q); bool on = s == open; string id = "tick" + q.At.Ticks; if (hot == id) Fill(g, Art.Pick2, X0 + 1, y, X1 - X0 - 2, ROW); else if (on) Fill(g, Art.Glow, X0 + 1, y, X1 - X0 - 2, ROW);
            Art.Tick(g, X0 + 6, y + 2, on); Art.Small.Draw(g, q.At.ToString("MM-dd HH:mm", C), d0, y + 3, on ? Art.Pale : Art.Dim); int nx = d0 + Art.Small.Width("00-00 00:00") + 6; Art.Text.Draw(g, Art.Text.Cut(q.Name, end[0] - cols[0].Wide + 8 - nx), nx, y + 3, on ? Art.Pale : Art.Dim);
            for (int k = 0; k < cols.Count - 1; k++) { Cell v = cols[k].One(q); Far(g, Art.Text, v.Text, end[k], y + 3, on ? v.Ink : Art.Dim); }
            if (s != null && !on) Far(g, Art.Small, Art.Small.Cut(s.Name, 108), end[cols.Count - 1], y + 3, Art.Dim); Hit(id, new Rectangle(X0 + 1, y, X1 - X0 - 2, ROW), () => TickGame(q));
        }
        More(g, pool.Count - scroll - n, foot); Art.Small.Draw(g, "Click: in or out. Shift + click: all between.", X0 + 40, SFOOT + 47, Art.Dim); DrawRevert(g);
    }
    void TickGame(Game q) {
        List<Game> pool = Pool(); bool put = log.Of(q) != open; int a = pool.FindIndex(x => x.At == q.At), z = shift ?? (ModifierKeys & Keys.Shift) != 0 ? pool.FindIndex(x => x.At.Ticks == mark) : a; if (z < 0) z = a; else if (z != a) put = log.Of(pool[z]) == open;  // with Shift: as the game clicked before
        mark = q.At.Ticks; Do((put ? "put " : "took ") + Many(Math.Abs(z - a) + 1, "game") + (put ? " in " : " out of ") + open.Name, () => { for (int i = Math.Min(a, z); i <= Math.Max(a, z); i++) if (put || log.Of(pool[i]) == open) log.Hand[pool[i].At.Ticks] = put ? open.Id : 0; });
    }
    static string Tell(Game q) {
        return q.At.ToString("MM-dd HH:mm", C) + (q.Name == "" ? "" : "  " + q.Name) + (q.Pct != null ? "  " + Pct(q.Pct) : q.Kills != null ? "  " + Num(q.Kills) + " kills" : "") + (q.Rate != null ? "  " + Num(q.Rate) + " xp/s" : "") + "  " + Clock(q.Len);
    }
    void DrawLog(Graphics g) {
        List<Game> all = InView(), counted = all.Where(q => q.Counts).ToList(), last = all.Take(Stats.SHOWN).ToList(); List<Col> cols = Cols(all); int[] end = Ends(cols);
        int left0 = end[0] - cols[0].Wide + 6, y = HEAD;
        // ---- whose games
        string who = source == Source.Clock ? "Game clock" : Chars().Count == 0 ? "" : Who() == "" ? "All characters" : Who();
        if (who != "") {
            who = Art.Head.Cut(who, source == Source.Seals ? 136 : 200); bool h = hot == "person"; int w = Art.Head.Width(who); Art.Head.Draw(g, who, X0 + 6, y + 8, h ? Art.Hot : Art.Gold);
            if (source != Source.Clock) { Art.Arrow(g, X0 + 12 + w, y + 12, true, h ? Art.Hot : Art.Gold); Hit("person", new Rectangle(X0 + 2, y + 4, w + 24, 24), () => { whoOpen = true; mainList = false; Invalidate(); }); }
        }
        // ---- one table: the four summary lines and the last games share the columns
        List<int> bars = Heads(g, cols, end, y);
        y += 38; Art.Well(g, new Rectangle(X0, y, X1 - X0, 4 * 25 + 2)); int body = y; y++;
        DateTime day = all.Count == 0 ? DateTime.Today : all[0].At.AddHours(-6).Date;  // a night's play is one day, until 6:00
        List<Game> today = all.Where(q => q.At.AddHours(-6).Date == day).ToList(); Game newest = (Only ? ByWho(Pool()) : all).FirstOrDefault(q => q.From != Source.Clock);  // the level is that of the newest game, also for an old group
        string lineOf = RowGroup; if (lineOf != "") today = InGroup(lineOf);
        string[] names = { "L10 games", lineOf != "" ? lineOf : day == DateTime.Now.AddHours(-6).Date ? "Today" : "Last day", "Average", "Best" }, sub = { "", today.Count(q => q.Counts) + " games", counted.Count + " games", "" };
        for (int r = 0; r < 4; r++, y += 25) {
            if (r % 2 == 1) Fill(g, Art.Stripe, X0 + 1, y, X1 - X0 - 2, 25);
            if (r == 1 && log.Groups.Count > 0) {  // click: today or a group
                string many = "(" + today.Count(q => q.Counts) + ")"; bool h = hot == "line"; string t = lineOf == "" ? names[r] : Art.Text.Cut(lineOf, left0 - X0 - 36 - Art.Small.Width(many)); int tw = Art.Text.Width(t); if (h) Fill(g, Art.Pick2, X0 + 1, y, left0 - X0 - 4, 25);
                Art.Text.Draw(g, t, X0 + 8, y + 5, h ? Art.Hot : lineOf == "" ? Art.Pale : Art.Green); Art.Arrow(g, X0 + 12 + tw, y + 9, true, h ? Art.Hot : Art.Gold); Art.Small.Draw(g, lineOf == "" ? sub[r] : many, lineOf == "" ? X0 + 86 : X0 + 25 + tw, y + 5, Art.Dim); Hit("line", new Rectangle(X0 + 1, y, left0 - X0 - 4, 25), () => { rowOpen = true; Invalidate(); });
            } else { Art.Text.Draw(g, names[r], X0 + 8, y + 5, Art.Pale); Art.Small.Draw(g, Art.Small.Cut(sub[r], left0 - X0 - 92), X0 + 86, y + 5, Art.Dim); }
            for (int i = 0; i < cols.Count; i++) {
                Cell c = r == 0 ? cols[i].Mean(last) : r == 1 ? cols[i].Mean(today) : r == 2 ? cols[i].Mean(all) : cols[i].Best(all); bool main = i == 0 && Look(all) == Source.Seals;
                Far(g, main ? Art.Big : Art.Text, c.Text, end[i], y + (main ? Art.Native ? -7 : 1 : 5), c.Ink);
            }
        }
        foreach (int l in bars) Fill(g, Art.Line, l, body + 1, 1, 100);
        // ---- the way to the next level, as the experience bar of the game
        y = body + 110;
        if (source != Source.Clock) {
            bool lv = newest != null && newest.Level > 0; double? to = Stats.ToLevel(newest == null ? all : all.Where(q => q.Who == newest.Who).ToList(), newest);  // all characters: the xp of the one whose level it is
            Art.Head.Draw(g, lv ? "Level " + newest.Level : "Next level", X0 + 6, y + 1, Art.Gold); string say = !lv ? "-" : to == null ? Short(newest.Left) + " xp to level " + (newest.Level + 1) : Num(to) + (to == 1 ? " game" : " games") + " to level " + (newest.Level + 1) + " (" + Short(newest.Left) + " xp)";
            int r = X1 - 6 - Art.Text.Width(say), b0 = X0 + 98; Art.Text.Draw(g, say, r, y + 1, Art.Pale); Rectangle bar = new Rectangle(b0, y + 2, Math.Max(40, r - 14 - b0), 14); Art.Well(g, bar);
            if (lv) Art.Experience(g, new Rectangle(bar.X + 2, bar.Y + 2, Math.Max(1, (int)((bar.Width - 4) * Stats.Progress(newest))), bar.Height - 4));
        }
        // ---- the last 50 games, oldest left: rows of bars over one another, one game = one column; dashed = average; the last 10 stand in the light
        y = body + 136; List<Game> shown = counted.Take(BARS).Reverse().ToList(); int n = shown.Count, c0 = CHART, wide = X1 - 2 - c0; float step = wide / (float)Math.Max(n, 20); List<Lane> lanes = Lanes(all); int high = (3 * LANE + 8 - (lanes.Count - 1) * 4) / lanes.Count;
        Game pick = over == null ? null : all.FirstOrDefault(q => q.At == over); int near = shown.FindIndex(q => last.Contains(q)); float lx = near < 0 ? 0 : c0 + near * step, lw = near < 0 ? 0 : (n - near) * step;
        Art.Head.Draw(g, "Last " + BARS + " games", X0 + 6, y, Art.Gold);
        if (pick != null) {
            string s = Tell(pick); Art.Small.Draw(g, "right click to delete", CHART, y + 1, Art.Dim);
            Far(g, Art.Text, s, X1 - 4, y, Art.Pale);
        } else if (near >= 0) { int m = (int)(lx + lw / 2), tw = Art.Small.Width("last 10"); Mid(g, Art.Small, "last 10", m, y - 1, Art.Pale); if (lw > tw + 16) { Fill(g, Art.Gold, lx + 1, y + 9, lw / 2 - tw / 2f - 6, 1); Fill(g, Art.Gold, m + tw / 2f + 5, y + 9, lx + lw - 2 - m - tw / 2f - 5, 1); } }
        y += 19; int top = y;
        foreach (Lane k in lanes) {
            Art.Well(g, new Rectangle(c0 - 2, y, X1 - c0 + 2, high)); if (near >= 0) Fill(g, Art.Glow, lx, y + 1, lw, high - 2);
            double avg = k.Mean(counted) ?? 0, max = k.Top > 0 ? k.Top : Math.Max(1, Math.Min(shown.Select(q => k.Of(q) ?? 0).DefaultIfEmpty(0).Max(), avg > 0 ? avg * 2.5 : double.MaxValue));  // one long break must not flatten the rest
            Fill(g, k.Ink, X0 + 4, y + 1, 3, high - 2); Art.Text.Draw(g, k.Name, X0 + 14, y + high / 2 - 17, Art.Pale); Art.Small.Draw(g, "average " + k.Show(k.Mean(counted)), X0 + 14, y + high / 2, Art.Dim);
            for (int i = 0; i < n; i++) {
                double v = k.Of(shown[i]) ?? 0; if (v <= 0) continue;
                int t = Math.Max(2, (int)Math.Round((high - 5) * Math.Min(1, v / max))); float bx = c0 + i * step + 1, bw = Math.Max(1, step - 2); bool lit = last.Contains(shown[i]) || shown[i] == pick; Color c = k.Ink;
                if (!lit) c = Faded(c);
                Art.Bar(g, c, bx, y + high - 1 - t, bw, t);
                if (v > max) Fill(g, Art.Pale, bx, y + 1, bw, 2);  // cut off: longer than the row
            }
            if (avg > 0) using (Pen p = new Pen(Art.Pale) { DashStyle = DashStyle.Dash }) { float q = y + high - 1 - (float)((high - 5) * avg / max); g.DrawLine(p, c0, q, X1 - 3, q); }
            y += high + 4;
        }
        for (int i = 0; i < n; i++) { Game one = shown[i]; Hit("game" + one.At.Ticks, new Rectangle((int)(c0 + i * step), top, (int)Math.Ceiling(step), y - top - 4), null); if (shown[i] == pick) using (Pen p = new Pen(Art.Pale)) g.DrawRectangle(p, c0 + i * step - .5f, top - 1, step, y - top - 3); }
        // ---- the last games
        y = LIST; Art.Head.Draw(g, "Last " + Stats.SHOWN + " games", X0 + 6, y - 19, Art.Gold); Rectangle box = new Rectangle(X0, y, X1 - X0, Stats.SHOWN * ROW + 2); Art.Well(g, box); y++;
        for (int i = 0; i < last.Count; i++, y += ROW) {
            Game q = last[i]; Rectangle r = new Rectangle(X0 + 1, y, X1 - X0 - 2, ROW); Hit("game" + q.At.Ticks, r, null); bool on = q == pick;
            if (on) { using (LinearGradientBrush b = new LinearGradientBrush(r, Art.Pick1, Art.Pick2, 90f)) g.FillRectangle(b, r); using (Pen p = new Pen(Art.Gold)) g.DrawRectangle(p, r.X, r.Y, r.Width - 1, r.Height - 1); }
            else if (i % 2 == 1) Fill(g, Art.Stripe, r.X, r.Y, r.Width, r.Height);
            Color c = q.Counts ? on ? Art.Pale : Art.Dim : Art.Off; Art.Small.Draw(g, q.At.ToString("MM-dd HH:mm", C), X0 + 8, y + 3, c); Art.Text.Draw(g, Art.Text.Cut(q.Name, left0 - X0 - 92), X0 + 86, y + 3, q.Counts ? on ? Art.Pale : Art.Value : Art.Off);
            for (int k = 0; k < cols.Count; k++) { Cell v = cols[k].One(q); Far(g, Art.Text, v.Text, end[k], y + 3, q.Counts ? v.Ink : Art.Off); }
        }
        if (last.Count > 0) foreach (int l in bars) Fill(g, Art.Line, l, LIST + 1, 1, Stats.SHOWN * ROW);
        if (last.Count == 0) {
            string[] say = Only ? new[] { "No games in this session yet.", "Click \"All\" at the top to see the others." } : games.Any(q => q.At.Ticks > since && !gone.Contains(q.At.Ticks) && !Pool().Contains(q)) ? new[] { "No Chaos runs yet.", "Games in other places are left out." }
                : off ? new[] { "Your BH does not save its games yet.", "In BH_settings.cfg set:  Save Run Details: True, None", "Or tick \"Count loot\". Until then only time is counted." }
                : new[] { "No games yet. Leave this window open and play one.", bh == null ? "No BH found: only time is counted. Wrong folder? Choose it below." : bhCounts ? "Your BH counts loot, XP and time by itself." : "Tick \"Count loot\" to count loot, XP and time.", "More under Notes." };
            for (int i = 0; i < say.Length; i++) Mid(g, Art.Text, say[i], W / 2, LIST + 70 + i * 24, i == 0 ? Art.Pale : Art.Dim);
        }
        // ---- foot: a session at the left, the data at the right, the rest in the middle (user)
        Session run = log.Running; bool undo1 = since > 0 && !games.Any(q => q.At.Ticks > since); int fy = FOOT + 69; Action choose = () => { ask = 6; take = true; Invalidate(); };
        PushButton(g, "Start session", X0, FOOT + 2, run == null ? choose : null, false, 1); PushButton(g, "Session data", X1 - SIDE, FOOT + 2, () => { page = -1; scroll = 0; Invalidate(); }, false, 1);
        PushButton(g, "Stop session", X0, fy, run == null ? (Action)null : () => Do("stopped " + log.Running.Name, () => log.Running.End = DateTime.Now.Ticks), false, 94); PushButton(g, "Change session", X0 + 96, fy, run == null ? null : choose, false, SIDE - 96);
        PushButton(g, "Notes", W / 2 - 87, fy, () => { page = 1; Invalidate(); }, false, 72); PushButton(g, game == null ? "Add folder" : "Change folder", W / 2 - 13, fy, PickFolder, false, 100);
        PushButton(g, "Open data", X1 - SIDE, fy, OpenData, false, 101); PushButton(g, undo1 ? "Undo reset" : "Reset data", X1 - 101, fy, () => { if (undo1) Do("undid the reset", () => { since = before; before = 0; }); else ask = 1; Invalidate(); }, false, 101);
        if (run != null) {
            int tx = Art.CloseAt.X - 48 - (Art.Sq - 32) * 3 / 2 - Art.Sq - 3; foreach (bool mine in new[] { true, false }) {  // what this page shows: the session's group or all games
                bool m = mine, on = only == m; string t = m ? Art.Text.Cut(run.Group == "" ? run.Name : run.Group, Math.Min(120, tx - styled - 30 - Art.Text.Width("All"))) : "All", id = m ? "view mine" : "view all"; int tw = Art.Text.Width(t); tx -= tw;
                Art.Text.Draw(g, t, tx, Art.TabAt.Y, hot == id ? Art.Hot : on ? Art.Green : Art.Dim); if (on) Fill(g, Art.Green, tx, Art.TabAt.Y + 18, tw, 2); Hit(id, new Rectangle(tx - 7, Art.TabAt.Y - 4, tw + 14, 27), () => { only = m; over = null; Save(); Invalidate(); }); tx -= 16;
            }
        }
        // the switches, a row each, their boxes in one line (user); under the buttons the running session (click = its name) and what the loot counter hears
        Func<string, bool, Action, Tuple<string, bool, Action>> turn = (s, on, a) => Tuple.Create(s, on, (Action)(() => { a(); Save(); Invalidate(); })); List<Tuple<string, bool, Action>> rows = new List<Tuple<string, bool, Action>>();
        rows.Add(turn("Stay on top", TopMost, () => TopMost = !TopMost)); rows.Add(turn("Count loot", Looting, ToggleLoot));
        if (source == Source.Seals) rows.Add(turn("XP/s: chaos+river only", !Game.Whole, () => Game.Whole = !Game.Whole)); rows.Add(turn("Per hour: with lobby", Stats.Lobby, () => Stats.Lobby = !Stats.Lobby));
        int high1 = 17, ry = FOOT + 66 - high1 * rows.Count, rx = (W - rows.Max(q => Art.Text.Width(q.Item1)) - Art.Box - 1) / 2;
        foreach (var q in rows) { CheckBox(g, q.Item1, rx, ry, q.Item2, q.Item3); ry += high1; }
        bool need = hot == "Count loot"; string said = need ? "BH is needed" : !Counting && heard == "" ? "" : Art.Small.Cut(heard == "" ? "Loot: starting" : "Loot: " + heard.Replace("on, ", ""), 200), named = run == null ? "" : Art.Small.Cut(run.Name, 160) + " (" + Pool().Count(q => log.Of(q) == run) + ")";
        int sx = (W - Art.Small.Width(named) - Art.Small.Width(said) - (named != "" && said != "" ? 18 : 0)) / 2; if (named != "") { Word(g, named, sx, fy + 27, Art.Green, () => Rename(run, false)); sx += Art.Small.Width(named) + 18; }
        if (said != "") Art.Small.Draw(g, said, sx, fy + 27, need ? bh == null ? Art.Red : Art.Pale : heard.StartsWith("fault") ? Art.Red : Art.Dim);
    }
}
