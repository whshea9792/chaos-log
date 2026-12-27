// Sessions (user 2026-12-26): a name for a stretch of games, and groups of sessions, to compare how well they went.
// A session is a time, from its start to its end; only single games that were put in or taken out by hand are written down. File: sessions.txt.
// A group is a word on its sessions; one that was made by itself is written down too (n|name), so it can be empty.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

class Session { public int Id; public long Start, End; public string Group = "", Name = ""; }  // ticks; End 0 = running

class Sessions {
    public static readonly long BREAK = TimeSpan.FromHours(3).Ticks;  // so long without a game: another stretch, and the end of a session that was not stopped
    readonly string file; bool sick; public readonly List<Session> All = new List<Session>(); public readonly List<string> Made = new List<string>(); public readonly Dictionary<long, int> Hand = new Dictionary<long, int>();  // game -> session, 0 = in none
    public Sessions(string home) {
        file = Path.Combine(home, "sessions.txt"); if (!File.Exists(file)) return;
        try { Put(File.ReadAllLines(file)); } catch (Exception) { sick = true; }  // can not be read now: never written over
    }
    static bool Real(long t) { return t >= 0 && t <= DateTime.MaxValue.Ticks; }
    public void Put(IEnumerable<string> lines) {
        All.Clear(); Hand.Clear(); Made.Clear();
        foreach (string l in lines) {
            string[] p = l.Split(new[] { '|' }, 6); Session s = new Session(); long t; int id;
            if (p[0] == "s" && p.Length == 6 && int.TryParse(p[1], out s.Id) && long.TryParse(p[2], out s.Start) && long.TryParse(p[3], out s.End) && Real(s.Start) && (s.End == 0 || Real(s.End))) { s.Group = p[4]; s.Name = p[5]; All.Add(s); }
            if (p[0] == "n" && p.Length == 2 && p[1] != "" && !Made.Contains(p[1])) Made.Add(p[1]);
            if (p[0] == "g" && p.Length == 3 && long.TryParse(p[1], out t) && int.TryParse(p[2], out id)) Hand[t] = id;
        }
    }
    public List<string> Lines() { return All.Select(s => string.Join("|", "s", s.Id, s.Start, s.End, s.Group, s.Name)).Concat(Made.Select(n => "n|" + n)).Concat(Hand.Select(h => "g|" + h.Key + "|" + h.Value)).ToList(); }
    public void Save() {
        if (sick) return;
        try { Finder.Write(file, Lines()); } catch (Exception) { }  // the next change writes all of it again
    }
    public static string Clean(string s) { return new string(System.Text.Encoding.UTF8.GetString(System.Text.Encoding.UTF8.GetBytes(s)).Where(c => c != '|' && c >= 32 && c != 0xFFFD).ToArray()).Trim(); }  // through UTF-8: half an emoji, cut at the longest name, can not be written to a file
    public Session Running { get { return All.FirstOrDefault(s => s.End == 0); } }
    public List<string> Groups { get { return Made.Where(n => All.All(s => s.Group != n)).Reverse().Concat(All.Where(s => s.Group != "").GroupBy(s => s.Group).OrderByDescending(g => g.Max(s => s.Start)).Select(g => g.Key)).ToList(); } }  // the empty ones first, then the one played last
    public void Regroup(string was, string now) { foreach (Session s in All.Where(s => s.Group == was)) s.Group = now; int i = Made.IndexOf(was); if (i >= 0) Made.RemoveAt(i); if (i >= 0 && now != "" && !Made.Contains(now)) Made.Insert(i, now); }  // now "" = the group is gone, its sessions stay
    public Session Of(Game g) {
        long t = g.At.Ticks; int id; if (Hand.TryGetValue(t, out id)) return All.FirstOrDefault(s => s.Id == id);
        return All.Where(s => t >= s.Start && (s.End == 0 || t <= s.End)).OrderByDescending(s => s.Start).FirstOrDefault();
    }
    public void Add(Session s) { s.Id = All.Select(x => x.Id).DefaultIfEmpty(0).Max() + 1; All.Add(s); }
    public void Remove(Session s) { All.Remove(s); foreach (long t in Hand.Where(h => h.Value == s.Id).Select(h => h.Key).ToList()) Hand.Remove(t); }
    // a change of the times: games that were in a session stay in it, whatever the new times cover
    public void Keep(List<Game> games, Action change) {
        List<Session> was = games.Select(Of).ToList(); change();
        for (int i = 0; i < was.Count; i++) if (was[i] != null && Of(games[i]) != was[i] && All.Contains(was[i])) Hand[games[i].At.Ticks] = was[i].Id;
    }
    // games that are in none become a session, all of them and no others
    public void Make(Session s, List<Game> of, List<Game> games) { Keep(games, () => Add(s)); foreach (Game g in of) if (Of(g) != s) Hand[g.At.Ticks] = s.Id; }
    // a session nobody stopped ends at its last game before a long break
    public bool Settle(List<Game> games, DateTime now) {
        Session s = Running; if (s == null) return false; long last = s.Start;
        foreach (long t in games.Select(g => g.At.Ticks).Where(t => t >= s.Start).OrderBy(t => t).Concat(new[] { now.Ticks })) { if (t - last > BREAK) { s.End = last; return true; } last = t; }
        return false;
    }
    // play on in a group: its last session goes on when it is not long over, else a new one begins, named after the day. Group "" = a new one in no group
    public Session Begin(string group, List<Game> games, DateTime now) {
        Session s = Running; if (s != null) s.End = now.Ticks - 1; s = group == "" ? null : All.Where(x => x.Group == group).OrderByDescending(x => x.Start).FirstOrDefault();
        if (s != null) {
            long end = s.End; List<long> between = games.Where(g => g.At.Ticks > end && Of(g) == null).Select(g => g.At.Ticks).ToList(); Keep(games, () => s.End = 0);
            if (!Settle(games, now.AddHours(1))) { foreach (long t in between) Hand[t] = 0; return s; }  // an hour to spare, or it would end before its next game; games played after Stop stay outside
            s.End = end;
        }
        s = new Session { Start = now.Ticks, Group = group, Name = Fresh(now) }; Add(s); return s;
    }
    public string Fresh(DateTime at) { string n = Suggest(at), k = n; for (int i = 2; All.Any(s => s.Name == k); i++) k = n + " " + i; return k; }
    // games in no session, cut at the long breaks; newest first
    public List<List<Game>> Loose(List<Game> games) {
        List<List<Game>> l = new List<List<Game>>();
        foreach (Game g in games.OrderByDescending(x => x.At)) if (Of(g) == null) { if (l.Count == 0 || l[l.Count - 1].Last().At.Ticks - g.At.Ticks > BREAK) l.Add(new List<Game>()); l[l.Count - 1].Add(g); }
        return l;
    }
    public static string Suggest(DateTime first) { int h = first.Hour; return first.AddHours(-6).ToString("MM-dd", System.Globalization.CultureInfo.InvariantCulture) + (h < 6 || h >= 18 ? " night" : h < 12 ? " morning" : " afternoon"); }
}
