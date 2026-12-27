// Checks: --selftest (build.cmd runs it) and --test, a picture of a page.
using System;
using System.Text;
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
    // ---- checks
    static void Is(bool ok, string what) { if (!ok) throw new Exception(what); }
    static void SelfTest() {
        Is(Game.Whole, "xp per second: the whole game at first"); Game.Whole = false;
        List<Game> l = Stats.Seals("\uFEFF2026-12-24 20:00:00,90,100,a\r\n2026-12-24 21:00:00,50,100,b\r\n2026-12-24 21:00:00,70,100,b,3000,10.0,90.0\r\n2026-12-24 21:30:00,80,100,c,1000,30.0\r\nbad,1,2,x\r\n2026-12-24 22:00:00,5,10,late\r\n2026-12-24 23:00:00,9,0,zero\r\n2026-12-24 23:30:00,11,10,more\r\n2026-12-24 23:4");
        Is(l.Count == 4 && l[0].Name == "late" && l[2].Drops == 70 && l[2].Rate == 300 && l[3].Rate == null, "seals: lines"); Is(Math.Abs(Stats.Rate(l).Value - 100) < 1e-9 && Stats.Rate(new List<Game>()) == null, "seals: rate");
        Game.Whole = true; Is(Math.Abs(l[2].Rate.Value - 3000 / 90.0) < 1e-9 && l[1].Rate == null && Math.Abs(Stats.Rate(l).Value - 3000 / 90.0) < 1e-9, "whole game rate"); Game.Whole = false;
        Is(Stats.Length(l) == 90 && Math.Abs(Stats.Mean(l, g => g.Pct).Value - 80) < 1e-9, "means");
        Is(Stats.PerHour(Stats.Seals("2026-12-24 20:00:00,9,90,a\n2026-12-24 20:02:00,9,90,b\n2026-12-24 20:06:00,9,90,c\n2026-12-24 20:11:01,9,90,d")) == 20 && Stats.PerHour(l.Take(1)) == null, "per hour");
        List<Game> hour = Stats.Seals("2026-12-24 20:00:00,9,90,a,5,80,90,90,9\n2026-12-24 20:02:00,9,90,b,5,80,90,90,9\n2026-12-24 20:06:00,9,90,c,5,80,150,90,9\n2026-12-24 20:16:00,9,90,d,5,80,590,90,9");
        Is(Stats.PerHour(hour) == 20, "per hour: with the lobby, " + Stats.PerHour(hour)); Stats.Lobby = false; Is(Stats.PerHour(hour) == 30 && Stats.PerHour(new List<Game>()) == null, "per hour: only in the game, of the same games, " + Stats.PerHour(hour)); Stats.Lobby = true;
        Is(Stats.ToLevel(Stats.Seals("2026-12-24 20:00:00,9,90,a,100,9,9,94,250")) == 3 && Stats.ToLevel(l) == null, "to level");
        // Adam's package, its 28 columns (BH 1.10.1 Packaging/BH_settings.cfg); BH sorts them by name
        string adam = "Champ Kills,Champ Kills Per Min,Champ Kills Per Sec,Count,Date,Difficulty,Drops,End Game XP,End Time,Game Description,Game Name,Game Pass,Games To Lvl,Level,Players,Run Length (sec),Run Name,Start Level,Time,Time To Lvl,Total Kills,Total Kills Per Min,Total Kills Per Sec,Unique Kills,Unique Kills Per Min,Unique Kills Per Sec,XP Gained,XP/s\n"
            + "\"9\",\"1\",\"1\",\"1\",\"2026-12-24\",\"Hell\",\" Ist Rune, Ko Rune\",\"3000000000\",\"20:02:09\",\"a, b\",\"run-7\",\"x\",\"99.1\",\"The Chaos Sanctuary\",\"8\",\"120\",\"run-\",\"95.10\",\"20:00:09-0500\",\"3:00:00\",\"240\",\"1\",\"1\",\"31\",\"1\",\"1\",\"+0.10%\",2500.5\n"
            + "\"9\",\"1\",\"1\",\"2\",\"2026-12-24\",\"Hell\",\" \",\"3000300000\",\"20:09:09\",\"\",\"cows\",\"x\",\"99.1\",\"The Secret Cow Level\",\"8\",\"300\",\"cows\",\"95.10\",\"20:04:09-0500\",\"3:00:00\",\"500\",\"1\",\"1\",\"5\",\"1\",\"1\",\"+0.10%\",-100\n\"9\",\"1\"";
        l = Stats.Runs(adam); Is(l.Count == 2 && l[0].Name == "cows" && !l[0].Chaos && l[0].Xp == -30000, "runs: other area, loss"); Game a = l[1];
        Is(a.Chaos && a.Counts && a.Len == 120 && a.At == new DateTime(2026, 12, 24, 20, 2, 9) && a.Kills == 240 && Math.Abs(a.Rate.Value - 2500.5) < 1e-9 && a.Level == 97 && a.Left == 3229426756 - 3000000000.0 && a.Pct == null, "runs: Adam's columns " + a.Level + " " + a.Left);
        l = Stats.Runs("Date,Time,Char,Level,Game,GameTime,Seconds,XP\n2026-12-05,01:46:11-0500,x,94,Rr1,00:02:05,125,4294966296\n"); Is(l.Count == 1 && l[0].Chaos && l[0].Len == 125 && l[0].Xp == -1000 && l[0].Level == 0 && l[0].Kills == null, "runs: own columns");
        Is(Stats.Runs("Date,Time,Level,Seconds,XP,Kills\n2026-12-05,01:46:11,94,125,0,0\n2026-12-05,01:56:11,94,125,900,3\n").Count == 1, "runs: a parked game");
        Is(Stats.Seals("2026-12-24 20:00:00,0,90,a,0,9.0,9.0,94,250\n2026-12-24 21:00:00,9,90,a,0,9.0,9.0,99,0\n2026-12-24 22:00:00,9,90,a,5,9.0,9.0,94,250").Count == 2, "seals: a parked game");
        Is(Stats.Runs("").Count == 0 && Stats.Runs("Total,Nothing\n1,2").Count == 0, "runs: nothing");
        GameClock k = new GameClock(); DateTime t = new DateTime(2026, 1, 1); Func<int, string[], double> tick = (s, on) => { Tuple<DateTime, double> r = k.Tick(t.AddSeconds(s), on.ToList()); return r == null ? 0 : r.Item2; };
        Is(tick(0, new string[0]) == 0 && tick(10, new[] { "1:50" }) == 0 && tick(20, new[] { "2:60", "1:50" }) == 0 && tick(100, new[] { "2:60", "1:51" }) == 90 && tick(130, new[] { "2:60" }) == 30 && tick(200, new string[0]) == 70, "clock: keeps to one box");
        Is(Stats.Clock("2026-01-01 00:01:40,90\r\nx\r\n2026-01-01 00:02:0").Count == 1, "clock file");
        string d = Path.Combine(Path.GetTempPath(), "chaoslog-" + Guid.NewGuid().ToString("N")), home = Path.Combine(d, "ChaosLog"); bool none;  // a player's folder: BH's own setting must lead to the file
        try {
            Directory.CreateDirectory(home); Directory.CreateDirectory(Path.Combine(d, "data")); File.WriteAllText(Path.Combine(d, "data", "My-Sorc.csv"), adam); string cfg = Path.Combine(d, "BH_settings.cfg"); Finder f = new Finder(home) { Folder = d };
            foreach (string at in new[] { "./data/%CHARNAME%.csv", "data\\%CHARNAME%.csv", d + "\\data\\%CHARNAME%.csv", "\"./data/%CHARNAME%.csv\"" }) { File.WriteAllText(cfg, "// x\r\nSave Run Details: True, None\r\nSave Run Details Location: " + at + "\r\n"); List<string> r = f.RunFiles(out none); Is(r.Count == 1 && r[0].EndsWith("My-Sorc.csv") && !none, "finder: " + at); }
        } finally { Directory.Delete(d, true); }
        try { bool own; Directory.CreateDirectory(home); Finder f = new Finder(home) { Folder = d }; File.WriteAllText(Path.Combine(d, "Game.exe"), ""); Is(f.Bh(out own) == null && !own && f.Game() == d && !Finder.IsGame(home), "a game without BH"); File.WriteAllText(Path.Combine(d, "BH.dll"), ""); Is(f.Bh(out own) == d && !own, "BH without settings"); File.WriteAllText(Path.Combine(d, "BH_settings.cfg"), "a\r\nChaos Loot App: here\r\n"); Is(f.Bh(out own) == d && own, "a BH that counts itself"); } finally { Directory.Delete(d, true); }
        d = Path.Combine(Path.GetTempPath(), "chaoslog-" + Guid.NewGuid().ToString("N"));
        try {
            Directory.CreateDirectory(d); File.WriteAllLines(Path.Combine(d, "chaos_loot.csv"), Enumerable.Range(0, 60).Select(i => t.AddMinutes(3 * i).ToString("yyyy-MM-dd HH:mm:ss") + "," + (150 + i) + ",220,R" + i + "," + (300000 + i * 999) + "," + (100 + i) + ".5," + (120 + i) + ".5,96,1830000" + (100 + i)));
            using (Tracker w = new Tracker(d, false) { shift = false }) { w.Read(); Is(w.Listed().Count == 60, "styles: games"); w.SameInEveryStyle();
                double? before = Stats.Mean(w.Listed(), g => g.Pct); using (Bitmap b = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(b)) {
                    // the mouse as a player moves it: over a game, the picture is drawn again, down and up on the spot
                    Action<int, int> go = (x, y) => { w.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, x, y, 0)); w.Draw(g); };
                    Action<int, int, MouseButtons> press = (x, y, which) => { go(x, y); MouseEventArgs m = new MouseEventArgs(which, 1, x, y, 0); w.OnMouseDown(m); w.OnMouseUp(m); w.Draw(g); };
                    Action<int, int> click = (x, y) => { go(x, y); Is(w.At(new Point(x, y)) != null && w.At(new Point(x, y)).Item3 != null, "nothing to click at " + x + "," + y); press(x, y, MouseButtons.Left); };
                    Action<string> hit = x => { Rectangle q = w.hits.Last(h => (h.Item1 == x || h.Item1 == "word " + x) && h.Item3 != null).Item2; click(q.X + q.Width / 2, q.Y + q.Height / 2); };
                    int row = LIST + 4 * ROW + 10; long was = w.Listed()[4].At.Ticks;
                    press(300, row, MouseButtons.Right); Is(w.ask == 3 && w.gone.Count == 0 && Equals(w.drop, new DateTime(was)), "delete: asks about the game under the mouse"); Is(w.hits.Single(h => h.Item1 == "Keep").Item2.X < w.hits.Single(h => h.Item1 == "Delete").Item2.X, "delete: Keep is on the left"); hit("Keep"); Is(w.Listed().Count == 60 && w.ask == 0, "delete: keep");
                    press(300, row, MouseButtons.Right); hit("Delete"); Is(w.Listed().Count == 59 && !w.Listed().Any(q => q.At.Ticks == was) && Stats.Mean(w.Listed(), q => q.Pct) != before && w.ask == 0, "delete: from the list");
                    go(CHART + 100, 300); DateTime? spot = w.over; was = spot.Value.Ticks; press(CHART + 100, 300, MouseButtons.Right); hit("Delete"); Is(w.Listed().Count == 58 && !w.Listed().Any(q => q.At.Ticks == was), "delete: from the chart");
                    press(300, LIST - 12, MouseButtons.Right); Is(w.ask == 0, "delete: beside the games");
                    // ---- sessions: name last night, put it in a group, take games out and in, start and stop one
                    Action<string> right = x => { Rectangle q = w.hits.Last(h => h.Item1.StartsWith(x)).Item2; press(q.X + q.Width / 2, q.Y + q.Height / 2, MouseButtons.Right); }; Func<string, int> lines = x => w.hits.Count(h => h.Item1.StartsWith(x));
                    w.opened.Add("Night"); w.opened.Add("MF"); w.opened.Add("Slow"); hit("Session data"); Is(w.page == -1 && w.log.All.Count == 0 && lines("row") == 1 && lines("tick") == 0, "sessions: page"); string loose = w.hits.First(h => h.Item1.StartsWith("row")).Item1; hit(loose); Is(w.ask == 0 && lines("tick") > 15, "sessions: games shown"); hit(loose); Is(lines("tick") == 0, "sessions: games hidden");
                    right("row"); Is(w.ask == 4, "sessions: asks for a name"); w.nameBox.Text = " Night|1 "; w.groupBox.Text = "Night"; hit("Save");
                    Session s = w.log.All.Single(); Func<int> count = () => w.Pool().Count(q => w.log.Of(q) == s); Is(s.Name == "Night1" && s.Group == "Night" && count() == 58 && w.log.Loose(w.Listed()).Count == 0, "sessions: named " + s.Name + " " + count());
                    Is(lines("Tips") == 0, "Tips: not here"); Is(lines("secs") == 1, "chart: on"); hit("Chart"); Is(!w.chart && lines("secs") == 0, "chart: off"); hit("Chart"); hit("rowgNight"); Is(lines("rows") == 0 && lines("rowg") == 1, "group: closed"); hit("rowgNight"); Is(lines("rows") == 1, "group: open"); hit("rows" + s.Id); right("tick"); Is(w.ask == 3, "sessions: right click on a game"); hit("Keep"); right("rows" + s.Id); hit("Choose games"); Is(w.page == -2 && w.open == s && w.ask == 0, "sessions: choose games"); List<Game> all = w.Pool(); hit("tick" + all[2].At.Ticks); Is(count() == 57, "sessions: one out"); w.shift = true; hit("tick" + all[6].At.Ticks); w.shift = false; Is(count() == 53 && w.log.Of(all[7]) == s && w.log.Of(all[1]) == s, "sessions: five out, " + count()); hit("tick" + all[4].At.Ticks); Is(count() == 54, "sessions: one in");
                    hit("Back"); Is(w.page == -1 && lines("Start session") == 0, "sessions: back"); hit("Back"); hit("Start session"); Is(w.ask == 6, "start: asks what"); hit("New group..."); w.nameBox.Text = ""; w.groupBox.Text = "night"; hit("Start"); Session two = w.log.Running; Is(w.page == 0 && two != null && two.Group == "Night" && two.Name != "" && w.log.Groups.Count == 1, "sessions: started"); hit("Stop session"); Is(w.log.Running == null && two.End >= two.Start, "sessions: stopped");
                    // play on in the old group: a new session in it, and the first page shows the group; back to all games; an own session has no games yet
                    int had0 = w.log.All.Count; hit("Start session"); hit("start in Night"); Is(w.ask == 0 && w.log.Running != null && w.log.Running.Group == "Night" && w.Only && w.InView().Count == 54 && w.hits.Count(h => h.Item1.StartsWith("game")) == 60, "start: the group on the first page, " + w.InView().Count);
                    hit("view all"); Is(!w.Only && w.InView().Count == 58, "start: all games"); hit("view mine"); Is(w.Only, "start: the group again"); hit("Stop session"); Is(!w.Only && w.InView().Count == 58, "start: stopped shows all"); w.Revert(); w.Revert(); Is(w.log.All.Count == had0, "start: reverted"); w.Draw(g);
                    hit("Start session"); hit("start new"); Is(w.log.Running.Group == "" && w.log.Running.Name != "" && !w.Only, "start: a new one"); w.Revert(); Is(w.log.All.Count == had0, "start: new reverted"); w.Draw(g);
                    Sessions again = new Sessions(d); Is(again.All.Count == 2 && again.Hand.Count == w.log.Hand.Count && w.Pool().Count(q => again.Of(q) != null && again.Of(q).Name == "Night1") == 54, "sessions: file");
                    hit("Session data"); right("rows" + s.Id); hit("Delete session"); Is(w.ask == 5 && !w.nameBox.Visible, "sessions: asks before deleting"); hit("Delete"); Is(w.log.All.Count == 1 && w.Pool().Count == 58 && w.log.Hand.Count == 4, "sessions: deleted, games kept"); Is(w.undo.Peek().Item1.StartsWith("deleted"), "revert: names the change"); hit("Revert change"); s = w.log.All.Single(x => x.Name == "Night1"); Is(w.log.All.Count == 2 && count() == 54, "revert: the session is back with its games, " + count());
                    // drag: to another group, to none, a stretch into a group; a short move is a click
                    Func<string, Point> mid = x => { Rectangle q = w.hits.Last(h => h.Item1 == x).Item2; return new Point(q.X + 200, q.Y + q.Height / 2); };
                    Action<Point, Point> pull = (a1, z1) => { go(a1.X, a1.Y); w.OnMouseDown(new MouseEventArgs(MouseButtons.Left, 1, a1.X, a1.Y, 0)); w.OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, (a1.X + z1.X) / 2, (a1.Y + z1.Y) / 2, 0)); w.Draw(g); w.OnMouseMove(new MouseEventArgs(MouseButtons.Left, 0, z1.X, z1.Y, 0)); w.Draw(g); w.OnMouseUp(new MouseEventArgs(MouseButtons.Left, 1, z1.X, z1.Y, 0)); w.Draw(g); };
                    Session other = w.log.All.Single(x => x != s); right("rows" + other.Id); hit("pick"); hit("pick \n"); w.groupBox.Text = "MF"; hit("Save"); Is(other.Group == "MF" && w.log.Groups.Count == 2, "drag: two groups");
                    w.wide = ""; w.Draw(g); pull(mid("rows" + s.Id), mid("rowgMF")); Is(w.undo.Peek().Item1 == "moved Night1 from Night to MF", "revert: says all, " + w.undo.Peek().Item1); Is(s.Group == "MF" && w.log.Groups.Count == 1 && !w.dragging && lines("tick") == 0, "drag: to another group"); hit("Revert change"); s = w.log.All.Single(x => x.Name == "Night1"); Is(s.Group == "Night", "drag: reverted");
                    pull(mid("rows" + s.Id), new Point(mid("rows" + s.Id).X + 3, mid("rows" + s.Id).Y + 2)); Is(s.Group == "Night" && lines("tick") > 4, "drag: a short move is a click"); hit("rows" + s.Id); Rectangle none0 = w.zones.First(q => q.Item2 == "").Item1; pull(mid("rows" + s.Id), new Point(300, none0.Y + 5)); Is(s.Group == "", "drag: to no group"); int had = w.log.All.Count; pull(mid("rows" + s.Id), new Point(300, H - 20)); Is(s.Group == "" && w.log.All.Count == had, "drag: dropped beside");
                    string strip = w.hits.First(h => h.Item1.StartsWith("rowl")).Item1; pull(mid(strip), mid("rowgMF")); Is(w.log.All.Count == had + 1 && w.log.All.Last().Group == "MF", "drag: a stretch becomes a session"); right("rowgMF"); w.nameBox.Text = "Slow"; hit("Save"); Is(w.log.Groups.Single() == "Slow", "group: renamed");
                    // a group made by itself: empty, kept in the file, takes a session, renamed, deleted; its sessions stay
                    hit("Add a session group"); Is(w.ask == 4 && !w.groupBox.Visible, "group: asks for a name"); w.nameBox.Text = "Boss"; hit("Save"); Is(w.log.Groups[0] == "Boss" && new Sessions(d).Groups.Contains("Boss") && lines("rowgBoss") == 1, "group: made, empty"); hit("Add a session group"); w.nameBox.Text = "boss"; hit("Save"); Is(w.log.Made.Count == 1, "group: not twice");
                    pull(mid("rows" + s.Id), mid("rowgBoss")); Is(s.Group == "Boss" && w.log.Groups.Count(z => z == "Boss") == 1, "group: takes a session"); int in1 = count();
                    // the second line of the first page: today, or a group; its numbers are the group's
                    Func<string> second = () => { List<string> t0 = new List<string>(); D2Font.Said = t0; w.Draw(g); D2Font.Said = null; return string.Join("|", t0.SkipWhile(x => x != "L10 games").Skip(1).SkipWhile(x => x != "Boss" && x != "Today" && x != "Last day").Take(4)); };
                    hit("Back"); string day1 = second(); Is(day1.StartsWith("Last day|") || day1.StartsWith("Today|"), "line: today at first, " + day1); hit("line"); hit("line Boss"); string group1 = second(); double? loot1 = Stats.Mean(w.Pool().Where(q => w.log.Of(q) == s), q => q.Pct); Is(!w.rowOpen && group1.StartsWith("Boss|(" + in1 + ")|" + Pct(loot1) + "|"), "line: the group, " + group1 + " " + in1 + " " + Pct(loot1)); Is(w.InView().Count == 58, "line: the rest stays");
                    hit("Session data"); right("rowgBoss"); w.nameBox.Text = "Bosses"; hit("Save"); Is(w.RowGroup == "Bosses" && s.Group == "Bosses" && w.log.Made.Single() == "Bosses", "line: renamed with the group"); right("rowgBosses"); hit("Delete group, keep its sessions"); Is(s.Group == "" && w.log.Made.Count == 0 && w.RowGroup == "" && lines("close") == 0, "group: deleted, sessions stay"); hit("Back"); Is(second() == day1, "line: today again"); hit("Session data");
                    while (w.undo.Count > 0) w.Revert(); Is(w.log.All.Count == 0 && w.gone.Count == 0 && w.Listed().Count == 60, "revert: all the way back"); w.Draw(g); hit("Back"); Is(w.page == 0, "sessions: home"); hit("Notes"); Is(w.page == 1 && lines("Tips") == 0 && lines("close") == 0, "notes: opens"); hit("Home"); hit("?"); Is(w.page == 1 && lines("?") == 0, "?: the readme first"); foreach (string s0 in new[] { "Release notes", "Change log" }) { hit(s0); Is(Notes.Pages[w.page - 1].Key == s0, "?: " + s0); } hit("Readme"); Is(w.page == 1, "?: back to the readme"); hit("Home"); Is(w.page == 0 && lines("Tips") == 1 && lines("?") == 1, "notes: home");
                }
            }
        } finally { Directory.Delete(d, true); }
        {   // two nights: cut at the long break; a session nobody stopped ends at its last game before the break
            List<Game> l2 = Stats.Seals("2026-12-24 22:00:00,60,90,a\n2026-12-25 00:30:00,60,90,b\n2026-12-25 03:29:00,60,90,c\n2026-12-25 20:00:00,60,90,d"); Sessions z = new Sessions(home + "-none"); Is(z.Loose(l2).Count == 2 && z.Loose(l2)[1].Count == 3, "stretches");
            Session n1 = new Session { Start = new DateTime(2026, 12, 24, 21, 0, 0).Ticks }; z.Add(n1); Is(!z.Settle(l2.Skip(1).ToList(), new DateTime(2026, 12, 25, 6, 0, 0)) && z.Settle(l2, new DateTime(2026, 12, 25, 20, 1, 0)) && n1.End == l2[1].At.Ticks && z.Of(l2[0]) == null && z.Of(l2[3]) == n1, "a session ends by itself");
            using (Tracker w = new Tracker(Path.Combine(Path.GetTempPath(), "chaoslog-none"), false)) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {  // Start was forgotten: the last two games go in when ticked, the one of yesterday never
                foreach (double back in new[] { .2, .5, 20 }) w.games.Add(new Game { At = DateTime.Now.AddHours(-back), Name = "x", Len = 100 }); w.source = Source.Seals; w.Dress(null); w.log.Add(new Session { Start = 1, End = 2, Group = "A", Name = "old" });
                foreach (bool yes in new[] { true, false }) { w.ask = 6; w.take = yes; w.Draw(g); Is(w.hits.Any(h => h.Item1 == "Include the 2 games just played"), "start: offers the games just played"); w.hits.Last(h => h.Item1 == "start in A").Item3(); Is(w.Mine().Count == (yes ? 2 : 0) && w.Only == yes, "start: games just played, " + w.Mine().Count); w.Revert(); Is(w.log.Hand.Count == 0 && w.log.All.Count == 1, "start: just played reverted"); }
            }
            // Count loot off: only the games from then on lose their loot; on again: the games after that have it. The rest stays
            string d8 = Path.Combine(Path.GetTempPath(), "chaoslog-hush"); if (Directory.Exists(d8)) Directory.Delete(d8, true); Directory.CreateDirectory(d8); string f8 = Path.Combine(d8, "chaos_loot.csv"); Func<string, string> line8 = n => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ",150,158," + n + ",300000,100.0,120.0,96,240000000,Amy\r\n";
            File.WriteAllText(f8, "2026-12-24 20:00:00,150,158,A1,300000,100.0,120.0,96,240000000,Amy\r\n");
            using (Tracker w = new Tracker(d8, false)) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {
                w.Dress(null); w.Read(); w.runs.Clear(); w.bh = "x"; w.bhCounts = true; Action<string> next8 = n => { System.Threading.Thread.Sleep(1100); File.AppendAllText(f8, line8(n)); w.looked = DateTime.Now; w.stamp = ""; w.Read(); }; Func<string> has = () => string.Join(" ", w.games.Select(q => q.Name + (q.Pct != null ? "+" : "-")));
                w.Draw(g); Is(w.Looting && w.hits.Any(h => h.Item1 == "Count loot"), "count loot: on"); w.ToggleLoot(); Is(!w.Looting && has() == "A1+", "count loot: off keeps the past, " + has()); next8("A2"); Is(has() == "A2- A1+" && w.games[0].Rate == 3000 && w.games[0].Counts, "count loot: a game while off, " + has()); w.Draw(g); w.ToggleLoot(); next8("A3"); Is(has() == "A3+ A2- A1+", "count loot: on again, " + has());
                w.ToggleLoot(); w.bh = null; Is(!w.Looting, "count loot: without BH"); w.ToggleLoot(); Is(w.silent.Last()[1] == 0, "count loot: BH is needed");
            }
            DateTime j0 = new DateTime(2026, 12, 24, 20, 0, 0); List<Game> j1 = new List<Game> { new Game { At = j0, Met = 158, Drops = 150 } }, j2 = new[] { 1, 60, -60 }.Select(m => new Game { From = Source.Runs, At = j0.AddMinutes(m == 1 ? .3 : m), Len = 200, Kills = 9 }).ToList(); List<Game> j3 = Stats.Join(j1, j2); using (Tracker w = new Tracker(d8, false)) { w.source = Source.Seals; Is(w.Cols(j2)[0].Group == "Kills" && w.Lanes(j2)[0].Name == "Kills" && w.Cols(j3)[0].Name == "loot", "count loot: old games keep their columns"); } Is(j3.Count == 3 && j3[1].Met == 158 && j3[0].Kills == 9 && j3[2].Kills == 9, "count loot: the run files stay, one game once, " + j3.Count);
            File.WriteAllText(Path.Combine(d8, "window.txt"), "0,0,660,746,0\r\nwhole=0\r\n"); Game.Whole = true; using (Tracker w = new Tracker(d8, false)) { w.Restore(); Is(Game.Whole, "xp per second: an old setting does not count"); }
            File.WriteAllText(Path.Combine(d8, "window.txt"), "0,0,660,746,0\r\nriver=1\r\n"); using (Tracker w = new Tracker(d8, false)) { w.Restore(); Is(!Game.Whole, "xp per second: chaos+river is kept"); }
            using (Tracker w = new Tracker(d8, false)) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {  // the second line: the games of the group and of the character that is shown, nobody else's; the way to the next level: the xp of the one whose level it is
                DateTime a0 = new DateTime(2026, 12, 20, 20, 0, 0); w.Dress(null); w.source = Source.Seals; w.games = Enumerable.Range(0, 40).Select(i => new Game { At = a0.AddMinutes(-4 * i), Name = "Z" + i, Who = i % 4 == 0 ? "Amy" : "Bob", Met = i == 8 ? 20 : 100, Drops = i % 4 == 0 ? 60 : 90, Xp = i % 4 == 0 ? 1000 : 9000, Secs = 100, Len = 120, Level = i % 4 == 0 ? 96 : 91, Left = 100000 }).ToList();
                w.log.Add(new Session { Start = a0.AddMinutes(-79).Ticks, End = a0.Ticks, Group = "G1", Name = "S1" }); w.rowGroup = "G1"; w.since = a0.AddMinutes(-30).Ticks;
                foreach (string[] v in new[] { new[] { "Amy", "(4)|60.0%|", "100 games to level 97 (100K xp)" }, new[] { "Bob", "(15)|90.0%|", "12 games to level 92 (100K xp)" }, new[] { "*", "(19)|83.7%|", "100 games to level 97 (100K xp)" } }) {
                    w.person = v[0]; List<string> t0 = new List<string>(); D2Font.Said = t0; w.Draw(g); D2Font.Said = null; string all0 = string.Join("|", t0); Is(all0.Contains("G1|" + v[1]) && all0.Contains(v[2]), "characters: the group line and the level of " + v[0] + ", " + all0);
                    w.rowOpen = true; t0 = new List<string>(); D2Font.Said = t0; w.Draw(g); D2Font.Said = null; w.rowOpen = false; Is(string.Join("|", t0).EndsWith("G1|" + v[1].Split((char)124)[0].Trim('(', ')') + " games"), "characters: the list says the same count for " + v[0]);
                }
            }
            using (Tracker w = new Tracker(d8, false)) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) foreach (string s in Art.Styles) {  // the four looks are buttons beside one another, clear of what follows
                string was9 = Art.Style; Art.Style = s; w.Dress(null); w.hits.Clear(); int end9 = w.DrawStyles(g); List<Rectangle> r9 = w.hits.Where(h => h.Item1.StartsWith("style ")).Select(h => h.Item2).ToList(); Art.Style = was9; w.Dress(null); Is(r9.Count == 4 && r9.All(q => q.Height == 26 && q.Right <= end9) && r9.Zip(r9.Skip(1), (p, q) => p.Right <= q.X).All(x => x), "style buttons in " + s);
            }
            // characters: read from the line, one at a time on the first page, a new game brings its own to the front; sessions keep all
            string d9 = Path.Combine(Path.GetTempPath(), "chaoslog-who"); if (Directory.Exists(d9)) Directory.Delete(d9, true); Directory.CreateDirectory(d9); string f9 = Path.Combine(d9, "chaos_loot.csv");
            File.WriteAllText(f9, "2026-12-24 20:00:00,150,158,A1,300000,100.0,120.0,96,240000000,Amy\r\n2026-12-24 20:10:00,150,158,A2,,,,,,Amy\r\n2026-12-24 20:20:00,150,158,A3,90000,100.0,120.0,80,2400000,Bob\r\n2026-12-24 20:30:00,150,158,A4\r\n2026-12-24 20:40:00,150,158,A5,90000,100.0,120.0,80,2300000,Bob\r\n");
            using (Tracker w = new Tracker(d9, false)) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {
                w.Dress(null); w.Read(); Func<string> names9 = () => string.Join(" ", w.InView().Select(q => q.Name)); w.Draw(g); Is(w.Who() == "Bob" && names9() == "A5 A3" && w.hits.Any(h => h.Item1 == "person"), "characters: the one played last, " + names9());
                w.hits.Last(h => h.Item1 == "person").Item3(); w.Draw(g); Is(string.Join(" ", w.hits.Select(h => h.Item1)) == "who Bob who Amy who * who \n", "characters: the list"); w.hits[1].Item3(); w.Draw(g); Is(!w.whoOpen && w.Who() == "Amy" && names9() == "A2 A1" && w.InView()[1].Level == 96, "characters: the next, " + names9()); w.PickWho("*"); Is(w.Who() == "" && w.InView().Count == 5, "characters: all"); w.PickWho("Bob"); Is(w.Who() == "Bob", "characters: back"); w.PickWho("Amy");
                Is(w.log.Loose(w.Listed()).Single().Count == 5 && Names(w.Listed()) == "Bob, Amy", "characters: sessions keep all"); File.AppendAllText(f9, "2026-12-24 20:50:00,150,158,A6,90000,100.0,120.0,80,2200000,Bob\r\n"); w.looked = DateTime.MinValue; w.Read(); Is(w.Who() == "Bob" && names9() == "A6 A5 A3", "characters: a new game, " + names9());
            }
            // several boxes with BH's run details: the newest game shows the main one (user), not the box that left last
            using (Tracker w = new Tracker(d9, false)) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {
                w.Dress(null); w.Read(); DateTime m0 = new DateTime(2026, 12, 25, 20, 0, 0); Func<string, int, int, string, Game> run = (who, sec, kills, name) => new Game { From = Source.Runs, At = m0.AddSeconds(sec), Len = 150, Kills = kills, Xp = 1000, Who = who, Name = name, Area = "Chaos Sanctuary" };
                w.games = new List<Game> { run("Bob", 30, 20, "M2"), run("Cid", 20, 30, "M2"), run("Amy", 0, 90, "M2"), run("Dan", -300, 200, "M1") }; Is(w.Who() == "Amy", "main box: found by its kills, " + w.Who());
                Action<string> hit = x => { w.hits.Last(h => h.Item1 == x).Item3(); w.Draw(g); }; w.Draw(g); hit("person"); hit("who \n"); Is(w.whoOpen && w.hits.Select(h => h.Item1).SequenceEqual(new[] { "main ", "main Bob", "main Cid", "main Amy", "main Dan" }), "main box: the list, " + string.Join(",", w.hits.Select(h => h.Item1)));
                hit("main Cid"); Is(!w.whoOpen && w.mainBox == "Cid" && w.Who() == "Cid", "main box: chosen, " + w.Who()); w.PickWho("Bob"); Is(w.Who() == "Bob", "main box: another one can still be looked at"); w.PickMain("Dan"); Is(w.Who() == "Amy", "main box: it was not in the newest game, " + w.Who());
                hit("person"); hit("who \n"); hit("main "); Is(w.mainBox == "" && w.Who() == "Amy", "main box: automatic again");
            }
            ChaosGame me9 = new ChaosGame(); me9.Message(new byte[] { 0x0B, 0, 7, 0, 0, 0 }, 1); byte[] p9 = new byte[26]; p9[0] = 0x59; p9[1] = 7; p9[6] = 65; p9[7] = 109; p9[8] = 121; me9.Message(p9, 2); p9 = (byte[])p9.Clone(); p9[1] = 9; p9[6] = 66; me9.Message(p9, 3); Is(me9.Who == "Amy", "characters: my own name from the server, " + me9.Who);
            // play on: soon after the last game the same session goes on, without the games played after Stop; later a new one begins
            Func<int, int, DateTime> at = (h, m) => new DateTime(2026, 12, 24, h, m, 0); List<Game> l3 = new[] { at(12, 40), at(12, 30), at(12, 10), at(12, 0) }.Select(x => new Game { At = x }).ToList(); Sessions p3 = new Sessions(Path.Combine(Path.GetTempPath(), "chaoslog-none"));
            Session s3 = new Session { Start = at(12, 0).Ticks, End = at(12, 15).Ticks, Group = "A", Name = "x" }; p3.Add(s3); Is(p3.Begin("A", l3, at(13, 0)) == s3 && s3.End == 0 && p3.Of(l3[0]) == null && p3.Of(l3[2]) == s3 && p3.Of(new Game { At = at(13, 5) }) == s3, "play on: the same session"); Is(!p3.Settle(l3, at(13, 50)), "play on: does not end at once");
            s3.End = at(12, 15).Ticks; Session s4 = p3.Begin("A", l3, at(18, 0)); Is(s4 != s3 && s3.End == at(12, 15).Ticks && s4.Group == "A" && s4.Name == "12-24 night", "play on: a new session, " + s4.Name); Session s5 = p3.Begin("", l3, at(18, 30)); Is(s5.Name == "12-24 night 2" && s5.Group == "" && s4.End == at(18, 30).Ticks - 1 && p3.Running == s5, "play on: names differ, " + s5.Name);
            Is(Sessions.Suggest(new DateTime(2026, 12, 25, 1, 0, 0)) == "12-24 night", "suggested name");
        }
        ReleaseTest(); WireTest(); Is(Art.Unreadable() == "", "hard to read: " + Art.Unreadable());
        Is(Clock(null) == "-" && Short(1234567) == "1.23M" && Clock(134.6) == "2:15", "words");
    }
    // a made-up game as packets of the network: seven monsters, one dead, three left behind (two for longer than 5.1 s, one of them seen dead again), a pet and a wall that do not count
    // faults found in the review before the release: each was seen here once
    static void ReleaseTest() {
        Func<int, int, DateTime> at = (h, m) => new DateTime(2026, 12, 20, h, m, 0); Func<int, int, Game> game = (h, m) => new Game { At = at(h, m) }; string none = Path.Combine(Path.GetTempPath(), "chaoslog-none");
        // broken numbers: no game of a hundred years, no level 150, no year 1, no 1e300 xp
        List<Game> l = Stats.Seals("0001-01-01 00:00:00,9,90,a,5,9,9,94,250\n2026-12-24 20:00:00,9,90,b,1e300,9,1e300,150,250\n2026-12-24 21:00:00,9,90,c,5,9,9,99,250"); Is(l.Count == 2 && l.All(g => g.Level == 0) && l[1].Xp == null && l[1].Len == 0, "broken lines");
        // two windows, the same second: both games are there, a parked one does not take the other out
        l = Stats.Seals("2026-12-24 20:00:00,9,90,a,5,9,9,94,250,Amy\n2026-12-24 20:00:00,8,90,a,7,9,9,94,250,Bob\n2026-12-24 20:00:00,0,90,a,0,9,9,94,250,Cid\n2026-12-24 20:00:00,10,90,a,6,9,9,94,250,Amy"); Is(l.Count == 2 && l[0].At != l[1].At && l.Single(g => g.Who == "Amy").Drops == 10, "two characters in one second");
        // Count loot heard the first game only; the next began seconds later and stays
        Func<int, int, string, Game> run = (from, to, who) => new Game { From = Source.Runs, At = at(20, 0).AddSeconds(to), Len = to - from, Kills = 9, Who = who }; Game heard = new Game { At = at(20, 0).AddSeconds(100), Met = 150, Drops = 140, Who = "Amy" };
        l = Stats.Join(new List<Game> { heard }, new List<Game> { run(0, 104, "Amy"), run(112, 260, "Amy"), run(0, 300, "Bob") }); Is(l.Count == 3 && l.Count(g => g.Kills == 9) == 2 && l.Any(g => g.Who == "Bob") && !l.Any(g => g.Len == 104), "joined: one game out, not its neighbours");
        // play on in A, then in B, then A again: the games of B stay in B
        Sessions z = new Sessions(none); List<Game> all = new List<Game>(); Session a1 = z.Begin("A", all, at(10, 0)); all.Add(game(10, 10)); Session b1 = z.Begin("B", all, at(10, 30)); all.Add(game(10, 40)); z.Begin("A", all, at(11, 0)); all.Add(game(11, 10)); z.Begin("B", all, at(11, 30)); all.Add(game(11, 40)); z.Begin("A", all, at(12, 0));
        Is(z.All.Count == 2 && string.Join("", all.Select(g => z.Of(g).Group)) == "ABAB" && z.Of(game(12, 5)) == a1, "groups in turn: " + string.Join("", all.Select(g => z.Of(g).Group)));
        // games taken out of a session and named: all of them are in the new one, the others stay
        z = new Sessions(none); all = Enumerable.Range(0, 6).Select(i => game(20, i * 5)).ToList(); Session s1 = new Session { Start = at(20, 0).Ticks, End = at(20, 25).Ticks, Name = "x" }; z.Add(s1); z.Hand[all[1].At.Ticks] = z.Hand[all[3].At.Ticks] = 0;
        List<Game> loose = z.Loose(all).Single(); Session s2 = new Session { Start = loose.Last().At.Ticks, End = loose[0].At.Ticks, Name = "y" }; z.Make(s2, loose, all); Is(string.Join("", all.Select(g => z.Of(g).Name)) == "xyxyxx", "a session of games taken out: " + string.Join("", all.Select(g => z.Of(g).Name)));
        Is(Sessions.Clean(" a|\ud83d\ude00b\ud83d") == "a\ud83d\ude00b", "a name that ends in half an emoji");
        l = Stats.Join(new List<Game> { heard }, new List<Game> { run(115, 260, "Amy") }); Is(l.Count == 2, "joined: a game begun 15 s after the pop is another one");
        // a run file with level and area; a game called "date"; games of 6 minutes have a rate too, a pause of an hour does not count
        l = Stats.Runs("Date,Time,Level,Area,Game Name,Total Kills,Seconds\n2026-12-24,20:00:00,94,The Secret Cow Level,c1,50,60\n2026-12-24,20:05:00,94,Chaos Sanctuary,date,50,60\n2026-12-24,20:10:00,94,Chaos Sanctuary,c3,50,60"); Is(l.Count == 3 && l[2].Area == "The Secret Cow Level" && !l[2].Chaos && l[0].Chaos, "run file: level beside area, a game called date");
        Is(Math.Round(Stats.PerHour(new[] { 0, 7, 14, 74, 81 }.Select(m => new Game { From = Source.Clock, At = at(10, 0).AddMinutes(m), Len = 380 })).Value, 1) == 8.6, "per hour: long games");
        // the counter: two boxes in one game, the one that met more got nothing: the other's line; the computer slept: not a second of it counts
        ChaosGame slept = new ChaosGame(); slept.Message(new byte[] { 0x15, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, 1000); slept.Tick(11000); slept.Tick(3611000); slept.Tick(3612000); Is(slept.Length == 11000, "wire: asleep, " + slept.Length);
        string d = Path.Combine(Path.GetTempPath(), "chaoslog-release"); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d);
        try {
            string csv = Path.Combine(d, "chaos_loot.csv"), choices = Path.Combine(d, "window.txt"); DateTime t = DateTime.Now; Func<double, string> line = back => t.AddMinutes(-back).ToString("yyyy-MM-dd HH:mm:ss", C) + ",150,158,A,300000,100.0,120.0,96,240000000,Amy";
            File.WriteAllLines(csv, new[] { line(90), line(60), line(30) }); File.WriteAllText(choices, "broken\r\nsince=" + t.AddMinutes(-75).Ticks + "\r\ndeleted=" + 5 + "\r\n");
            using (Tracker w = new Tracker(d, false) { shift = false }) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {
                w.Restore(); w.Dress(null); w.Read(); w.Draw(g); Is(w.Listed().Count == 2 && w.gone.Contains(5), "choices: a broken first line loses nothing");
                Action<string> hit = x => { w.hits.Last(h => h.Item1 == x || h.Item1 == "word " + x).Item3(); w.Draw(g); };
                hit("Reset data"); hit("Reset"); hit("Yes, reset"); Is(w.Listed().Count == 0, "reset"); hit("Undo reset"); Is(w.Listed().Count == 2, "undo reset: back to the reset before, not to all, " + w.Listed().Count);
                // a session with the name of a program's own word: the mouse goes over it
                w.log.Add(new Session { Start = t.AddMinutes(-70).Ticks, Name = "game night" }); w.Draw(g); foreach (var h in w.hits.ToList()) w.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, h.Item2.X + h.Item2.Width / 2, h.Item2.Y + h.Item2.Height / 2, 0));
                // the buttons of a session: grey when there is nothing to do
                Func<string, bool> works = x => w.hits.Last(h => h.Item1 == x).Item3 != null; Is(!works("Start session") && works("Stop session") && works("Change session"), "buttons: a session runs"); hit("Change session"); Is(w.ask == 6, "change: asks to which"); hit("start new"); Is(w.log.All.Count == 2 && w.log.All.Count(s => s.End == 0) == 1 && w.log.Running.Name != "game night", "change: the other one ended"); hit("Stop session"); Is(works("Start session") && !works("Stop session") && !works("Change session"), "buttons: none runs");
                // the game asked about leaves the file
                w.drop = w.games[0].At; w.ask = 3; File.WriteAllLines(csv, new[] { line(90) }); w.stamp = ""; w.Read(); w.Draw(g); Is(w.ask == 0, "delete: the game is gone already");
            }
            // BH's run files of two characters, and the clock from before: a session of one does not end because the other is looked at
            string home = Path.Combine(d, "two"), bhs = Path.Combine(home, "bh"); Directory.CreateDirectory(bhs); Func<double, string, string> ran = (back, name) => t.AddMinutes(-back).ToString("yyyy-MM-dd,HH:mm:ss", C) + "," + name + ",50,60"; string head = "Date,Time,Game Name,Total Kills,Seconds\r\n";
            File.WriteAllText(Path.Combine(bhs, "Amy.csv"), head + string.Join("\r\n", Enumerable.Range(0, 5).Select(i => ran(240 - i * 50, "a" + i))) + "\r\n"); File.WriteAllText(Path.Combine(bhs, "Bob.csv"), head + ran(600, "b") + "\r\n"); File.WriteAllText(Path.Combine(home, "game_clock.csv"), t.AddMinutes(-900).ToString("yyyy-MM-dd HH:mm:ss", C) + ",120\r\n");
            using (Tracker w = new Tracker(home, true)) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {
                w.looked = DateTime.Now.AddSeconds(4); w.source = Source.Runs; w.runs = Directory.GetFiles(bhs, "*.csv").ToList(); w.log.Add(new Session { Start = t.AddMinutes(-241).Ticks, Name = "long" }); w.Dress(null); w.Read(); w.Draw(g);
                Is(w.games.Count == 7 && w.Who() == "Amy" && w.Chars().Count == 2 && w.ByWho(w.Pool()).Count == 6, "run files: all characters and the clock, " + w.games.Count + " " + w.Who());
                w.PickWho("Bob"); w.stamp = ""; w.Read(); w.Draw(g); Is(w.log.Running != null && w.games.Count(q => w.log.Of(q) == w.log.Running) == 5 && w.ByWho(w.Pool()).Count == 2, "run files: another character ends no session");
                w.games.First(q => q.Who == "Amy" && q.From == Source.Runs).Area = "Blood Moor"; Is(w.Pool().Count == 6, "run files: a game in another place is left out");
            }
            // the tour: opens with the window until "Do not show again", five steps, nothing under it can be clicked
            string first = Path.Combine(d, "tour"); Directory.CreateDirectory(first);
            using (Tracker w = new Tracker(first, true) { shift = false }) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {
                w.Dress(null); w.Draw(g); Is(w.tour == 1 && w.hits.All(h => new[] { "Do not show again", "Skip", "Back", "Next" }.Contains(h.Item1)) && w.hits.Single(h => h.Item1 == "Back").Item3 == null, "tour: opens, and only its own buttons work");
                Action<string> hit = x => { w.hits.Last(h => h.Item1 == x).Item3(); w.Draw(g); }; hit("Next"); hit("Back"); Is(w.tour == 1, "tour: back"); for (int i = 2; i <= 5; i++) { hit("Next"); Is(w.tour == i, "tour: step " + i); } Is(w.hits.All(h => h.Item1 != "Next" && h.Item1 != "Skip"), "tour: the last step"); hit("Done"); Is(w.tour == 0 && w.hits.Count(h => h.Item1 == "Start session") == 1, "tour: done"); hit("Tips"); hit("Next"); hit("Skip"); Is(w.tour == 0, "tour: again, and out");
            }
            using (Tracker w = new Tracker(first, true)) { Is(w.tour == 1, "tour: again with the next window"); w.Dress(null); using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) w.Draw(g); w.hits.First(h => h.Item1 == "Do not show again").Item3(); }
            using (Tracker w = new Tracker(first, true)) Is(w.tour == 0 && !w.tips, "tour: not any more");
            // choices: written and read again, the same; a second write leaves the one before it
            using (Tracker w = new Tracker(d, true) { shift = false }) { w.since = 7; w.before = 6; w.gone.Clear(); w.gone.UnionWith(new long[] { 1, 2 }); w.person = "a=b"; w.mainBox = "Main-1"; w.rowGroup = "P4 River+Chaos (lvl96)"; w.silent.Clear(); w.silent.Add(new long[] { 3, 0 }); w.chart = false; Stats.Lobby = false; w.Save(); w.Save(); Stats.Lobby = true; }
            using (Tracker w = new Tracker(d, false) { shift = false }) { w.Restore(); Is(w.since == 7 && w.before == 6 && w.gone.SetEquals(new long[] { 1, 2 }) && w.person == "a=b" && w.mainBox == "Main-1" && Listener.MainBox(d) == "Main-1" && w.rowGroup == "P4 River+Chaos (lvl96)" && w.silent.Single()[0] == 3 && w.silent[0][1] == 0 && !w.chart && !Stats.Lobby && File.Exists(choices + ".bak"), "choices: the same again"); Stats.Lobby = true; }
            using (new FileStream(choices, FileMode.Open, FileAccess.Read, FileShare.None)) using (Tracker w = new Tracker(d, true) { shift = false }) { w.since = 99; w.Save(); } Is(File.ReadAllText(choices).Contains("since=7"), "choices: not read, so not written over");
            string word = Path.Combine(d, "stop.txt"); Is(!Listener.Told(word, 5), "stop: nobody said it"); File.WriteAllText(word, "5"); Is(Listener.Told(word, 5) && Listener.Told(word, 4) && !Listener.Told(word, 6), "stop: this one and those before, not the next");
            List<string> put = new List<string> { "b", "c" }; string open1 = Path.Combine(d, "put.csv"); File.WriteAllText(open1, "a"); using (new FileStream(open1, FileMode.Open, FileAccess.Read, FileShare.Read)) Is(!Listener.Put(open1, put) && put.Count == 2, "loot: the file is open elsewhere, so the line waits"); Is(Listener.Put(open1, put) && put.Count == 0 && File.ReadAllText(open1) == "a\r\nb\r\nc\r\n", "loot: written later");
            File.Delete(open1); put.Add("2026-12-24 20:00:00,9,90"); Is(Listener.Put(open1, put) && File.ReadAllText(open1) == Stats.TITLES + "\r\n2026-12-24 20:00:00,9,90\r\n" && Stats.Seals(File.ReadAllText(open1)).Count == 1, "titles: in a new file"); string titled = File.ReadAllText(open1); Stats.Title(open1); Is(File.ReadAllText(open1) == titled, "titles: once");
            File.WriteAllText(open1, "2026-12-24 20:00:00,9,90\r\n"); using (new FileStream(open1, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) Stats.Title(open1); Is(File.ReadAllText(open1).Length == 26, "titles: open elsewhere, left alone"); Stats.Title(open1); Is(File.ReadAllText(open1) == titled, "titles: on top of the lines there are"); using (Tracker w = new Tracker(d, true) { shift = false }) w.Read(); Is(File.ReadAllText(csv).StartsWith(Stats.TITLES + "\r\n2"), "titles: the program puts them");
            Is(Stats.Seals(at(20, 5).ToString("g") + ",9,90,a,5,9,9,94,250").Single().At == at(20, 5), "a file saved by Excel: " + at(20, 5).ToString("g"));
            Is(Finder.HomeFor(d, Path.Combine(d, "own")) == d && Finder.HomeFor(Path.Combine(d, "no such"), Path.Combine(d, "own")) == Path.Combine(d, "own") && Directory.Exists(Path.Combine(d, "own")), "a folder that can not be written");
        } finally { Directory.Delete(d, true); }
    }
    static void WireTest() {
        List<string> lines = new List<string>(); string main = ""; Recorder r = new Recorder(lines.Add, () => main); long now = 1000; DateTime t0 = new DateTime(2026, 1, 1); uint seq = 500; List<Tuple<uint, byte[]>> held = new List<Tuple<uint, byte[]>>(); bool hold = false; byte[] other = null;  // other: what the second box gets instead
        Action<uint, int, byte[], bool, int> ip = (s, flags, d, server, port) => { byte[] b = new byte[40 + d.Length]; b[0] = 0x45; b[2] = (byte)(b.Length >> 8); b[3] = (byte)b.Length; b[9] = 6; int o = server ? 20 : 22, m = server ? 22 : 20; b[o] = (byte)(port >> 8); b[o + 1] = (byte)port; b[m] = 200; b[24] = (byte)(s >> 24); b[25] = (byte)(s >> 16); b[26] = (byte)(s >> 8); b[27] = (byte)s; b[32] = 0x50; b[33] = (byte)flags; d.CopyTo(b, 40); for (byte box = 1; box < 3; box++) { b[m + 1] = box; if (box == 2 && other != null) other.CopyTo(b, 40); Is(Listener.Packet(r, b, b.Length, now, t0.AddMilliseconds(now)), "wire: packet"); } };  // two boxes in one game: still one line
        Action<byte[]> send = d => { if (hold) held.Add(Tuple.Create(seq, d)); else ip(seq, 0x18, d, true, 4000); seq += (uint)d.Length; };
        Action<string> msg = hex => send(hex.Split(' ').Select(x => Convert.ToByte(x, 16)).ToArray());
        Func<int, int, int, int, int, string> mon = (id, kind, x, y, mode) => string.Format("AC {0:X2} 00 00 00 {1:X2} {2:X2} {3:X2} {4:X2} {5:X2} {6:X2} 80 0E {7:X2}", id, kind & 255, kind >> 8, x & 255, x >> 8, y & 255, y >> 8, mode);
        ip(1, 0x18, new byte[] { 12, 0, 4, 1, 0, 0x52, 0x37, 0, 0x70, 0x77, 0, 0 }, false, 6113); ip(seq, 0x12, new byte[0], true, 4000); seq++; msg("AF 00");
        msg("0B 00 09 00 00 00"); now += 10; msg("15 00 09 00 00 00 40 06 40 06 01"); msg("1C 00 00 00 B0"); msg("07 40 01 40 01 6C"); msg("07 48 01 40 01 6C"); hold = true;  // Chaos rooms at 1600,1600 and 1640,1600; these come out of order
        for (int i = 1; i <= 6; i++) msg(mon(i, 310, i <= 3 ? 1650 : 1610, 1610, 1)); msg(mon(7, 362, 1610, 1612, 12)); msg(mon(20, 344, 1610, 1612, 1)); msg("7A 01 46 36 01 09 00 00 00 15 00 00 00"); msg(mon(21, 310, 1610, 1612, 1)); hold = false;
        foreach (Tuple<uint, byte[]> h in held.AsEnumerable().Reverse()) ip(h.Item1, 0x18, h.Item2, true, 4000); ip(held[0].Item1, 0x18, held[0].Item2, true, 4000);
        now += 4000; msg("0A 01 01 00 00 00"); msg("0A 01 02 00 00 00"); msg("08 48 01 40 01 6C"); now += 3000; msg("0A 01 04 00 00 00"); msg("08 40 01 40 01 6C"); now += 2500; msg("1B 10 27"); string ev = "89 0C"; msg(ev); now += 3500; r.Tick(now);
        Is(lines.Count == 1, "wire: one line, " + lines.Count); string[] v = lines[0].Split(','); Is(v[1] == "5" && v[2] == "7" && v[3] == "R7" && v[4] == "10000" && v[7] == "96", "wire: " + lines[0]);
        now += 1000; msg(mon(1, 310, 1650, 1610, 12)); ip(seq, 0x11, new byte[0], true, 4000); Is(lines.Count == 2 && lines[1].Split(',')[1] == "6" && lines[1].Split(',')[0] == v[0], "wire: found dead later"); Is(Stats.Seals(string.Join("\n", lines)).Count == 1, "wire: readable");
        // two boxes in one game: the first met one more but killed nothing, the second has the experience: its line is written
        now += 60000; ip(seq, 0x12, new byte[0], true, 4000); seq++; msg("AF 00"); msg("0B 00 09 00 00 00"); msg("15 00 09 00 00 00 40 06 40 06 01"); msg("1C 00 00 00 B0"); msg("07 40 01 40 01 6C"); msg(mon(1, 310, 1610, 1610, 1)); msg(mon(2, 310, 1610, 1610, 1));
        other = mon(2, 310, 1610, 1610, 1).Split(' ').Select(x => Convert.ToByte(x, 16)).ToArray(); msg(mon(3, 310, 1610, 1610, 1)); other = new byte[] { 0x1B, 0x10, 0x27 }; msg("1B 00 00"); other = null; msg(ev); now += 3500; r.Tick(now);
        v = lines[lines.Count - 1].Split(','); Is(lines.Count == 3 && v[2] == "2" && v[4] == "10000", "wire: the box that fought, " + lines[lines.Count - 1]);
        // two boxes that both fight, Bob beside Amy: the one that met most, or the main one (user); a main one that met nothing or did not fight does not count
        Func<string, string> named = n => "59 09 00 00 00 01 " + string.Join(" ", Encoding.ASCII.GetBytes(n.PadRight(16, '\0')).Select(x => x.ToString("X2"))) + " 00 00 00 00"; Func<string, byte[]> bytes = h => h.Split(' ').Select(x => Convert.ToByte(x, 16)).ToArray();
        foreach (string[] q in new[] { new[] { "", "Amy", "1B 10 27", "" }, new[] { "Bob", "Bob", "1B 10 27", "" }, new[] { "Cid", "Amy", "1B 10 27", "" }, new[] { "Bob", "Amy", "1B 00 00", "" }, new[] { "Bob", "Amy", "1B 10 27", "nothing" } }) {
            main = q[0]; int had = lines.Count; now += 60000; ip(seq, 0x12, new byte[0], true, 4000); seq++; msg("AF 00"); msg("0B 00 09 00 00 00"); other = bytes(named("Bob")); msg(named("Amy")); other = null; msg("15 00 09 00 00 00 40 06 40 06 01"); msg("1C 00 00 00 B0"); msg("07 40 01 40 01 6C");
            byte[] mule = bytes(mon(1, 344, 1610, 1610, 1)); if (q[3] != "") other = mule; msg(mon(1, 310, 1610, 1610, 1)); other = mule; msg(mon(2, 310, 1610, 1610, 1)); other = bytes(q[2]); msg("1B 10 27"); other = null; msg(ev); now += 3500; r.Tick(now);
            Is(lines.Count == had + 1 && lines[had].Split(',')[9] == q[1], "wire: main box " + q[0] + ", " + q[2] + q[3] + ": " + lines[lines.Count - 1]);
        }
        Is(string.Join(" ", r.Boxes.OrderBy(x => x)) == "Amy Bob", "wire: the boxes seen");
    }
    // a style changes the looks only: every style must write the same words and numbers (user). A text that was cut to its room ends in "..." and is left out
    // a word is as wide as it is drawn: a hidden margin puts every centred word and every column beside its place
    static void Measured(string style) { foreach (D2Font f in new[] { Art.Text, Art.Small, Art.Big, Art.Head, Art.Title }) { int one = f.Width("Tips"), two = f.Width("TipsTips"); Is(Math.Abs(two - 2 * one) <= 2, "style " + style + ": hidden margin in a word, " + one + " and " + two); } }
    void Lined(string style) {
        Func<string, Rectangle> at = x => { Tuple<string, Rectangle, Action> h = hits.LastOrDefault(q => q.Item1 == x); return h == null ? Rectangle.Empty : h.Item2; };
        foreach (string[] q in new[] { new[] { "Start session", "Stop session", "Change session" }, new[] { "Session data", "Open data", "Reset data" } }) { Rectangle big = at(q[0]), one = at(q[1]), two = at(q[2]) == Rectangle.Empty ? at("Undo reset") : at(q[2]); if (big == Rectangle.Empty) continue; Is(one.X == big.X && two.Right == big.Right && one.Right < two.X, "style " + style + ": the buttons under " + q[0] + " are not as wide as it"); }
    }
    void SameInEveryStyle() {
        string was = Art.Style, first = null, art = find.Art(); using (Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppRgb)) using (Graphics g = Graphics.FromImage(b)) foreach (string s in Art.Styles) {
            Art.Style = s; Dress(art); Measured(s); if (page == 0 && ask == 0 && tour == 0) { Draw(g); Lined(s); } D2Font.Said = new List<string>(); Draw(g); string said = string.Join("|", D2Font.Said.Where(x => !x.EndsWith("...")).Distinct()); D2Font.Said = null;
            if (first == null) first = said; Is(said == first && said.Length > 100, "style " + s + " shows other data: " + string.Join(", ", said.Split((char)124).Except(first.Split((char)124)).Concat(first.Split((char)124).Except(said.Split((char)124))).Take(4)));
            int now = ask; if (page == 0) foreach (int q in new[] { 1, 2 }) { ask = q; Draw(g); Is(askWide <= 326, "style " + s + ": question " + q + " is wider than its box: " + askWide); } ask = now;
        }
        Art.Style = was; Dress(art);
    }
    static int Picture(string[] a) {
        Func<string, string> opt = k => a.Where(x => x.StartsWith(k + "=")).Select(x => x.Substring(k.Length + 1)).FirstOrDefault(); Game.Whole = !a.Contains("river"); Stats.Lobby = !a.Contains("ingame");
        using (Tracker t = new Tracker(Path.GetFullPath(a[1]), false)) using (Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppRgb)) {
            if (opt("style") != null) Art.Style = opt("style"); t.find.Folder = a.Length > 3 && Directory.Exists(a[3]) ? a[3] : null; System.Diagnostics.Stopwatch s = System.Diagnostics.Stopwatch.StartNew(); t.Dress(a.Contains("plain") ? null : t.find.Art()); long load = s.ElapsedMilliseconds;
            if (opt("tour") != null) t.tour = int.Parse(opt("tour")); if (a.Contains("settings")) t.Restore(); if (opt("person") != null) t.person = opt("person"); t.Read(); if (opt("person") != null) t.person = opt("person"); t.page = int.Parse(opt("page") ?? "0"); if (opt("open") != null) t.open = t.log.All[int.Parse(opt("open"))]; if (opt("scroll") != null) t.scroll = int.Parse(opt("scroll")); if (opt("wide") != null) t.wide = opt("wide"); if (a.Contains("undo")) t.undo.Push(Tuple.Create("moved Evening MF from Casual MF to Night with the very long name for two lines", t.State(), "")); if (opt("drag") != null) { t.dragKey = opt("drag"); t.dragging = true; t.mouse = new Point(300, 225); }  t.ask = a.Contains("ask3") ? 3 : a.Contains("ask2") ? 2 : a.Contains("ask") ? 1 : 0; if (a.Contains("add")) t.game = null; if (a.Contains("count")) { t.counter = System.Diagnostics.Process.GetCurrentProcess(); t.heard = "on, waiting for a game"; t.TopMost = true; } if (a.Contains("only")) t.only = true; t.hot = opt("hot") ?? ""; if (a.Contains("who")) t.whoOpen = true; if (a.Contains("main")) t.whoOpen = t.mainList = true; if (a.Contains("row")) t.rowOpen = true; if (opt("line") != null) t.rowGroup = opt("line"); if (a.Contains("made")) t.log.Made.Add("Boss runs"); if (a.Contains("newgroup")) { t.oldGroup = ""; t.Rename(new Session { Start = 1, End = 1 }, false); } if (a.Contains("groups")) foreach (string k in t.log.Groups) t.opened.Add(k); if (a.Contains("start")) t.ask = 6; if (a.Contains("name")) { t.Rename(t.log.All[0], false); t.listOpen = true; } if (opt("over") != null) t.over = t.drop = t.Listed().Where(q => q.Counts).ElementAt(int.Parse(opt("over"))).At;
            using (Graphics g = Graphics.FromImage(b)) { t.Draw(g); s.Restart(); t.Draw(g); }
            if (a.Contains("say")) using (Graphics g = Graphics.FromImage(b)) { D2Font.Said = new List<string>(); t.Draw(g); File.WriteAllLines(a[2] + ".say", D2Font.Said); D2Font.Said = null; }
            b.Save(a[2], ImageFormat.Png); File.WriteAllText(a[2] + ".txt", "native " + Art.Native + ", art " + load + " ms, draw " + s.ElapsedMilliseconds + " ms, " + t.source + " " + t.games.Count + " games, BH " + (t.bh == null ? "none" : t.bhCounts ? "counts itself" : "found") + ", notes end " + t.Foot + " of " + (H - 90));
            // every game that is both in the chart and in the list must light in both: its name is a hit twice
            if (t.page == 0) Is(t.InView().Take(Stats.SHOWN).Where(q => q.Counts).All(q => t.ask > 0 || t.tour > 0 || t.whoOpen || t.rowOpen || t.hits.Count(h => h.Item1 == "game" + q.At.Ticks) == 2), "chart and list do not agree");
            // the mouse on a game, in the chart or in the list, picks that game; beside them none
            if (t.page == 0) foreach (var h in t.hits.Where(h => h.Item1.StartsWith("game")).ToList()) { t.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, h.Item2.X + h.Item2.Width / 2, h.Item2.Y + h.Item2.Height / 2, 0)); DateTime? at = t.over; Is(at != null && "game" + at.Value.Ticks == h.Item1, "mouse on " + h.Item1); }
            t.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, 100, 382, 0)); Is(t.over == null, "mouse beside the games");
            if (t.page <= 0) t.SameInEveryStyle();
            if (t.page > 0 && Art.TitleAt.X >= 0) { Rectangle r = t.hits.Single(h => h.Item1 == "Readme").Item2; Is(r.X > Art.TitleAt.X + Art.Title.Width("Chaos Log") / 2 || r.Y >= Art.TitleAt.Y + 20, "Readme: over the title, " + r); }
            Is(t.page <= 0 || t.Foot <= H - 90, "notes page " + t.page + " is too long: " + t.Foot);
        }
        return 0;
    }

    // --fuzz <seed> <steps>: a player who clicks anywhere, with files as bad as they come; the rules must hold after every step
    static string Junk(Random r) { string[] w = { "", " ", "game 1", "tick", "rowg", "a|b=c", "Night", "night", "\u6df7\u6c8c", "&&", "word", "x\ty", "-", "All games", "pick ", new string('W', 24), "\ud83d\ude00", "P4 River+Chaos (lvl96)" }; return w[r.Next(w.Length)] + (r.Next(3) == 0 ? "" + r.Next(9) : ""); }
    static string JunkLine(Random r, DateTime t, bool broken) {
        int met = r.Next(6) == 0 ? r.Next(1, 50) : r.Next(100, 300), secs = r.Next(40, 200); string[] who = { "Amy", "Bob", "", "Cid" };
        string[] p = { t.ToString("yyyy-MM-dd HH:mm:ss", C), (met - r.Next(met / 4 + 1)).ToString(), met.ToString(), Junk(r).Replace(',', ' '), r.Next(12) == 0 ? "" : (r.Next(1000, 600000)).ToString(), secs + ".0", (secs + r.Next(60)) + ".0", r.Next(80, 100).ToString(), r.Next(0, 200000000).ToString(), who[r.Next(4)] };
        if (broken) { string[] bad = { "", "-1", "1e300", "NaN", "abc", "999999999999", "0001-01-01 00:00:00", "9999-12-31 23:59:59", "\u0661", "\"", "0" }; p[r.Next(10)] = bad[r.Next(bad.Length)]; }
        string s = string.Join(",", p.Take(broken && r.Next(3) == 0 ? r.Next(10) : 10)); return broken && r.Next(4) == 0 ? s.Substring(0, r.Next(s.Length + 1)) : s;
    }
    static void Fuzz(int seed, int steps) {
        Random r = new Random(seed); string d = Path.Combine(Path.GetTempPath(), "chaoslog-fuzz" + seed), f = Path.Combine(d, "chaos_loot.csv"); if (Directory.Exists(d)) Directory.Delete(d, true); Directory.CreateDirectory(d); string did = "start";
        try {
            DateTime t = DateTime.Now.AddDays(-r.Next(1, 6)); List<string> l = new List<string>(); for (int i = r.Next(3) == 0 ? r.Next(3) : r.Next(200); i > 0 && t < DateTime.Now; i--) { l.Add(JunkLine(r, t, r.Next(8) == 0)); if (r.Next(20) > 0) t = t.AddSeconds(r.Next(100, 400)); if (r.Next(25) == 0) t = t.AddHours(r.Next(1, 20)); }
            File.WriteAllLines(f, l, new UTF8Encoding(false)); if (r.Next(3) == 0) File.WriteAllLines(Path.Combine(d, "sessions.txt"), new[] { "s|1|-5|0|a|b", "s|x", "g|1|1", "n|", "s|2|" + DateTime.Now.AddDays(-2).Ticks + "|" + DateTime.Now.AddDays(-1).Ticks + "|Night|game 7", "", "s|3|99999999999999999999|0|a|b" });
            Style(r); using (Tracker w = new Tracker(d, false) { shift = false }) using (Bitmap bm = new Bitmap(W, H)) using (Graphics g = Graphics.FromImage(bm)) {
                w.Dress(null); Action read = () => { w.stamp = ""; w.looked = DateTime.Now; w.Read(); }; w.Read(); w.runs.Clear(); w.bh = r.Next(3) == 0 ? null : "x"; w.bhCounts = true; read(); w.Draw(g);
                Func<Dictionary<long, int>> owners = () => w.Pool().ToDictionary(q => q.At.Ticks, q => { Session s = w.log.Of(q); return s == null ? 0 : s.Id; });
                for (int n = 0; n < steps; n++) {
                    Dictionary<long, int> was = owners(); List<string> state = w.State(); int undos = w.undo.Count, ask = w.ask; did = "";
                    switch (r.Next(12)) {
                        case 0: did = "a new game"; File.AppendAllText(f, JunkLine(r, DateTime.Now.AddSeconds(r.Next(-400, 1)), r.Next(5) == 0) + "\r\n", new UTF8Encoding(false)); read(); if (w.log.Settle(w.games, DateTime.Now)) did += ", session over"; break;
                        case 1: did = "wheel"; w.OnMouseWheel(new MouseEventArgs(MouseButtons.None, 0, 300, 300, r.Next(2) == 0 ? 120 : -120)); break;
                        case 2: did = "escape"; if (r.Next(3) == 0) w.OnKeyDown(new KeyEventArgs(Keys.Escape)); break;
                        case 3: did = "revert"; if (undos > 0 && w.ask == 0) { List<string> back = w.undo.Peek().Item2; w.Revert(); Is(w.State().SequenceEqual(back), "revert: not as it was"); } break;
                        case 4: did = "shift"; w.shift = r.Next(3) == 0; break;
                        default:
                            if (w.ask == 4) { w.nameBox.Text = Junk(r); w.groupBox.Text = Junk(r); }
                            var real = w.hits.Where(h => h.Item1 != "close" && h.Item1 != "Change folder" && h.Item1 != "Add folder" && h.Item1 != "Open data").ToList(); if (real.Count == 0) break; var one = real[r.Next(real.Count)]; Point p = new Point(one.Item2.X + r.Next(one.Item2.Width), one.Item2.Y + r.Next(one.Item2.Height)); var on = w.At(p); if (on == null || !real.Contains(on)) break;
                            MouseButtons b = r.Next(4) == 0 ? MouseButtons.Right : MouseButtons.Left; if (b == MouseButtons.Left && on.Item3 == null) { w.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, p.X, p.Y, 0)); did = "over " + on.Item1; break; }
                            did = b + " " + on.Item1; w.OnMouseMove(new MouseEventArgs(MouseButtons.None, 0, p.X, p.Y, 0)); w.Draw(g); w.OnMouseDown(new MouseEventArgs(b, 1, p.X, p.Y, 0)); if (w.dragKey != "" && r.Next(2) == 0) { p = new Point(r.Next(W), r.Next(H)); did += " dragged"; w.OnMouseMove(new MouseEventArgs(b, 0, p.X, p.Y, 0)); w.Draw(g); } w.OnMouseUp(new MouseEventArgs(b, 1, p.X, p.Y, 0)); break;
                    }
                    w.Draw(g); if (r.Next(15) == 0) { Style(r); w.Dress(null); w.Draw(g); }
                    // the rules
                    Dictionary<long, int> now = owners(); List<Game> pool = w.Pool(); Is(pool.Select(q => q.At).Distinct().Count() == pool.Count, "two games with one time"); bool lob = Stats.Lobby; List<Game> timed = pool.Where(q => q.Len > 0).ToList(); Stats.Lobby = true; double? with1 = Stats.PerHour(timed); Stats.Lobby = false; double? only1 = Stats.PerHour(timed); Stats.Lobby = lob; Is((with1 ?? 0) <= (only1 ?? 0) + 1e-9, "per hour: less without the lobby, " + with1 + " " + only1);
                    bool picks = did.Contains("tick") || did.StartsWith("revert") || did == "Left Revert change" || did.Contains("Delete") || did.StartsWith("a new game"); if (!picks) foreach (var o in was) { int x; if (o.Value != 0 && now.TryGetValue(o.Key, out x)) Is(x == o.Value, "a game changed its session: " + o.Value + " to " + x); }
                    if (did == "Left Revert change") Is(w.undo.Count == undos - 1, "revert: one step"); else if (!w.State().SequenceEqual(state) && !did.Contains("session over") && did != "revert") Is(w.undo.Count == undos + 1 && w.undo.Peek().Item2.SequenceEqual(state), "a change that can not be reverted");
                    Is(w.log.All.Count(s => s.End == 0) <= 1, "two sessions running"); Is(w.log.All.Select(s => s.Id).Distinct().Count() == w.log.All.Count, "two sessions with one number");
                    if (did.Contains("rowl") && did.EndsWith("dragged") && w.undo.Count > undos || did.EndsWith(" Save") && w.undo.Count > undos && w.undo.Peek().Item1.StartsWith("made the session")) { int id = w.log.All.Last().Id; Is(now.Values.Count(x => x == id) > 0, "a session made of games has none"); }
                    int sum = w.log.Groups.Sum(k => pool.Count(q => { Session s = w.log.Of(q); return s != null && s.Group == k; })) + pool.Count(q => { Session s = w.log.Of(q); return s != null && s.Group == ""; }) + pool.Count(q => w.log.Of(q) == null); Is(sum == pool.Count, "groups do not add up");
                    if (n % 10 == 0) { Sessions copy = new Sessions(d + "-none"); copy.Put(w.log.Lines()); foreach (Game q in pool) { Session s = copy.Of(q); Is((s == null ? 0 : s.Id) == now[q.At.Ticks], "sessions.txt: not the same after reading"); } }
                    foreach (Col c in w.Cols(pool)) foreach (Cell e in new[] { c.Mean(w.InView()), c.Best(w.InView()) }.Concat(w.InView().Take(10).Select(c.One))) Is(!e.Text.Contains("NaN") && !e.Text.Contains("Infinity") && !e.Text.Contains("\u221e"), "not a number: " + c.Name);
                }
            }
        } catch (Exception e) { throw new Exception("seed " + seed + ", after " + did + ": " + e); } finally { Directory.Delete(d, true); }
    }
    static void Style(Random r) { Art.Style = Art.Styles[r.Next(4)]; }
}
