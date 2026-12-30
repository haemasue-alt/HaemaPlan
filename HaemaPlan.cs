// HaemaPlan - a floor-plan style folder launcher (WPF, .NET Framework 4.x, C# 5)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using IOPath = System.IO.Path;

[assembly: System.Reflection.AssemblyTitle("HaemaPlan")]
[assembly: System.Reflection.AssemblyProduct("HaemaPlan floor plan launcher")]

namespace HaemaPlan
{
    // ------------------------------------------------------------------ model
    class Item { public string Name = ""; public string Path = ""; }

    class Room
    {
        public string Name = "새 방";
        public string Color = "peach";
        public string Decor = "desk";
        public double Width = 1.0;
        public List<Item> Items = new List<Item>();
    }

    // a coworker who walks around the plan
    class Person
    {
        public string Name = "동료", Room = "", Hair = "short", Outfit = "shirt", Color = "", Item = "", Habit = "desk", Break = "coffee";
        public bool Glasses;
        public double BreakEvery = 60, BreakFor = 5;      // minutes
    }

    // one line of the checklist
    class Todo { public string Text = ""; public bool Done; }

    class Row
    {
        public double Height = 1.0;
        public List<Room> Rooms = new List<Room>();
    }

    class Plan
    {
        public string Title = "서버 평면도";
        public double Left = double.NaN, Top = double.NaN, Width = 1260, Height = 840;
        public bool Pinned, Maximized, Hidden, Cat = true, AutoUpdate = true;     // Hidden: put away in the notification area
        public double Opacity = 1.0;
        public bool Background = true, AutoStart;
        public string RideHome = "", RideAt = "", CatName = "";   // somebody goes home at that time on the cat's back; what the cat is called
        public string Visitor = "", VisitTo = "";       // once a day a little visitor drops in on one of the people (a kiss on the cheek, then off again)
        public string Lunch = "", LunchRoom = "";       // "11:30-12:00": everybody eats together then; the room is chosen when empty
        public string Me = "";                          // the character that is me: notes can only be left on that one
        public bool MeAsked;                            // asked once at the start already
        public bool Mono;                               // rooms, folders and halls in shades of grey (the people and the cat keep their colours)
        public string NoteShare = "";                   // a folder everybody can reach (a server share) or a web app address: the notes on the characters are kept there for all to see
        public string UpdateShare = "";                 // a server folder with HaemaPlan.exe and version.txt: updates come from there too (when GitHub cannot be reached)
        public string NoteKey = "";                     // with a folder: the notes are kept encrypted with this, one file a day
        public bool Coffee = true, Study = true;        // coffee together now and then (more often on Wednesdays and Thursdays); on Thursdays the lunch hour is a study group
        public List<Person> People = new List<Person>();
        public List<Todo> Todo = new List<Todo>();
        public bool TodoShown;
        public List<Row> Rows = new List<Row>();
    }

    // ------------------------------------------------------------------ storage
    static class Store
    {
        public static string FilePath;

        static object Get(IDictionary<string, object> d, string k)
        {
            object v;
            return d != null && d.TryGetValue(k, out v) ? v : null;
        }
        static string S(IDictionary<string, object> d, string k, string def)
        {
            object v = Get(d, k);
            return v == null ? def : Convert.ToString(v, CultureInfo.InvariantCulture);
        }
        static double N(IDictionary<string, object> d, string k, double def)
        {
            object v = Get(d, k);
            if (v == null) return def;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { return def; }
        }
        static bool B(IDictionary<string, object> d, string k, bool def)
        {
            object v = Get(d, k);
            return v is bool ? (bool)v : def;
        }
        static IEnumerable<object> A(IDictionary<string, object> d, string k)
        {
            object v = Get(d, k);
            var e = v as IEnumerable;
            if (e == null || v is string) return new object[0];
            return e.Cast<object>();
        }
        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

        public static Plan Load()
        {
            if (!File.Exists(FilePath)) return null;
            return Parse(File.ReadAllText(FilePath, Encoding.UTF8));
        }

        public static Plan Parse(string text)
        {
            var ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            var root = ser.DeserializeObject(text) as IDictionary<string, object>;
            if (root == null) return null;
            var p = new Plan();
            p.Title = S(root, "title", p.Title);
            p.Cat = B(root, "cat", true);
            p.AutoUpdate = B(root, "autoUpdate", true);
            p.Background = B(root, "background", true);
            p.AutoStart = B(root, "autoStart", false);
            p.Lunch = S(root, "lunch", "").Trim();
            p.Visitor = S(root, "visitor", "").Trim();
            p.RideHome = S(root, "rideHome", "").Trim();
            p.RideAt = S(root, "rideAt", "").Trim();
            p.CatName = S(root, "catName", "").Trim();
            p.VisitTo = S(root, "visitTo", "").Trim();
            p.LunchRoom = S(root, "lunchRoom", "").Trim();
            p.Coffee = B(root, "coffeeTime", true);
            p.NoteShare = S(root, "noteShare", "").Trim();
            p.NoteKey = S(root, "noteKey", "").Trim();
            p.UpdateShare = S(root, "updateShare", "").Trim();
            p.Mono = B(root, "mono", false);
            p.Me = S(root, "me", "").Trim();
            p.MeAsked = B(root, "meAsked", false);
            p.Study = B(root, "thursdayStudy", true);
            foreach (object po in A(root, "people"))
            {
                var pd = po as IDictionary<string, object>;
                if (pd == null || p.People.Count >= 6) continue;
                var who = new Person();
                who.Name = S(pd, "name", who.Name);
                who.Room = S(pd, "room", "");
                who.Hair = S(pd, "hair", who.Hair);
                who.Glasses = B(pd, "glasses", false);
                who.Outfit = S(pd, "outfit", who.Outfit);
                who.Color = S(pd, "color", "");
                who.Item = S(pd, "item", "");
                who.Habit = S(pd, "habit", who.Habit);
                who.Break = S(pd, "break", who.Break);
                who.BreakEvery = Clamp(N(pd, "breakEvery", 60), 1, 1440);
                who.BreakFor = Clamp(N(pd, "breakFor", 5), 0.2, 600);
                p.People.Add(who);
            }
            p.TodoShown = B(root, "todoShown", false);
            foreach (object to in A(root, "todo"))
            {
                var td = to as IDictionary<string, object>;
                if (td == null || p.Todo.Count >= 200) continue;
                string what = S(td, "text", "").Trim();
                if (what.Length > 0) p.Todo.Add(new Todo { Text = what, Done = B(td, "done", false) });
            }
            var win = Get(root, "window") as IDictionary<string, object>;
            if (win != null)
            {
                p.Left = N(win, "left", double.NaN);
                p.Top = N(win, "top", double.NaN);
                p.Width = Clamp(N(win, "width", p.Width), 760, 6000);
                p.Height = Clamp(N(win, "height", p.Height), 480, 4000);
                p.Pinned = B(win, "pinned", false);
                p.Maximized = B(win, "maximized", false);
                p.Hidden = B(win, "hidden", false);
                p.Opacity = Clamp(N(win, "opacity", 1), 0.3, 1);
            }
            foreach (object ro in A(root, "rows"))
            {
                var rd = ro as IDictionary<string, object>;
                if (rd == null) continue;
                var row = new Row();
                row.Height = Clamp(N(rd, "height", 1), 0.4, 4);
                foreach (object mo in A(rd, "rooms"))
                {
                    var md = mo as IDictionary<string, object>;
                    if (md == null) continue;
                    var room = new Room();
                    room.Name = S(md, "name", room.Name);
                    room.Color = S(md, "color", room.Color);
                    room.Decor = S(md, "decor", room.Decor);
                    room.Width = Clamp(N(md, "width", 1), 0.4, 4);
                    foreach (object io in A(md, "items"))
                    {
                        var idd = io as IDictionary<string, object>;
                        if (idd == null) continue;
                        string path = S(idd, "path", "");
                        if (path.Length == 0) continue;
                        room.Items.Add(new Item { Name = S(idd, "name", PathInfo.DefaultName(path)), Path = path });
                    }
                    row.Rooms.Add(room);
                }
                if (row.Rooms.Count > 0) p.Rows.Add(row);
            }
            return p;
        }

        static string Q(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
        static string Num(double v)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return "null";
            return Math.Round(v, 2).ToString("0.##", CultureInfo.InvariantCulture);
        }

        public static void Save(Plan p)
        {
            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"title\": ").Append(Q(p.Title)).Append(",\n");
            sb.Append("  \"cat\": ").Append(p.Cat ? "true" : "false").Append(",\n");
            sb.Append("  \"autoUpdate\": ").Append(p.AutoUpdate ? "true" : "false").Append(",\n");
            sb.Append("  \"background\": ").Append(p.Background ? "true" : "false").Append(",\n");
            sb.Append("  \"autoStart\": ").Append(p.AutoStart ? "true" : "false").Append(",\n");
            sb.Append("  \"lunch\": ").Append(Q(p.Lunch)).Append(",\n");
            sb.Append("  \"lunchRoom\": ").Append(Q(p.LunchRoom)).Append(",\n");
            sb.Append("  \"visitor\": ").Append(Q(p.Visitor)).Append(",\n");
            sb.Append("  \"rideHome\": ").Append(Q(p.RideHome)).Append(",\n");
            sb.Append("  \"rideAt\": ").Append(Q(p.RideAt)).Append(",\n");
            sb.Append("  \"catName\": ").Append(Q(p.CatName)).Append(",\n");
            sb.Append("  \"visitTo\": ").Append(Q(p.VisitTo)).Append(",\n");
            sb.Append("  \"me\": ").Append(Q(p.Me)).Append(",\n");
            sb.Append("  \"meAsked\": ").Append(p.MeAsked ? "true" : "false").Append(",\n");
            sb.Append("  \"mono\": ").Append(p.Mono ? "true" : "false").Append(",\n");
            sb.Append("  \"noteShare\": ").Append(Q(p.NoteShare)).Append(",\n");
            sb.Append("  \"noteKey\": ").Append(Q(p.NoteKey)).Append(",\n");
            sb.Append("  \"updateShare\": ").Append(Q(p.UpdateShare)).Append(",\n");
            sb.Append("  \"coffeeTime\": ").Append(p.Coffee ? "true" : "false").Append(",\n");
            sb.Append("  \"thursdayStudy\": ").Append(p.Study ? "true" : "false").Append(",\n");
            sb.Append("  \"people\": [");
            for (int i = 0; i < p.People.Count; i++)
            {
                Person w = p.People[i];
                sb.Append("\n    { \"name\": ").Append(Q(w.Name)).Append(", \"room\": ").Append(Q(w.Room))
                  .Append(", \"hair\": ").Append(Q(w.Hair)).Append(", \"glasses\": ").Append(w.Glasses ? "true" : "false")
                  .Append(", \"outfit\": ").Append(Q(w.Outfit)).Append(", \"color\": ").Append(Q(w.Color))
                  .Append(", \"item\": ").Append(Q(w.Item)).Append(", \"habit\": ").Append(Q(w.Habit))
                  .Append(", \"break\": ").Append(Q(w.Break)).Append(", \"breakEvery\": ").Append(Num(w.BreakEvery))
                  .Append(", \"breakFor\": ").Append(Num(w.BreakFor)).Append(" }");
                if (i < p.People.Count - 1) sb.Append(",");
            }
            sb.Append(p.People.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"todoShown\": ").Append(p.TodoShown ? "true" : "false").Append(",\n");
            sb.Append("  \"todo\": [");
            for (int i = 0; i < p.Todo.Count; i++)
            {
                sb.Append("\n    { \"text\": ").Append(Q(p.Todo[i].Text)).Append(", \"done\": ").Append(p.Todo[i].Done ? "true" : "false").Append(" }");
                if (i < p.Todo.Count - 1) sb.Append(",");
            }
            sb.Append(p.Todo.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"window\": { \"left\": ").Append(Num(p.Left)).Append(", \"top\": ").Append(Num(p.Top))
              .Append(", \"width\": ").Append(Num(p.Width)).Append(", \"height\": ").Append(Num(p.Height))
              .Append(", \"pinned\": ").Append(p.Pinned ? "true" : "false")
              .Append(", \"maximized\": ").Append(p.Maximized ? "true" : "false")
              .Append(", \"hidden\": ").Append(p.Hidden ? "true" : "false")
              .Append(", \"opacity\": ").Append(Num(p.Opacity)).Append(" },\n");
            sb.Append("  \"rows\": [\n");
            for (int r = 0; r < p.Rows.Count; r++)
            {
                Row row = p.Rows[r];
                sb.Append("    {\n      \"height\": ").Append(Num(row.Height)).Append(",\n      \"rooms\": [\n");
                for (int m = 0; m < row.Rooms.Count; m++)
                {
                    Room room = row.Rooms[m];
                    sb.Append("        {\n");
                    sb.Append("          \"name\": ").Append(Q(room.Name)).Append(",\n");
                    sb.Append("          \"color\": ").Append(Q(room.Color)).Append(",\n");
                    sb.Append("          \"decor\": ").Append(Q(room.Decor)).Append(",\n");
                    sb.Append("          \"width\": ").Append(Num(room.Width)).Append(",\n");
                    sb.Append("          \"items\": [");
                    for (int i = 0; i < room.Items.Count; i++)
                    {
                        sb.Append("\n            { \"name\": ").Append(Q(room.Items[i].Name)).Append(", \"path\": ").Append(Q(room.Items[i].Path)).Append(" }");
                        if (i < room.Items.Count - 1) sb.Append(",");
                    }
                    sb.Append(room.Items.Count > 0 ? "\n          ]\n" : "]\n");
                    sb.Append("        }").Append(m < row.Rooms.Count - 1 ? "," : "").Append("\n");
                }
                sb.Append("      ]\n    }").Append(r < p.Rows.Count - 1 ? "," : "").Append("\n");
            }
            sb.Append("  ]\n}\n");
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
            else File.Move(tmp, FilePath);
        }

        public const string StarterName = "plan.start.json";

        // What somebody who opens the launcher for the first time begins with: their team's own starting plan when
        // there is one, otherwise the plan built in below.
        public static Plan Default()
        {
            return Starter() ?? Generic();
        }

        // A team's starting plan: plan.start.json next to the exe, or the one build.cmd put inside the exe. An update
        // swaps the exe for the public one, which has none inside: the one just replaced (kept as .old until the next
        // start) still has it, and it is written out next to the exe so that it stays.
        public static Plan Starter()
        {
            try
            {
                string text = StarterText();
                return text == null ? null : FromStarter(text);
            }
            catch { return null; }
        }

        static string StarterText()
        {
            string inside = Inside();
            if (inside != null) return inside;
            string side = IOPath.Combine(AppDomain.CurrentDomain.BaseDirectory, StarterName);
            if (File.Exists(side)) return File.ReadAllText(side, Encoding.UTF8);
            return StarterIn(Updater.ExePath + ".old");
        }

        static string Inside()
        {
            using (Stream res = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(StarterName))
                if (res != null)
                    using (var reader = new StreamReader(res, Encoding.UTF8)) return reader.ReadToEnd();
            return null;
        }

        // the starting plan inside another copy of the launcher, if it has one
        public static string StarterIn(string exe)
        {
            try
            {
                if (!File.Exists(exe)) return null;
                System.Reflection.Assembly a = System.Reflection.Assembly.ReflectionOnlyLoad(File.ReadAllBytes(exe));
                using (Stream res = a.GetManifestResourceStream(StarterName))
                    if (res != null)
                        using (var reader = new StreamReader(res, Encoding.UTF8)) return reader.ReadToEnd();
            }
            catch { }
            return null;
        }

        // writes the team's starting plan next to the exe when it is only inside (this exe or the one replaced)
        public static void KeepStarter()
        {
            try
            {
                string side = IOPath.Combine(AppDomain.CurrentDomain.BaseDirectory, StarterName);
                string text = StarterText();
                if (File.Exists(side) && File.ReadAllText(side, Encoding.UTF8) == text) return;
                if (text != null && FromStarter(text) != null) File.WriteAllText(side, text, new UTF8Encoding(false));
            }
            catch { }
        }

        // {desktop}, {documents} and {downloads} in a starting plan stand for the folders of whoever opens it
        public static Plan FromStarter(string text)
        {
            Plan p = Parse(text);
            if (p == null || p.Rows.Count == 0) return null;
            p.Left = p.Top = double.NaN;        // where the window stood on somebody else's screen means nothing here
            p.Hidden = false;
            foreach (Row row in p.Rows)
                foreach (Room room in row.Rooms)
                    for (int i = room.Items.Count - 1; i >= 0; i--)
                    {
                        string own = Known(room.Items[i].Path);
                        if (own == null) continue;
                        if (own.Length == 0) room.Items.RemoveAt(i);
                        else room.Items[i].Path = own;
                    }
            return p;
        }

        // "{desktop}" and the like: that folder on this PC, "" when there is none; null for an ordinary path
        static string Known(string path)
        {
            string key = (path ?? "").Trim().ToLowerInvariant(), dir;
            if (key == "{desktop}") dir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            else if (key == "{documents}") dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            else if (key == "{downloads}") dir = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            else return null;
            try { return !string.IsNullOrEmpty(dir) && Directory.Exists(dir) ? dir : ""; }
            catch { return ""; }
        }

        // the plan built in: four rooms (their names are only a suggestion: the first run asks what they should be
        // called), the user's own folders in "내 방", and some company to show what the plan can do (made-up coworkers,
        // a lunch hour, the checklist)
        public static Plan Generic()
        {
            var p = new Plan();
            p.People.Add(new Person { Name = "김대리", Room = "프로젝트실", Glasses = true, Outfit = "vest", Break = "coffee" });
            p.People.Add(new Person { Name = "이주임", Room = "공유 라운지", Hair = "long", Outfit = "padding", Color = "흰색", Item = "lunchbag", Habit = "wander", Break = "none" });
            p.People.Add(new Person { Name = "박사원", Room = "자료실", Hair = "bob", Break = "cat,coffee", BreakFor = 3 });
            p.People.Add(new Person { Name = "최과장", Room = "프로젝트실", Hair = "perm", Outfit = "vest", Color = "카키", Break = "walk" });
            p.Lunch = "12:00-13:00";
            p.TodoShown = true;
            var r0 = new Row { Height = 1.1 };
            r0.Rooms.Add(new Room { Name = "프로젝트실", Color = "peach", Decor = "table", Width = 1.3 });
            r0.Rooms.Add(new Room { Name = "자료실", Color = "mint", Decor = "shelf", Width = 1.0 });
            var r1 = new Row { Height = 1.0 };
            r1.Rooms.Add(new Room { Name = "공유 라운지", Color = "lavender", Decor = "sofa", Width = 1.0 });
            var mine = new Room { Name = "내 방", Color = "rose", Decor = "bed", Width = 1.3 };
            AddKnown(mine, "바탕화면", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            AddKnown(mine, "문서", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            AddKnown(mine, "다운로드", IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
            r1.Rooms.Add(mine);
            p.Rows.Add(r0);
            p.Rows.Add(r1);
            return p;
        }

        static void AddKnown(Room room, string name, string path)
        {
            try { if (!string.IsNullOrEmpty(path) && Directory.Exists(path)) room.Items.Add(new Item { Name = name, Path = path }); }
            catch { }
        }
    }

    // ------------------------------------------------------------------ look
    class Tone
    {
        public string Key, Label;
        public Color Floor, Accent, Deep;
        public Tone(string key, string label, uint floor, uint accent, uint deep)
        {
            Key = key; Label = label; Floor = Ui.C(floor); Accent = Ui.C(accent); Deep = Ui.C(deep);
        }
        Tone(Tone t) { Key = t.Key; Label = t.Label; Floor = Grey(t.Floor); Accent = Grey(t.Accent); Deep = Grey(t.Deep); }

        // the black-and-white look: every room keeps its own lightness, without the colour
        public static bool Mono;
        public static Color Grey(Color c)
        {
            byte l = (byte)Math.Round(c.R * 0.3 + c.G * 0.59 + c.B * 0.11);
            return Color.FromRgb(l, l, l);
        }
        public static Color Look(Color c) { return Mono ? Grey(c) : c; }
        public static Color Hall { get { return Look(Ui.HallFloor); } }
        public static Color PaperColor { get { return Mono ? Color.FromRgb(0xF7, 0xF7, 0xF7) : Ui.Paper; } }
        public static readonly Tone[] All =
        {
            new Tone("peach", "살구", 0xFFE8DC, 0xF08F6B, 0xB4583A),
            new Tone("sky", "하늘", 0xDDEEFB, 0x5AA3DC, 0x2F6EA3),
            new Tone("mint", "민트", 0xDDF3E9, 0x4FB592, 0x2C7D62),
            new Tone("butter", "버터", 0xFFF2C6, 0xE0AE2C, 0x9A7410),
            new Tone("lavender", "라벤더", 0xE9E5FB, 0x8E7FDB, 0x5B4BAE),
            new Tone("rose", "로즈", 0xFCE3EB, 0xE0759A, 0xA9446A),
            new Tone("sage", "세이지", 0xE7F0DA, 0x86AC56, 0x56772F),
            new Tone("sand", "모래", 0xF1EADF, 0xB59B7A, 0x7C6648)
        };
        public static Tone Of(string key)
        {
            Tone found = All[0];
            foreach (Tone t in All) if (t.Key == key) { found = t; break; }
            return Mono ? new Tone(found) : found;
        }
        public static Tone Unused(ICollection<string> used, int fallback)
        {
            foreach (Tone t in All) if (!used.Contains(t.Key)) return t;
            return All[Math.Abs(fallback) % All.Length];
        }
    }

    static class Ui
    {
        public static Color C(uint rgb) { return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }
        public static Color A(Color c, byte a) { return Color.FromArgb(a, c.R, c.G, c.B); }
        public static SolidColorBrush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        public static Pen P(Color c, double t) { var p = new Pen(B(c), t); p.Freeze(); return p; }

        public static readonly Color Wall = C(0x4A4440), Ink = C(0x3A3531), Sub = C(0x968E85),
            Paper = C(0xFBF7F0), HallFloor = C(0xF4EFE7), Line = C(0xDDD4C7);
        public static readonly FontFamily Body = new FontFamily("Malgun Gothic, Segoe UI");
        public static readonly FontFamily Head = new FontFamily("NanumSquare, Malgun Gothic, Segoe UI");
        public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public static FormattedText Text(string s, FontFamily f, double size, FontWeight w, Brush b)
        {
            return new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(f, FontStyles.Normal, w, FontStretches.Normal), size, b, 1.0);
        }
        public static void R(DrawingContext dc, Brush b, Pen p, double x, double y, double w, double h, double r)
        {
            dc.DrawRoundedRectangle(b, p, new Rect(x, y, w, h), r, r);
        }
        public static void Arc(DrawingContext dc, Pen pen, Point from, Point to, double radius, bool clockwise)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(from, false, false);
                c.ArcTo(to, new Size(radius, radius), 0, false, clockwise ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, false);
            }
            g.Freeze();
            dc.DrawGeometry(null, pen, g);
        }
        // architectural window symbol across a wall segment
        public static void WindowMark(DrawingContext dc, Rect r, bool horizontal)
        {
            dc.DrawRectangle(B(C(0xF7FBFF)), null, r);
            Pen p = P(Wall, 1);
            if (horizontal)
            {
                dc.DrawLine(p, new Point(r.Left, r.Top + 0.5), new Point(r.Right, r.Top + 0.5));
                dc.DrawLine(p, new Point(r.Left, r.Bottom - 0.5), new Point(r.Right, r.Bottom - 0.5));
                dc.DrawLine(p, new Point(r.Left, Math.Floor(r.Top + r.Height / 2) + 0.5), new Point(r.Right, Math.Floor(r.Top + r.Height / 2) + 0.5));
            }
            else
            {
                dc.DrawLine(p, new Point(r.Left + 0.5, r.Top), new Point(r.Left + 0.5, r.Bottom));
                dc.DrawLine(p, new Point(r.Right - 0.5, r.Top), new Point(r.Right - 0.5, r.Bottom));
                dc.DrawLine(p, new Point(Math.Floor(r.Left + r.Width / 2) + 0.5, r.Top), new Point(Math.Floor(r.Left + r.Width / 2) + 0.5, r.Bottom));
            }
        }
    }

    static class PathInfo
    {
        static bool IsUrl(string p)
        {
            return p.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || p.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        }
        static string[] Seg(string s) { return s.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries); }

        // 0 = folder, 1 = server/share/drive root, 2 = web link
        public static int Kind(string p)
        {
            if (string.IsNullOrEmpty(p)) return 0;
            if (IsUrl(p)) return 2;
            if (p.StartsWith(@"\\")) return Seg(p.Substring(2)).Length <= 2 ? 1 : 0;
            if (p.Length >= 2 && p[1] == ':') return Seg(p.Substring(2)).Length == 0 ? 1 : 0;
            return 0;
        }
        public static string Hint(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            if (IsUrl(p)) { try { return new Uri(p).Host; } catch { return p; } }
            if (p.StartsWith(@"\\"))
            {
                string[] seg = Seg(p.Substring(2));
                if (seg.Length == 0) return p;
                var sb = new StringBuilder(seg[0]);
                for (int i = 1; i < seg.Length - 1; i++) sb.Append(" › ").Append(seg[i]);
                return sb.ToString();
            }
            if (p.Length >= 2 && p[1] == ':')
            {
                string[] seg = Seg(p.Substring(2));
                var sb = new StringBuilder(p.Substring(0, 2).ToUpperInvariant());
                if (seg.Length <= 1) return sb.Append(" 드라이브").ToString();
                for (int i = 0; i < seg.Length - 1; i++) sb.Append(" › ").Append(seg[i]);
                return sb.ToString();
            }
            return p;
        }
        public static string DefaultName(string p)
        {
            if (string.IsNullOrEmpty(p)) return "";
            if (IsUrl(p)) { try { return new Uri(p).Host; } catch { return p; } }
            string t = p.TrimEnd('\\', '/');
            int i = Math.Max(t.LastIndexOf('\\'), t.LastIndexOf('/'));
            string n = i >= 0 ? t.Substring(i + 1) : t;
            return n.Length == 0 ? t : n;
        }
        public static bool LooksLikePath(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            return s.StartsWith(@"\\") || IsUrl(s) || (s.Length >= 3 && char.IsLetter(s[0]) && s[1] == ':' && (s[2] == '\\' || s[2] == '/'));
        }
    }

    static class Logo
    {
        public static DrawingVisual Visual(double size)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                double k = size / 64.0;
                dc.PushTransform(new ScaleTransform(k, k));
                Ui.R(dc, Ui.B(Ui.C(0xFFF3E4)), null, 1, 1, 62, 62, 15);
                dc.DrawRectangle(Ui.B(Ui.C(0xFFD9C7)), null, new Rect(12, 14, 20, 36));
                dc.DrawRectangle(Ui.B(Ui.C(0xC9EBDD)), null, new Rect(32, 14, 20, 16));
                dc.DrawRectangle(Ui.B(Ui.C(0xD9D2F8)), null, new Rect(32, 30, 20, 20));
                Brush wall = Ui.B(Ui.Wall);
                dc.DrawRectangle(wall, null, new Rect(10, 12, 44, 4));
                dc.DrawRectangle(wall, null, new Rect(10, 12, 4, 40));
                dc.DrawRectangle(wall, null, new Rect(50, 12, 4, 40));
                dc.DrawRectangle(wall, null, new Rect(10, 48, 8, 4));
                dc.DrawRectangle(wall, null, new Rect(29, 48, 25, 4));
                dc.DrawRectangle(wall, null, new Rect(31, 14, 3, 36));
                dc.DrawRectangle(wall, null, new Rect(32, 29, 20, 3));
                Ui.Arc(dc, Ui.P(Ui.Wall, 1.6), new Point(18, 39), new Point(29, 50), 11, true);
                dc.DrawLine(Ui.P(Ui.Wall, 2.2), new Point(18, 50), new Point(18, 39));
                dc.Pop();
            }
            return dv;
        }
        public static BitmapSource Bitmap(int px)
        {
            var rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(Visual(px));
            rtb.Freeze();
            return rtb;
        }
        static byte[] Png(BitmapSource bmp)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
        }
        static byte[] Dib(BitmapSource bmp)
        {
            int s = bmp.PixelWidth;
            var conv = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
            int stride = s * 4;
            byte[] px = new byte[stride * s];
            conv.CopyPixels(px, stride, 0);
            int maskStride = ((s + 31) / 32) * 4;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(40); bw.Write(s); bw.Write(s * 2); bw.Write((short)1); bw.Write((short)32);
                bw.Write(0); bw.Write(stride * s + maskStride * s); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
                for (int y = s - 1; y >= 0; y--) bw.Write(px, y * stride, stride);
                bw.Write(new byte[maskStride * s]);
                bw.Flush();
                return ms.ToArray();
            }
        }
        public static void WriteIco(string path)
        {
            using (var fs = File.Create(path)) WriteIco(fs);
        }

        public static void WriteIco(Stream stream)
        {
            int[] sizes = { 16, 24, 32, 48, 64, 256 };
            var blobs = new List<byte[]>();
            foreach (int s in sizes) blobs.Add(s >= 256 ? Png(Bitmap(s)) : Dib(Bitmap(s)));
            var bw = new BinaryWriter(stream);
            {
                bw.Write((short)0); bw.Write((short)1); bw.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte dim = (byte)(sizes[i] >= 256 ? 0 : sizes[i]);
                    bw.Write(dim); bw.Write(dim); bw.Write((byte)0); bw.Write((byte)0);
                    bw.Write((short)1); bw.Write((short)32);
                    bw.Write(blobs[i].Length); bw.Write(offset);
                    offset += blobs[i].Length;
                }
                foreach (byte[] b in blobs) bw.Write(b);
                bw.Flush();
            }
        }
    }

    // ------------------------------------------------------------------ drawn elements
    class FolderIcon : FrameworkElement
    {
        public Tone Tone;
        public int Kind;
        protected override void OnRender(DrawingContext dc)
        {
            Brush back = Ui.B(Tone.Deep), front = Ui.B(Tone.Accent), white = Ui.B(Ui.A(Colors.White, 225));
            if (Kind == 1)
            {
                // little server / cabinet
                Ui.R(dc, front, null, 1, 0, 18, 16, 3.5);
                dc.DrawRectangle(white, null, new Rect(4, 4, 8, 2));
                dc.DrawRectangle(white, null, new Rect(4, 10, 8, 2));
                dc.DrawEllipse(white, null, new Point(15, 5), 1.3, 1.3);
                dc.DrawEllipse(white, null, new Point(15, 11), 1.3, 1.3);
                dc.DrawRectangle(back, null, new Rect(1, 7.5, 18, 1));
            }
            else if (Kind == 2)
            {
                dc.DrawEllipse(front, null, new Point(10, 8), 8, 8);
                Pen p = Ui.P(Ui.A(Colors.White, 225), 1.2);
                dc.DrawLine(p, new Point(2, 8), new Point(18, 8));
                dc.DrawEllipse(null, p, new Point(10, 8), 3.6, 8);
            }
            else
            {
                Ui.R(dc, back, null, 0, 0, 9, 6, 2);
                Ui.R(dc, back, null, 0, 2, 20, 14, 2.5);
                Ui.R(dc, front, null, 0, 5, 20, 11, 2.5);
            }
        }
    }

    class RoomChrome : FrameworkElement
    {
        public Tone Tone;
        public string Decor;
        public double TL, TT, TR, TB;        // wall thickness on each side
        public bool ExtL, ExtT, ExtR, ExtB;  // exterior sides get a window
        public int DoorSide;                 // 0 none, 1 top, 2 bottom
        public bool DropHot;
        public bool DecorClear = true;       // false while tiles cover the furniture corner
        public bool DoorInLobby;             // the lobby is in front of the door: the room opens into the lobby instead
        public const double DoorW = 26;

        double DoorX(double w) { return Math.Round(w - TR - 34 - DoorW); }
        public double DoorCenter(double w) { return DoorX(w) + DoorW / 2; }

        // a cosy spot on the furniture (room coordinates), if this room shows any
        public Point? NapSpot(double w, double h)
        {
            if (!DecorClear || w < 210 || h < 150) return null;
            double ox = w - TR - 76, oy = h - TB - 58;
            switch (Decor)
            {
                case "bed": return new Point(ox + 37, oy + 15);
                case "sofa": return new Point(ox + 32, oy + 31);
                case "desk": return new Point(ox + 32, oy + 11);
                case "table": return new Point(ox + 34, oy + 23);
            }
            return null;
        }

        // the windows (room coordinates): x, y of the middle on the inside face of the wall, the way the light falls, the length
        public List<double[]> Windows(double w, double h)
        {
            var list = new List<double[]>();
            double lenH = Math.Round(Store.Clamp(w * 0.34, 40, 140)), lenV = Math.Round(Store.Clamp(h * 0.34, 34, 110));
            if (ExtT && DoorSide != 1) list.Add(new[] { w / 2, TT, 0, 1, lenH });
            if (ExtB && DoorSide != 2) list.Add(new[] { w / 2, h - TB, 0, -1, lenH });
            if (ExtL) list.Add(new[] { TL, h / 2, 1, 0, lenV });
            if (ExtR) list.Add(new[] { w - TR, h / 2, -1, 0, lenV });
            return list;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 20 || h < 20) return;
            dc.DrawRectangle(Ui.B(Tone.Floor), null, new Rect(0, 0, w, h));

            // faint floor tiles
            Pen tile = Ui.P(Ui.A(Tone.Accent, 22), 1);
            for (double x = TL + 30.5; x < w - TR; x += 30) dc.DrawLine(tile, new Point(x, TT), new Point(x, h - TB));
            for (double y = TT + 30.5; y < h - TB; y += 30) dc.DrawLine(tile, new Point(TL, y), new Point(w - TR, y));

            DrawDecor(dc, w, h);

            if (DropHot)
            {
                var dash = new Pen(Ui.B(Tone.Accent), 1.5) { DashStyle = new DashStyle(new double[] { 4, 3 }, 0) };
                dash.Freeze();
                Ui.R(dc, Ui.B(Ui.A(Tone.Accent, 34)), dash, TL + 4, TT + 4, w - TL - TR - 8, h - TT - TB - 8, 9);
            }

            // walls
            Brush wall = Ui.B(Ui.Wall);
            double dx = DoorX(w);
            if (DoorSide == 1)
            {
                dc.DrawRectangle(wall, null, new Rect(0, 0, dx, TT));
                dc.DrawRectangle(wall, null, new Rect(dx + DoorW, 0, w - dx - DoorW, TT));
            }
            else dc.DrawRectangle(wall, null, new Rect(0, 0, w, TT));
            if (DoorSide == 2 && !DoorInLobby)
            {
                dc.DrawRectangle(wall, null, new Rect(0, h - TB, dx, TB));
                dc.DrawRectangle(wall, null, new Rect(dx + DoorW, h - TB, w - dx - DoorW, TB));
            }
            else dc.DrawRectangle(wall, null, new Rect(0, h - TB, w, TB));
            dc.DrawRectangle(wall, null, new Rect(0, 0, TL, h));
            dc.DrawRectangle(wall, null, new Rect(w - TR, 0, TR, h));

            // windows on exterior walls
            if (ExtT && DoorSide != 1) { double len = Math.Round(Store.Clamp(w * 0.34, 40, 140)); Ui.WindowMark(dc, new Rect(Math.Round((w - len) / 2), 0, len, TT), true); }
            if (ExtB && DoorSide != 2) { double len = Math.Round(Store.Clamp(w * 0.34, 40, 140)); Ui.WindowMark(dc, new Rect(Math.Round((w - len) / 2), h - TB, len, TB), true); }
            if (ExtL) { double len = Math.Round(Store.Clamp(h * 0.34, 34, 110)); Ui.WindowMark(dc, new Rect(0, Math.Round((h - len) / 2), TL, len), false); }
            if (ExtR) { double len = Math.Round(Store.Clamp(h * 0.34, 34, 110)); Ui.WindowMark(dc, new Rect(w - TR, Math.Round((h - len) / 2), TR, len), false); }

            // door: leaf + swing drawn outward (into the hall)
            Pen leaf = Ui.P(Ui.Wall, 2), swing = Ui.P(Ui.A(Ui.Wall, 110), 1);
            if (DoorSide == 2 && !DoorInLobby)
            {
                double hx = dx + DoorW;
                dc.DrawLine(leaf, new Point(hx - 1, h), new Point(hx - 1, h + DoorW));
                Ui.Arc(dc, swing, new Point(hx - 1, h + DoorW), new Point(dx, h), DoorW, true);
            }
            else if (DoorSide == 1)
            {
                dc.DrawLine(leaf, new Point(dx + 1, 0), new Point(dx + 1, -DoorW));
                Ui.Arc(dc, swing, new Point(dx + 1, -DoorW), new Point(dx + DoorW, 0), DoorW, true);
            }
        }

        void DrawDecor(DrawingContext dc, double w, double h)
        {
            if (!DecorClear || string.IsNullOrEmpty(Decor) || Decor == "none") return;
            if (w < 210 || h < 150) return;
            double ox = w - TR - 76, oy = h - TB - 58;
            Pen pen = Ui.P(Ui.A(Tone.Deep, 105), 1.2);
            Brush fill = Ui.B(Ui.A(Colors.White, 170)), soft = Ui.B(Ui.A(Tone.Accent, 75));
            switch (Decor)
            {
                case "desk":
                    Ui.R(dc, fill, pen, ox + 23, oy + 0, 18, 5, 2.5);
                    dc.DrawEllipse(soft, pen, new Point(ox + 32, oy + 11), 8, 8);
                    Ui.R(dc, fill, pen, ox + 4, oy + 22, 56, 24, 3);
                    Ui.R(dc, null, pen, ox + 24, oy + 26, 16, 5, 1.5);
                    dc.DrawLine(Ui.P(Ui.A(Tone.Deep, 130), 2.4), new Point(ox + 21, oy + 40), new Point(ox + 43, oy + 40));
                    break;
                case "sofa":
                    dc.DrawEllipse(fill, pen, new Point(ox + 32, oy + 7), 13, 6.5);
                    Ui.R(dc, soft, pen, ox + 4, oy + 20, 56, 26, 7);
                    Ui.R(dc, fill, pen, ox + 4, oy + 38, 56, 8, 4);
                    Ui.R(dc, fill, pen, ox + 4, oy + 20, 9, 24, 4);
                    Ui.R(dc, fill, pen, ox + 51, oy + 20, 9, 24, 4);
                    dc.DrawLine(pen, new Point(ox + 32, oy + 21), new Point(ox + 32, oy + 38));
                    break;
                case "table":
                    Ui.R(dc, soft, pen, ox + 29, oy - 2, 10, 10, 3);
                    Ui.R(dc, soft, pen, ox + 29, oy + 38, 10, 10, 3);
                    Ui.R(dc, soft, pen, ox + 9, oy + 18, 10, 10, 3);
                    Ui.R(dc, soft, pen, ox + 49, oy + 18, 10, 10, 3);
                    dc.DrawEllipse(fill, pen, new Point(ox + 34, oy + 23), 13, 13);
                    break;
                case "shelf":
                    for (int i = 0; i < 3; i++)
                    {
                        double x = ox + 2 + i * 20;
                        Ui.R(dc, fill, pen, x, oy + 32, 20, 14, 1.5);
                        dc.DrawLine(pen, new Point(x, oy + 32), new Point(x + 20, oy + 46));
                    }
                    Plant(dc, new Point(ox + 50, oy + 14), 9);
                    break;
                case "bed":
                    Ui.R(dc, fill, pen, ox + 16, oy + 0, 42, 46, 5);
                    Ui.R(dc, soft, pen, ox + 16, oy + 0, 42, 27, 5);
                    Ui.R(dc, fill, pen, ox + 23, oy + 33, 28, 9, 4);
                    Ui.R(dc, fill, pen, ox + 1, oy + 32, 12, 14, 2);
                    dc.DrawEllipse(soft, pen, new Point(ox + 7, oy + 39), 3, 3);
                    break;
                case "plant":
                    Plant(dc, new Point(ox + 42, oy + 28), 15);
                    break;
            }
        }

        void Plant(DrawingContext dc, Point c, double r)
        {
            Pen pen = Ui.P(Ui.A(Tone.Deep, 105), 1.2);
            dc.DrawEllipse(Ui.B(Ui.A(Colors.White, 170)), pen, c, r, r);
            Brush leaf = Ui.B(Ui.A(Tone.Accent, 120));
            double k = r * 0.42;
            dc.DrawEllipse(leaf, null, new Point(c.X - k, c.Y - k * 0.6), k, k);
            dc.DrawEllipse(leaf, null, new Point(c.X + k, c.Y - k * 0.6), k, k);
            dc.DrawEllipse(leaf, null, new Point(c.X, c.Y + k * 0.9), k, k);
        }
    }

    // The pantry and lobby: in the middle of the plan, open to the first corridor and reaching up into the floor of the
    // rooms above (below their folders). Not a room: nothing can be put in it; everybody gathers there.
    class LobbyView : FrameworkElement
    {
        public double HallH = 56, Reach = 150;
        public List<double> Doors = new List<double>();        // left edges (this element's x) of the rooms' doors in the top wall
        public double Width2 { get { return Math.Min(ActualWidth - 160, Math.Max(300, ActualWidth * 0.22)); } }
        // the floor, in this element's coordinates (the element covers the first row of rooms and the corridor under it)
        public Rect Area
        {
            get
            {
                double w = Width2, top = ActualHeight - HallH - Reach;
                return new Rect(Math.Round((ActualWidth - w) / 2), Math.Round(top), Math.Round(w), Reach);
            }
        }

        protected override HitTestResult HitTestCore(PointHitTestParameters p)
        {
            Rect a = Area;
            return a.Contains(p.HitPoint) ? new PointHitTestResult(this, p.HitPoint) : null;
        }

        static void Plant(DrawingContext dc, Point c)
        {
            dc.DrawEllipse(Brushes.White, Ui.P(Tone.Look(Ui.C(0xB9C7A6)), 1.2), c, 9, 9);
            Brush lf = Ui.B(Tone.Look(Ui.C(0xBFD8A5)));
            dc.DrawEllipse(lf, null, new Point(c.X - 3.6, c.Y - 2.2), 3.8, 3.8);
            dc.DrawEllipse(lf, null, new Point(c.X + 3.6, c.Y - 2.2), 3.8, 3.8);
            dc.DrawEllipse(lf, null, new Point(c.X, c.Y + 3.4), 3.8, 3.8);
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (ActualWidth < 400 || ActualHeight < HallH + 60) return;
            Rect a = Area;
            const double T = 4;
            Brush wall = Ui.B(Ui.Wall);
            // the floor runs on into the corridor (over the bottom wall of the rooms above)
            dc.DrawRectangle(Ui.B(Tone.Look(Ui.C(0xF3E6D2))), null, new Rect(a.X, a.Y, a.Width, a.Height + T + 1));
            Pen tile = Ui.P(Tone.Look(Ui.C(0xE6D5BD)), 1);
            for (double x = a.X + 24.5; x < a.Right; x += 24) dc.DrawLine(tile, new Point(x, a.Y + T), new Point(x, a.Bottom + T));
            var rug = new Rect(a.X + 26, a.Y + 14, a.Width - 74, a.Height - 22);
            if (rug.Width > 20 && rug.Height > 20) dc.DrawRoundedRectangle(Ui.B(Tone.Look(Ui.C(0xE9D2B4))), Ui.P(Tone.Look(Ui.C(0xD6B993)), 1), rug, 16, 16);
            // the top wall, with a door for each room above that opens into the lobby (the leaf swings into it)
            double dw = RoomChrome.DoorW, wx = a.X - T;
            Pen leaf = Ui.P(Ui.Wall, 2), swing = Ui.P(Ui.A(Ui.Wall, 110), 1);
            foreach (double d in Doors.OrderBy(x => x))
            {
                if (d > wx) dc.DrawRectangle(wall, null, new Rect(wx, a.Y - T, d - wx, T));
                dc.DrawLine(leaf, new Point(d + 1, a.Y), new Point(d + 1, a.Y + dw));
                Ui.Arc(dc, swing, new Point(d + 1, a.Y + dw), new Point(d + dw, a.Y), dw, false);
                wx = d + dw;
            }
            if (a.Right + T > wx) dc.DrawRectangle(wall, null, new Rect(wx, a.Y - T, a.Right + T - wx, T));
            dc.DrawRectangle(wall, null, new Rect(a.X - T, a.Y - T, T, a.Height + 2 * T));
            dc.DrawRectangle(wall, null, new Rect(a.Right, a.Y - T, T, a.Height + 2 * T));
            var lt = Ui.Text("탕비실 · 로비", Ui.Head, 11, FontWeights.Bold, Ui.B(Tone.Look(Ui.C(0xB08C62))));
            double lx = a.X + 10;
            foreach (double d in Doors.OrderBy(x => x)) if (d < lx + lt.Width + 4 && d + dw + 4 > lx) lx = d + dw + 8;     // clear of a door's swing
            dc.DrawText(lt, new Point(lx, a.Y + 6));
            Plant(dc, new Point(a.X + 16, a.Bottom - 14));
            // the pantry counter standing at the right end: the fridge, the coffee machine, the water and a sink
            var counter = new Rect(a.Right - 26, a.Y + 6, 20, Math.Min(86, a.Height - 12));
            dc.DrawRoundedRectangle(Ui.B(Tone.Look(Ui.C(0xFFFFFF))), Ui.P(Tone.Look(Ui.C(0xCDBFAE)), 1), counter, 3, 3);
            dc.DrawRoundedRectangle(Ui.B(Tone.Look(Ui.C(0xEEF1F4))), Ui.P(Tone.Look(Ui.C(0xB5BEC8)), 1), new Rect(counter.X + 2, counter.Y + 2, 16, 20), 2, 2);
            dc.DrawRoundedRectangle(Ui.B(Tone.Look(Ui.C(0x4A4744))), null, new Rect(counter.X + 3, counter.Y + 26, 14, 14), 2, 2);
            dc.DrawEllipse(Ui.B(Tone.Look(Ui.C(0xC98A55))), null, new Point(counter.X + 10, counter.Y + 33), 3, 3);
            dc.DrawEllipse(Ui.B(Tone.Look(Ui.C(0xBFE0F2))), Ui.P(Tone.Look(Ui.C(0x8DB8D3)), 0.8), new Point(counter.X + 10, counter.Y + 50), 6, 6);
            if (counter.Height > 70) dc.DrawRoundedRectangle(Ui.B(Tone.Look(Ui.C(0xD9E6EE))), Ui.P(Tone.Look(Ui.C(0xA9BCC8)), 0.8), new Rect(counter.X + 3, counter.Y + 60, 14, Math.Min(18, counter.Height - 64)), 3, 3);
        }
    }

    class HallView : FrameworkElement
    {
        // the first hall is wider and has the lobby in its middle: everybody gathers there to eat, study and trim the tree
        public bool Lobby;
        public const double LaneBand = 44;          // with a lobby the walkway runs along the top of the hall
        public double LaneY { get { return Lobby ? LaneBand / 2 : ActualHeight / 2; } }
        public Rect LobbyRect
        {
            get
            {
                double w = ActualWidth, h = ActualHeight, lw = Math.Min(w - 120, Math.Max(300, w * 0.34));
                return new Rect(Math.Round((w - lw) / 2), LaneBand, Math.Round(lw), Math.Max(20, h - LaneBand - 8));
            }
        }
        static readonly Brush LobbyFloor = Ui.B(Ui.C(0xF3E6D2)), Rug = Ui.B(Ui.C(0xE9D2B4)), Leaf = Ui.B(Ui.C(0xBFD8A5));
        static readonly Pen LobbyEdge = Ui.P(Ui.C(0xD8C3A5), 1.2), RugEdge = Ui.P(Ui.C(0xD6B993), 1), PlantPen = Ui.P(Ui.C(0xB9C7A6), 1.2);

        static void Plant(DrawingContext dc, Point c)
        {
            dc.DrawEllipse(Brushes.White, PlantPen, c, 9, 9);
            dc.DrawEllipse(Leaf, null, new Point(c.X - 3.6, c.Y - 2.2), 3.8, 3.8);
            dc.DrawEllipse(Leaf, null, new Point(c.X + 3.6, c.Y - 2.2), 3.8, 3.8);
            dc.DrawEllipse(Leaf, null, new Point(c.X, c.Y + 3.4), 3.8, 3.8);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 20 || h < 10) return;
            const double T = 6;
            dc.DrawRectangle(Ui.B(Tone.Hall), null, new Rect(0, 0, w, h));
            Pen tile = Ui.P(Ui.C(0xE8E0D4), 1);
            for (double x = T + 28.5; x < w - T; x += 28) dc.DrawLine(tile, new Point(x, 0), new Point(x, h));
            double mid = Math.Floor(LaneY) + 0.5;
            dc.DrawLine(tile, new Point(T, mid), new Point(w - T, mid));
            if (Lobby)
            {
                Rect lr = LobbyRect;
                dc.DrawRoundedRectangle(Ui.B(Tone.Look(Ui.C(0xF3E6D2))), Ui.P(Tone.Look(Ui.C(0xD8C3A5)), 1.2), lr, 10, 10);
                var rug = new Rect(lr.X + 40, lr.Y + 12, lr.Width - 80, lr.Height - 22);
                if (rug.Width > 20 && rug.Height > 20) dc.DrawRoundedRectangle(Ui.B(Tone.Look(Ui.C(0xE9D2B4))), Ui.P(Tone.Look(Ui.C(0xD6B993)), 1), rug, 18, 18);
                var lt = Ui.Text("로 비", Ui.Head, 11, FontWeights.Bold, Ui.B(Tone.Look(Ui.C(0xB08C62))));
                dc.DrawText(lt, new Point(lr.X + 12, lr.Y + 8));
                Plant(dc, new Point(lr.X + 18, lr.Bottom - 16));
                Plant(dc, new Point(lr.Right - 18, lr.Bottom - 16));
            }

            Brush wall = Ui.B(Ui.Wall);
            double g = 30, gy = Math.Round(LaneY - g / 2), r = g / 2;
            dc.DrawRectangle(wall, null, new Rect(0, 0, T, gy));
            dc.DrawRectangle(wall, null, new Rect(0, gy + g, T, h - gy - g));
            Pen leaf = Ui.P(Ui.Wall, 2), swing = Ui.P(Ui.A(Ui.Wall, 110), 1);
            dc.DrawLine(leaf, new Point(T, gy + 1), new Point(T + r, gy + 1));
            Ui.Arc(dc, swing, new Point(T + r, gy + 1), new Point(T, gy + r), r, true);
            dc.DrawLine(leaf, new Point(T, gy + g - 1), new Point(T + r, gy + g - 1));
            Ui.Arc(dc, swing, new Point(T + r, gy + g - 1), new Point(T, gy + g - r), r, false);

            dc.DrawRectangle(wall, null, new Rect(w - T, 0, T, h));
            Ui.WindowMark(dc, new Rect(w - T, 11, T, h - 22), false);

            var ft = Ui.Text("복 도", Ui.Head, 10.5, FontWeights.Bold, Ui.B(Ui.C(0xB3A99D)));
            dc.DrawText(ft, new Point(T + r + 14, Math.Round(LaneY - ft.Height / 2)));

            // a pot plant by the window
            Point c = new Point(w - T - 18, LaneY);
            Pen pen = Ui.P(Ui.C(0xB9C7A6), 1.2);
            dc.DrawEllipse(Ui.B(Ui.C(0xFFFFFF)), pen, c, 9, 9);
            Brush lf = Ui.B(Ui.C(0xBFD8A5));
            dc.DrawEllipse(lf, null, new Point(c.X - 3.6, c.Y - 2.2), 3.8, 3.8);
            dc.DrawEllipse(lf, null, new Point(c.X + 3.6, c.Y - 2.2), 3.8, 3.8);
            dc.DrawEllipse(lf, null, new Point(c.X, c.Y + 3.4), 3.8, 3.8);
        }
    }

    // grid-line bubbles (X1, X2 ... / Y1, Y2 ...) around the plan
    class AxisLayer : FrameworkElement
    {
        public List<double> Xs = new List<double>(), Ys = new List<double>();
        public Rect PlanRect;

        protected override void OnRender(DrawingContext dc)
        {
            if (PlanRect.Width <= 0 || PlanRect.Height <= 0) return;
            Color c = Tone.Look(Ui.C(0xE3A596));
            var line = new Pen(Ui.B(c), 1) { DashStyle = new DashStyle(new double[] { 6, 2, 1.5, 2 }, 0) };
            line.Freeze();
            Pen ring = Ui.P(c, 1.2);
            Brush paper = Ui.B(Tone.PaperColor), ink = Ui.B(Tone.Look(Ui.C(0xC57F6E)));
            const double R = 9;
            for (int i = 0; i < Xs.Count; i++)
            {
                double x = Math.Round(Xs[i]) + 0.5, cy = PlanRect.Top - 20;
                dc.DrawLine(line, new Point(x, cy + R), new Point(x, PlanRect.Top - 1));
                dc.DrawLine(line, new Point(x, PlanRect.Bottom + 1), new Point(x, PlanRect.Bottom + 9));
                dc.DrawEllipse(paper, ring, new Point(x, cy), R, R);
                var ft = Ui.Text("X" + (i + 1), Ui.Head, 8.5, FontWeights.Bold, ink);
                dc.DrawText(ft, new Point(x - ft.Width / 2, cy - ft.Height / 2));
            }
            for (int i = 0; i < Ys.Count; i++)
            {
                double y = Math.Round(Ys[i]) + 0.5, cx = PlanRect.Left - 22;
                dc.DrawLine(line, new Point(cx + R, y), new Point(PlanRect.Left - 1, y));
                dc.DrawLine(line, new Point(PlanRect.Right + 1, y), new Point(PlanRect.Right + 9, y));
                dc.DrawEllipse(paper, ring, new Point(cx, y), R, R);
                var ft = Ui.Text("Y" + (i + 1), Ui.Head, 8.5, FontWeights.Bold, ink);
                dc.DrawText(ft, new Point(cx - ft.Width / 2, y - ft.Height / 2));
            }
        }
    }

    // scale bar + north arrow in the footer
    class PlanMarks : FrameworkElement
    {
        protected override void OnRender(DrawingContext dc)
        {
            Color c = Ui.C(0x91887E);
            Brush ink = Ui.B(c);
            Pen pen = Ui.P(c, 1);
            double y = 16;
            for (int i = 0; i < 4; i++) dc.DrawRectangle(i % 2 == 0 ? ink : Brushes.White, pen, new Rect(0.5 + i * 15, y + 0.5, 15, 4));
            string[] lab = { "0", "5", "10m" };
            for (int i = 0; i < 3; i++)
            {
                var ft = Ui.Text(lab[i], Ui.Body, 8, FontWeights.Normal, ink);
                dc.DrawText(ft, new Point(i * 30 - (i == 0 ? 0 : ft.Width / 2 - 2), y - 11));
            }
            Point n = new Point(92, 14);
            dc.DrawEllipse(null, pen, n, 10, 10);
            var g = new StreamGeometry();
            using (var s = g.Open())
            {
                s.BeginFigure(new Point(n.X, n.Y - 8), true, true);
                s.LineTo(new Point(n.X - 4.5, n.Y + 5.5), true, false);
                s.LineTo(new Point(n.X, n.Y + 2.5), true, false);
                s.LineTo(new Point(n.X + 4.5, n.Y + 5.5), true, false);
            }
            g.Freeze();
            dc.DrawGeometry(ink, null, g);
            var nt = Ui.Text("N", Ui.Head, 8.5, FontWeights.Bold, ink);
            dc.DrawText(nt, new Point(n.X + 13, n.Y - nt.Height / 2));
        }
    }

    // ------------------------------------------------------------------ the cat
    enum CatPose { Walk, Sit, Groom, Loaf, Sleep, Stretch, Belly, Bask }

    // Top-down drawing of a white cat with ginger patches. Local space: nose points to +X, 1 unit is about 1px.
    static class CatArt
    {
        static readonly Color FurC = Ui.C(0xFFFCF6), EdgeC = Ui.C(0xC9B6A1), OrangeC = Ui.C(0xE9A254), StripeC = Ui.C(0xCB7C30);
        static readonly Brush Fur = Ui.B(FurC), Orange = Ui.B(OrangeC), Pink = Ui.B(Ui.C(0xF2ABAB)), Eye = Ui.B(Ui.C(0x4A3A2E)), Shadow = Ui.B(Color.FromArgb(36, 70, 45, 20)), Tummy = Ui.B(Color.FromArgb(72, 242, 171, 171));
        static readonly Pen Edge = Ui.P(EdgeC, 0.9), Mark = Ui.P(StripeC, 1.3), EarEdge = Ui.P(StripeC, 0.8), Whisker = Ui.P(Ui.C(0xB3A698), 0.6), Lid = Ui.P(Ui.C(0x4A3A2E), 1.0);
        static readonly Pen TailEdge = Round(EdgeC, 7.6), TailFur = Round(OrangeC, 6), TailStripe = Dashed(StripeC, 6), CollarPen = Round(Ui.C(0xD6A43C), 2.6);

        static Pen Round(Color c, double w)
        {
            var p = new Pen(Ui.B(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            p.Freeze();
            return p;
        }
        static Pen Dashed(Color c, double w)
        {
            var p = new Pen(Ui.B(c), w) { DashStyle = new DashStyle(new double[] { 0.42, 1.05 }, 0.9), DashCap = PenLineCap.Flat };
            p.Freeze();
            return p;
        }
        static Point Mix(Point p, Point q, double t) { return new Point(p.X + (q.X - p.X) * t, p.Y + (q.Y - p.Y) * t); }

        public static void Draw(DrawingContext dc, Point pos, double heading, CatPose pose, double gait, double tail, double headTurn, double breath, double scale)
        {
            double bx = -1, brx = 17, bry = 10.5;      // body ellipse
            double nx = 16, hang = headTurn;           // neck pivot, head angle
            Point? headAt = null;                      // explicit head centre (curled up)
            bool eyesClosed = false, tailLast = false, bellyUp = false;
            var paws = new List<Point>(4);
            Point t0, t1, t2, t3;
            double a = Math.Sin(tail);
            switch (pose)
            {
                case CatPose.Sit:
                case CatPose.Groom:
                    bx = -3; brx = 12.5; bry = 11.5; nx = 2;
                    paws.Add(new Point(16.5, -3.2));
                    if (pose == CatPose.Groom) paws.Add(new Point(12.5, 9.5)); else paws.Add(new Point(16.5, 3.2));
                    t0 = new Point(-13, 3); t1 = new Point(-19, 13); t2 = new Point(-4, 18.5); t3 = new Point(9, 14 + 1.6 * a);
                    break;
                case CatPose.Loaf:
                    bx = -2; brx = 15; bry = 11.5; nx = 8;
                    t0 = new Point(-14, 4); t1 = new Point(-19, 13); t2 = new Point(-5, 16.5); t3 = new Point(7, 13);
                    eyesClosed = Math.Sin(breath * 0.35) > 0.2;
                    break;
                case CatPose.Sleep:
                    double k = 1 + 0.025 * Math.Sin(breath);
                    bx = 0; brx = 14 * k; bry = 12.8 * k;
                    headAt = new Point(9, 6); hang = 2.0; eyesClosed = true; tailLast = true;
                    t0 = new Point(-12, 5); t1 = new Point(-13, 18); t2 = new Point(7, 20); t3 = new Point(17, 10.5);
                    break;
                case CatPose.Stretch:
                    bx = -2; brx = 20.5; bry = 9; nx = 19; hang = 0;
                    paws.Add(new Point(25, -5.5)); paws.Add(new Point(25, 5.5)); paws.Add(new Point(-16, -8)); paws.Add(new Point(-16, 8));
                    t0 = new Point(-21, 0); t1 = new Point(-31, 0); t2 = new Point(-41, -2); t3 = new Point(-51, -3);
                    break;
                case CatPose.Belly:
                    // on its back with its paws in the air, wriggling: "look at me"
                    double wr = Math.Sin(breath * 2.6);
                    bx = -1; brx = 16; bry = 11.2; nx = 12; hang = 0.45 * wr; bellyUp = true; eyesClosed = true;
                    paws.Add(new Point(10 + 1.5 * wr, -5.5)); paws.Add(new Point(10 - 1.5 * wr, 5.5));
                    paws.Add(new Point(-9 - 1.5 * wr, -6.5)); paws.Add(new Point(-9 + 1.5 * wr, 6.5));
                    t0 = new Point(-15, 1); t1 = new Point(-24, 7 * wr); t2 = new Point(-31, -7 * wr); t3 = new Point(-38, 5 * wr);
                    break;
                case CatPose.Bask:
                    // flat on its side in the sun, legs out to one side
                    double kb = 1 + 0.03 * Math.Sin(breath * 0.7);
                    bx = -2; brx = 19; bry = 9.8 * kb; nx = 16; hang = 0.5; eyesClosed = true;
                    paws.Add(new Point(14, 12.5)); paws.Add(new Point(7.5, 14)); paws.Add(new Point(-8, 14)); paws.Add(new Point(-15.5, 12.5));
                    t0 = new Point(-20, 0); t1 = new Point(-30, -3); t2 = new Point(-37, 5 + 2 * a); t3 = new Point(-31, 13 + 3 * a);
                    break;
                default:
                    double s1 = Math.Sin(gait), s2 = Math.Sin(gait + Math.PI);
                    paws.Add(new Point(13 + 5 * s1, -8)); paws.Add(new Point(13 + 5 * s2, 8));
                    paws.Add(new Point(-11 + 5 * s2, -8.8)); paws.Add(new Point(-11 + 5 * s1, 8.8));
                    t0 = new Point(-16, 0); t1 = new Point(-27, 3 * a); t2 = new Point(-36, 9 * a); t3 = new Point(-47, 5 * a + 3 * Math.Sin(tail * 0.5));
                    break;
            }
            Point head = headAt.HasValue ? headAt.Value : new Point(nx + 7 * Math.Cos(hang), 7 * Math.Sin(hang));
            double deg = heading * 180 / Math.PI;

            dc.PushTransform(new TranslateTransform(pos.X, pos.Y));

            // soft shadow, offset in screen space
            dc.PushTransform(new TranslateTransform(1.5 * scale, 2.6 * scale));
            dc.PushTransform(new RotateTransform(deg));
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.DrawEllipse(Shadow, null, new Point(bx, 0), brx + 1, bry + 1);
            dc.DrawEllipse(Shadow, null, head, 8.6, 9.2);
            dc.Pop(); dc.Pop(); dc.Pop();

            dc.PushTransform(new RotateTransform(deg));
            dc.PushTransform(new ScaleTransform(scale, scale));
            if (!tailLast) Tail(dc, t0, t1, t2, t3);
            if (!bellyUp) foreach (Point p in paws) dc.DrawEllipse(Fur, Edge, p, 3.7, 2.9);

            var body = new EllipseGeometry(new Point(bx, 0), brx, bry);
            dc.DrawGeometry(Fur, null, body);
            dc.PushClip(body);
            double kx = brx / 17, ky = bry / 10.5;
            dc.DrawEllipse(Orange, null, new Point(bx - 12.5 * kx, -1 * ky), 9 * kx, 10 * ky);          // rump saddle
            dc.PushTransform(new RotateTransform(-24, bx + 1.5 * kx, 1.5 * ky));
            dc.DrawEllipse(Orange, null, new Point(bx + 1.5 * kx, 1.5 * ky), 3.3 * kx, 9.5 * ky);       // side stripe
            dc.Pop();
            dc.DrawEllipse(Orange, null, new Point(bx + 9.5 * kx, -8 * ky), 5 * kx, 4.2 * ky);          // shoulder patch
            dc.DrawLine(Mark, new Point(bx - 11 * kx, -6 * ky), new Point(bx - 11 * kx, 4 * ky));
            dc.DrawLine(Mark, new Point(bx - 15 * kx, -4 * ky), new Point(bx - 15 * kx, 3 * ky));
            if (bellyUp)
            {
                // the pale tummy: the markings only show at the sides
                dc.DrawEllipse(Fur, null, new Point(bx + 1.5, 0), brx * 0.74, bry * 0.66);
                dc.DrawEllipse(Tummy, null, new Point(bx + 2.5, 0), brx * 0.34, bry * 0.34);
            }
            dc.Pop();
            dc.DrawGeometry(null, Edge, body);
            if (bellyUp)
                foreach (Point p in paws)
                {
                    dc.DrawEllipse(Fur, Edge, p, 3.9, 3.1);
                    dc.DrawEllipse(Pink, null, new Point(p.X + 0.6, p.Y), 1.5, 1.2);
                }

            dc.PushTransform(new TranslateTransform(head.X, head.Y));
            dc.PushTransform(new RotateTransform(hang * 180 / Math.PI));
            Head(dc, eyesClosed);
            dc.Pop(); dc.Pop();
            if (tailLast) Tail(dc, t0, t1, t2, t3);

            dc.Pop(); dc.Pop(); dc.Pop();
        }

        static void Tail(DrawingContext dc, Point p0, Point p1, Point p2, Point p3)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(p0, false, false);
                c.BezierTo(p1, p2, p3, true, true);
            }
            g.Freeze();
            dc.DrawGeometry(null, TailEdge, g);
            dc.DrawGeometry(null, TailFur, g);
            dc.DrawGeometry(null, TailStripe, g);
        }

        // head-local space: centre at 0,0, nose towards +X
        static void Head(DrawingContext dc, bool eyesClosed)
        {
            const double cr = 8.7, ccx = -1.6;
            double ca = 112 * Math.PI / 180;
            Ui.Arc(dc, CollarPen, new Point(ccx + cr * Math.Cos(ca), cr * Math.Sin(ca)), new Point(ccx + cr * Math.Cos(ca), -cr * Math.Sin(ca)), cr, true);
            var skull = new EllipseGeometry(new Point(0, 0), 8, 8.8);
            dc.DrawGeometry(Fur, null, skull);
            dc.PushClip(skull);
            dc.DrawEllipse(Orange, null, new Point(-2.6, -5.7), 6.2, 4.7);
            dc.DrawEllipse(Orange, null, new Point(-2.6, 5.7), 6.2, 4.7);
            dc.Pop();
            dc.DrawGeometry(null, Edge, skull);
            Ear(dc, -1);
            Ear(dc, 1);
            for (int s = -1; s <= 1; s += 2)
            {
                dc.DrawLine(Whisker, new Point(6.0, 2.6 * s), new Point(10.6, 8.0 * s));
                dc.DrawLine(Whisker, new Point(5.4, 3.2 * s), new Point(7.6, 10.0 * s));
                if (eyesClosed) dc.DrawLine(Lid, new Point(3.4, 3.5 * s), new Point(5.6, 3.5 * s));
                else dc.DrawEllipse(Eye, null, new Point(4.5, 3.5 * s), 1.2, 1.4);
            }
            dc.DrawEllipse(Pink, null, new Point(7.8, 0), 1.1, 1.4);
        }

        static void Ear(DrawingContext dc, int s)
        {
            Point a = new Point(1.6, 6.0 * s), b = new Point(-5.2, 7.2 * s), tip = new Point(-3.0, 13.4 * s);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(a, true, true);
                c.LineTo(b, true, true);
                c.LineTo(tip, true, true);
            }
            g.Freeze();
            dc.DrawGeometry(Orange, EarEdge, g);
            Point m = new Point((a.X + b.X + tip.X) / 3, (a.Y + b.Y + tip.Y) / 3);
            var inner = new StreamGeometry();
            using (var c = inner.Open())
            {
                c.BeginFigure(Mix(a, m, 0.5), true, true);
                c.LineTo(Mix(b, m, 0.5), true, true);
                c.LineTo(Mix(tip, m, 0.45), true, true);
            }
            inner.Freeze();
            dc.DrawGeometry(Pink, null, inner);
        }

        // every pose side by side, for checking the drawing
        public static void SaveSheet(string path)
        {
            CatPose[] poses = { CatPose.Walk, CatPose.Walk, CatPose.Sit, CatPose.Groom, CatPose.Loaf, CatPose.Sleep, CatPose.Stretch, CatPose.Belly, CatPose.Bask };
            int w = 210 * poses.Length, h = 190;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Ui.B(Ui.C(0xDDF3E9)), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(Brushes.White, null, new Rect(0, h / 2, w, h / 2));
                for (int i = 0; i < poses.Length; i++)
                    Draw(dc, new Point(105 + i * 210, h / 2), i == 1 ? 0.6 : 0, poses[i], i == 1 ? 2.3 : 0.7, i == 1 ? 4.2 : 0.9,
                        poses[i] == CatPose.Groom ? 1.15 : (i == 2 ? 0.7 : 0), 1.0, 2.0);
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }

    // Where the cat may walk: room interiors, the door of each room, and the lanes (halls / outside) that join them.
    class CatMap
    {
        public Rect Plan;
        public double OutsideX;
        public List<Rect> Rooms = new List<Rect>();
        public List<Point> DoorIn = new List<Point>();
        public List<int> Lane = new List<int>();
        public List<double> LaneY = new List<double>();
        public List<bool> LaneHall = new List<bool>();
        public List<Point> Naps = new List<Point>();
        public List<int> NapRoom = new List<int>();
        public List<string> Names = new List<string>();
        public List<Point> Seats = new List<Point>();
        public List<double> Floor = new List<double>();         // per room: the folders reach down to here, below it the floor is free
        public int Lobby = -1;                                  // the lobby in the middle of the first hall (the last entry of Rooms), or -1
        public int RealRooms { get { return Lobby >= 0 ? Lobby : Rooms.Count; } }
        // windows the cat may lie under: the spot on the floor, the window (middle of it, on the inside face of the wall),
        // the way the light falls (from the window into the room), how wide it is, which room, and how good a spot it is
        public List<Point> Suns = new List<Point>(), SunWin = new List<Point>();
        public List<Vector> SunDir = new List<Vector>();
        public List<double> SunLen = new List<double>(), SunWeight = new List<double>();
        public List<int> SunRoom = new List<int>();
        public const double SunSlant = 0.22, SunDepth = 54;

        // a spot just outside the entrance (the left end of the first hall): where people take their breaks
        public Point Outside
        {
            get
            {
                for (int k = 0; k < LaneY.Count; k++) if (LaneHall[k]) return new Point(OutsideX - 2, LaneY[k] - 10);
                return new Point(OutsideX, LaneY.Count > 0 ? LaneY[0] - 30 : Plan.Bottom);
            }
        }

        // waypoints from inside room a to a spot outside
        // where the smokers stand: outside the building, above the top wall, towards the right
        public Point SmokeSpot { get { return new Point(Plan.Left + Plan.Width * 0.84, Plan.Top - 17); } }

        public List<Point> WayOut(int a, Point spot)
        {
            var path = new List<Point>();
            int lane = Lane[a];
            path.Add(DoorIn[a]);
            path.Add(new Point(DoorIn[a].X, LaneY[lane]));
            if (LaneHall[lane]) path.Add(new Point(Plan.Left + 18, LaneY[lane]));
            path.Add(new Point(OutsideX, LaneY[lane]));
            if (Math.Abs(spot.Y - LaneY[lane]) > 14) path.Add(new Point(OutsideX, spot.Y));
            path.Add(spot);
            return path;
        }

        // waypoints from inside room a to target inside room b (through the doors and halls)
        public List<Point> Way(int a, int b, Point target)
        {
            var path = new List<Point>();
            if (a != b)
            {
                int la = Lane[a], lb = Lane[b];
                path.Add(DoorIn[a]);
                path.Add(new Point(DoorIn[a].X, LaneY[la]));
                if (la != lb)
                {
                    if (LaneHall[la]) path.Add(new Point(Plan.Left + 18, LaneY[la]));
                    path.Add(new Point(OutsideX, LaneY[la]));
                    path.Add(new Point(OutsideX, LaneY[lb]));
                    if (LaneHall[lb]) path.Add(new Point(Plan.Left + 18, LaneY[lb]));
                }
                path.Add(new Point(DoorIn[b].X, LaneY[lb]));
                path.Add(DoorIn[b]);
            }
            path.Add(target);
            return path;
        }

        // from inside room a to a point on a corridor (lane)
        public List<Point> WayToLane(int a, int lane, Point target)
        {
            var path = new List<Point>();
            int la = Lane[a];
            path.Add(DoorIn[a]);
            path.Add(new Point(DoorIn[a].X, LaneY[la]));
            if (la != lane)
            {
                if (LaneHall[la]) path.Add(new Point(Plan.Left + 18, LaneY[la]));
                path.Add(new Point(OutsideX, LaneY[la]));
                path.Add(new Point(OutsideX, LaneY[lane]));
                if (LaneHall[lane]) path.Add(new Point(Plan.Left + 18, LaneY[lane]));
            }
            path.Add(new Point(target.X, LaneY[lane]));
            path.Add(target);
            return path;
        }

        public bool Valid { get { return Rooms.Count > 0 && LaneY.Count > 0 && Plan.Width > 1 && Plan.Height > 1; } }

        public bool Same(CatMap o)
        {
            if (o == null || o.Plan != Plan || o.Rooms.Count != Rooms.Count || o.LaneY.Count != LaneY.Count || o.Naps.Count != Naps.Count) return false;
            for (int i = 0; i < Rooms.Count; i++) if (o.Rooms[i] != Rooms[i] || o.DoorIn[i] != DoorIn[i] || o.Lane[i] != Lane[i]) return false;
            for (int i = 0; i < Naps.Count; i++) if (o.Naps[i] != Naps[i]) return false;
            if (o.Suns.Count != Suns.Count) return false;
            for (int i = 0; i < Suns.Count; i++) if (o.Suns[i] != Suns[i] || o.SunWeight[i] != SunWeight[i]) return false;
            if (o.Names.Count != Names.Count) return false;
            for (int i = 0; i < Names.Count; i++) if (o.Names[i] != Names[i]) return false;
            return true;
        }

        // true when p is in a room, a doorway, a hall or on the outside path (never inside a wall)
        public bool Walkable(Point p)
        {
            for (int i = 0; i < Rooms.Count; i++)
            {
                Rect r = Rooms[i];
                r.Inflate(16, 16);
                if (r.Contains(p)) return true;
                double ly = LaneY[Lane[i]], y0 = Math.Min(DoorIn[i].Y, ly), y1 = Math.Max(DoorIn[i].Y, ly);
                if (Math.Abs(p.X - DoorIn[i].X) <= 9 && p.Y >= y0 - 4 && p.Y <= y1 + 4) return true;
            }
            for (int k = 0; k < LaneY.Count; k++)
                if (Math.Abs(p.Y - LaneY[k]) <= (LaneHall[k] ? 24 : 12) && p.X >= OutsideX - 8 && p.X <= Plan.Right) return true;
            return Math.Abs(p.X - OutsideX) <= 10 && p.Y >= Plan.Top && p.Y <= Plan.Bottom + 30;
        }
    }

    // The cat itself: a small state machine (walk / sit / groom / loaf / sleep / stretch) drawn above the plan.
    // It also has two errands: a fuss beside somebody's chair with a rest at their feet, and a lie in the sun under a window.
    class CatLayer : FrameworkElement
    {
        enum Mode { Walk, Sit, Groom, Loaf, Sleep, Stretch, Belly, Bask }
        enum Errand { None, Friend, Sun }

        public const double Scale = 1.1;
        public CatMap Map;
        public PeopleLayer People;          // so that the cat can find somebody to sit with
        public bool SunAlways;              // for the self-test: the sun is in the windows at any hour
        public Point Pos;
        public double Travelled;
        Random rnd;
        readonly List<Point> path = new List<Point>();
        Mode mode = Mode.Sit;
        double heading, t, dur = 1.5, speed = 24, gait, tail, tailRate = 1.8, headTurn, headWant, breath, legT;
        double pounceCool = 10, mouseHot, sayT, holdT, petT, loveT, sunShow, legMax = 20;
        string sayText = "야옹~";
        int room, destRoom, zoomLeft, friend = -1, sunAt = -1, rubLeft;
        bool napNext, sleepAfterLoaf;
        Errand errand = Errand.None, wish = Errand.None;
        Point rubA, rubB;
        Point lastMouse;
        bool watchNow;
        public bool Active;
        static readonly string[] Cute = { "귀여워~", "왔어?", "아이 예뻐~" };

        public CatLayer(int seed)
        {
            rnd = seed < 0 ? new Random() : new Random(seed);
            IsHitTestVisible = false;
        }

        public string ModeName { get { return mode.ToString(); } }

        // One tick of the window's animation clock. Returns true while the cat is on the move.
        // Sitting, loafing or asleep only the tail and the breathing move, so those are redrawn on the slow frames only.
        public bool Away;             // carrying somebody home (the people layer draws it then)
        public Func<DateTime, Point?> Gathering;      // where it should be while everybody builds the igloo (null: its own life)
        bool toMeet;
        public void Back() { Away = false; lastSlot = long.MinValue; InvalidateVisual(); }

        public bool Tick(double dt, Point? mouse, bool slowFrame)
        {
            if (!Active || !IsVisible) return false;
            if (Away) { InvalidateVisual(); return false; }
            Step(dt, mouse);
            bool busy = mode == Mode.Walk || mode == Mode.Stretch || mode == Mode.Groom || mode == Mode.Belly || sayT > 0 || watchNow || petT > 0 || loveT > 0
                || (sunShow > 0.01 && sunShow < 0.99);
            if (busy || slowFrame) InvalidateVisual();
            return busy;
        }

        // ---- geometry helpers
        static double Norm(double a)
        {
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a < -Math.PI) a += 2 * Math.PI;
            return a;
        }
        Point RandomIn(Rect r) { return new Point(r.X + rnd.NextDouble() * r.Width, r.Y + rnd.NextDouble() * r.Height); }
        static Point ClampTo(Rect r, Point p) { return new Point(Store.Clamp(p.X, r.Left, r.Right), Store.Clamp(p.Y, r.Top, r.Bottom)); }

        public void SetMap(CatMap m)
        {
            CatMap old = Map;
            if (m != null && m.Same(old)) return;
            Map = m;
            sunAt = -1;
            sunShow = 0;
            if (m == null || !m.Valid) return;
            lastSlot = long.MinValue;           // a new plan: take up the slot's place in it again
            if (old == null || !old.Valid)
            {
                room = rnd.Next(m.Rooms.Count);
                Pos = RandomIn(m.Rooms[room]);
                heading = rnd.NextDouble() * Math.PI * 2;
                Begin(Mode.Sit, 1.5);
                return;
            }
            // keep the same relative spot in the plan, then make sure that spot is walkable
            double u = (Pos.X - old.Plan.X) / old.Plan.Width, v = (Pos.Y - old.Plan.Y) / old.Plan.Height;
            Pos = new Point(m.Plan.X + u * m.Plan.Width, m.Plan.Y + v * m.Plan.Height);
            Settle();
        }

        void Settle()
        {
            path.Clear();
            napNext = false;
            zoomLeft = 0;
            errand = Errand.None;
            wish = Errand.None;
            rubLeft = 0;
            int best = 0;
            double bestD = double.MaxValue;
            for (int i = 0; i < Map.Rooms.Count; i++)
            {
                Rect r = Map.Rooms[i];
                double dx = Math.Max(Math.Max(r.Left - Pos.X, 0), Pos.X - r.Right), dy = Math.Max(Math.Max(r.Top - Pos.Y, 0), Pos.Y - r.Bottom);
                double d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = i; }
            }
            bool inHall = false;
            if (bestD > 0)
                for (int k = 0; k < Map.LaneY.Count && !inHall; k++)
                    if (Map.LaneHall[k] && Math.Abs(Pos.Y - Map.LaneY[k]) < 16 && Pos.X > Map.Plan.Left + 12 && Pos.X < Map.Plan.Right - 12)
                    {
                        room = -1 - k;
                        Pos = new Point(Pos.X, Map.LaneY[k]);
                        inHall = true;
                    }
            if (!inHall)
            {
                room = best;
                Pos = ClampTo(Map.Rooms[best], Pos);
            }
            destRoom = room;
            if (mode == Mode.Walk || mode == Mode.Stretch || mode == Mode.Bask || mode == Mode.Belly) Begin(Mode.Sit, 1.0);
        }

        // ---- visitors
        // the room the cat is standing in, or -1 while it is in a hall, a doorway or outside
        public int RoomAt()
        {
            if (Map == null || !Map.Valid) return -1;
            for (int i = 0; i < Map.Rooms.Count; i++) if (Map.Rooms[i].Contains(Pos)) return i;
            return -1;
        }

        // Somebody is coming over: the cat stays where it is for that many seconds. False while it is between rooms.
        public bool Hold(double seconds)
        {
            int at = RoomAt();
            if (at < 0) return false;
            if (mode == Mode.Walk || mode == Mode.Stretch)
            {
                path.Clear();
                napNext = false;
                zoomLeft = 0;
                errand = Errand.None;
                rubLeft = 0;
                room = at;
                destRoom = at;
                Begin(Mode.Sit, 4);
            }
            if (seconds > holdT) holdT = seconds;
            return true;
        }

        // called every tick while a hand is on the cat
        public void Pet()
        {
            if (petT <= 0) { sayText = "골골골~"; sayT = 1.8; }
            petT = 0.5;
        }

        // ---- behaviour
        void Begin(Mode m, double seconds)
        {
            mode = m;
            t = 0;
            dur = seconds;
            headWant = 0;
            tailRate = m == Mode.Sit ? 1.8 : m == Mode.Groom ? 1.2 : m == Mode.Loaf ? 0.9 : m == Mode.Sleep ? 0.25 : m == Mode.Belly ? 5.5 : m == Mode.Bask ? 0.6 : 0;
            if (m == Mode.Sit && holdT <= 0 && rnd.NextDouble() < 0.1) { sayText = "야옹~"; sayT = 1.6; }
        }

        void BeginWalk()
        {
            mode = Mode.Walk;
            t = 0;
            legT = 0;
            headWant = 0;
            tailRate = speed > 50 ? 7 : 3.6;
        }

        int RandomOtherRoom()
        {
            int n = Map.Rooms.Count;
            if (n <= 1) return 0;
            int b = rnd.Next(n - 1);
            return b >= room && room >= 0 ? b + 1 : b;
        }

        // an unhurried walk: a cat at home ambles
        void Wander()
        {
            if (room < 0 || room >= Map.Rooms.Count) { Go(rnd.Next(Map.Rooms.Count), 28, null); return; }
            Point target = Pos;
            for (int i = 0; i < 8; i++)
            {
                target = RandomIn(Map.Rooms[room]);
                if ((target - Pos).Length > 50) break;
            }
            path.Clear();
            path.Add(target);
            destRoom = room;
            speed = 20 + rnd.NextDouble() * 8;
            BeginWalk();
        }

        // walk to room b (through the doors), ending at spot or somewhere random in it
        void Go(int b, double v, Point? spot)
        {
            if (b < 0 || b >= Map.Rooms.Count) { Begin(Mode.Sit, 2); return; }
            Point target = spot.HasValue ? spot.Value : RandomIn(Map.Rooms[b]);
            path.Clear();
            if (b != room)
            {
                int lane;
                if (room >= 0 && room < Map.Rooms.Count)
                {
                    lane = Map.Lane[room];
                    path.Add(Map.DoorIn[room]);
                    path.Add(new Point(Map.DoorIn[room].X, Map.LaneY[lane]));
                }
                else lane = Math.Min(Map.LaneY.Count - 1, Math.Max(0, -1 - room));
                AlongLanes(lane, Map.Lane[b], Map.DoorIn[b].X);
                path.Add(Map.DoorIn[b]);
            }
            path.Add(target);
            destRoom = b;
            speed = v;
            BeginWalk();
        }

        // from lane `from` to x in lane `to`; different lanes are joined outside, along the left side of the building
        void AlongLanes(int from, int to, double x)
        {
            if (from != to)
            {
                if (Map.LaneHall[from]) path.Add(new Point(Map.Plan.Left + 18, Map.LaneY[from]));
                path.Add(new Point(Map.OutsideX, Map.LaneY[from]));
                path.Add(new Point(Map.OutsideX, Map.LaneY[to]));
                if (Map.LaneHall[to]) path.Add(new Point(Map.Plan.Left + 18, Map.LaneY[to]));
            }
            path.Add(new Point(x, Map.LaneY[to]));
        }

        void GoHall()
        {
            var halls = new List<int>();
            for (int k = 0; k < Map.LaneY.Count; k++) if (Map.LaneHall[k]) halls.Add(k);
            if (halls.Count == 0 || room < 0 || room >= Map.Rooms.Count) { Wander(); return; }
            int kk = halls[rnd.Next(halls.Count)], lane = Map.Lane[room];
            path.Clear();
            path.Add(Map.DoorIn[room]);
            path.Add(new Point(Map.DoorIn[room].X, Map.LaneY[lane]));
            AlongLanes(lane, kk, Map.Plan.Left + 60 + rnd.NextDouble() * Math.Max(10, Map.Plan.Width - 110));
            destRoom = -1 - kk;
            speed = 28;
            BeginWalk();
        }

        void GoNap()
        {
            if (Map.Naps.Count == 0 || room < 0)
            {
                sleepAfterLoaf = true;
                Begin(Mode.Loaf, 4);
                return;
            }
            int s = rnd.Next(Map.Naps.Count);
            napNext = true;
            Go(Map.NapRoom[s], 26, Map.Naps[s]);
        }

        PersonSim Friend() { return People != null && friend >= 0 && friend < People.Sims.Count ? People.Sims[friend] : null; }

        // off to somebody who is sitting at a desk: weave about beside the chair, show its belly, then rest at their feet
        bool GoFriend()
        {
            if (People == null) return false;
            var sitting = new List<PersonSim>();
            foreach (PersonSim s in People.Sims) if (s.Seated && s.RoomNow >= 0 && s.RoomNow < Map.Rooms.Count) sitting.Add(s);
            if (sitting.Count == 0) return false;
            PersonSim who = sitting[rnd.Next(sitting.Count)];
            Rect r = Map.Rooms[who.RoomNow];
            // It weaves between two spots and ends on the second. Above the chair where there is floor, otherwise behind it;
            // never up and to the right, where the speech bubble of whoever sits there goes.
            if (who.Pos.Y - r.Top > 40)
            {
                rubA = ClampTo(r, new Point(who.Pos.X + 8, who.Pos.Y - 28));
                rubB = ClampTo(r, new Point(who.Pos.X - 30, who.Pos.Y - 26));
            }
            else
            {
                rubA = ClampTo(r, new Point(who.Pos.X - 30, who.Pos.Y + 6));
                rubB = ClampTo(r, new Point(who.Pos.X - 46, who.Pos.Y - 6));
            }
            friend = who.Index;
            errand = Errand.Friend;
            rubLeft = 3 + rnd.Next(2);
            Go(who.RoomNow, 26, rubA);
            return true;
        }

        // off to lie in the sun under a window. By day only, unless it is asked to (force).
        bool GoSun(bool force)
        {
            if (Map.Suns.Count == 0) return false;
            int hour = DateTime.Now.Hour;
            if (!force && !SunAlways && (hour < 7 || hour >= 18)) return false;
            double total = 0;
            foreach (double w in Map.SunWeight) total += w;
            if (total <= 0) return false;
            double pick = rnd.NextDouble() * total;
            int s = 0;
            for (int i = 0; i < Map.Suns.Count; i++)
            {
                if (Map.SunWeight[i] <= 0) continue;
                s = i;
                pick -= Map.SunWeight[i];
                if (pick < 0) break;
            }
            sunAt = s;
            sunShow = 0;
            errand = Errand.Sun;
            Go(Map.SunRoom[s], 28, Map.Suns[s]);
            return true;
        }

        // From the menu: go and be sweet to somebody now (sun false), or go and lie in the sun now (sun true).
        // Between two rooms it finishes the way it is on first.
        public void Ask(bool sun)
        {
            if (Map == null || !Map.Valid) return;
            wish = sun ? Errand.Sun : Errand.Friend;
            int at = RoomAt();
            if (at < 0 && mode == Mode.Walk) return;
            if (at >= 0) room = at;
            if (!Grant()) { sayText = "야옹?"; sayT = 1.6; }
        }

        bool Grant()
        {
            Errand w = wish;
            wish = Errand.None;
            path.Clear();
            napNext = false;
            zoomLeft = 0;
            errand = Errand.None;
            rubLeft = 0;
            bool ok = w == Errand.Friend ? GoFriend() : w == Errand.Sun && GoSun(true);
            if (!ok && mode == Mode.Walk) Begin(Mode.Sit, 2);
            return ok;
        }

        void Arrive()
        {
            room = destRoom;
            if (wish != Errand.None && Grant()) return;
            if (errand == Errand.Friend)
            {
                PersonSim sitter = Friend();
                if (sitter == null || !sitter.Seated || sitter.RoomNow != room)
                {
                    // they got up while it was on its way
                    errand = Errand.None;
                    rubLeft = 0;
                    sayText = "야옹?";
                    sayT = 1.6;
                    Begin(Mode.Sit, 3 + rnd.NextDouble() * 3);
                    return;
                }
                if (rubLeft > 0)
                {
                    // to and fro beside the chair, rubbing against it
                    if (loveT <= 0) { sayText = "야옹~"; sayT = 1.6; }
                    rubLeft--;
                    path.Clear();
                    path.Add(rubLeft % 2 == 0 ? rubB : rubA);
                    speed = 15;
                    loveT = 3.5;
                    BeginWalk();
                    return;
                }
                errand = Errand.None;
                sitter.Notice(Cute[rnd.Next(Cute.Length)]);
                loveT = 5;
                Begin(Mode.Belly, 3.5 + rnd.NextDouble() * 2);
                return;
            }
            if (errand == Errand.Sun)
            {
                errand = Errand.None;
                if (sunAt >= 0 && sunAt < Map.Suns.Count && room >= 0)
                {
                    // along the window, legs towards the room
                    Vector d = Map.SunDir[sunAt];
                    heading = Norm(Math.Atan2(-d.X, d.Y) + (rnd.NextDouble() - 0.5) * 0.3);
                    sayText = "따뜻해~";
                    sayT = 1.8;
                    Begin(Mode.Bask, 30 + rnd.NextDouble() * 40);
                    return;
                }
            }
            if (napNext)
            {
                napNext = false;
                sleepAfterLoaf = true;
                Begin(Mode.Loaf, 3 + rnd.NextDouble() * 3);
                return;
            }
            if (zoomLeft > 0 && room >= 0)
            {
                zoomLeft--;
                Go(RandomOtherRoom(), 80, null);
                return;
            }
            double r = rnd.NextDouble();
            if (room < 0 || r < 0.50) Begin(Mode.Sit, 3 + rnd.NextDouble() * 6);
            else if (r < 0.66) Begin(Mode.Groom, 3 + rnd.NextDouble() * 3);
            else if (r < 0.82) Begin(Mode.Loaf, 8 + rnd.NextDouble() * 12);
            else Wander();
        }

        void Next()
        {
            double r = rnd.NextDouble();
            switch (mode)
            {
                case Mode.Sleep:
                case Mode.Bask:
                    Begin(Mode.Stretch, 1.4);
                    break;
                case Mode.Stretch:
                    Wander();
                    break;
                case Mode.Belly:
                    // it has had its fuss: now a rest where it is, at their feet
                    sleepAfterLoaf = r < 0.5;
                    Begin(Mode.Loaf, 12 + rnd.NextDouble() * 18);
                    break;
                case Mode.Loaf:
                    if (sleepAfterLoaf || r < 0.3)
                    {
                        sleepAfterLoaf = false;
                        Begin(Mode.Sleep, 18 + rnd.NextDouble() * 30);
                    }
                    else Begin(Mode.Stretch, 1.4);
                    break;
                case Mode.Groom:
                    if (r < 0.6) Begin(Mode.Sit, 2 + rnd.NextDouble() * 3); else Wander();
                    break;
                default:
                    if (room < 0) Go(rnd.Next(Map.Rooms.Count), 28, null);
                    else if (r < 0.26) Wander();
                    else if (r < 0.40) Go(RandomOtherRoom(), 28, null);
                    else if (r < 0.50) Begin(Mode.Groom, 3 + rnd.NextDouble() * 3);
                    else if (r < 0.61) Begin(Mode.Loaf, 8 + rnd.NextDouble() * 12);
                    else if (r < 0.76) { if (!GoFriend()) Wander(); }
                    else if (r < 0.87) { if (!GoSun(false)) Begin(Mode.Loaf, 8 + rnd.NextDouble() * 12); }
                    else if (r < 0.90) { zoomLeft = 1; Go(RandomOtherRoom(), 80, null); }
                    else if (r < 0.95) GoHall();
                    else GoNap();
                    break;
            }
        }

        // one tick of cat life. mouse is the pointer position over the plan, or null when it is elsewhere.
        // The cat's day is cut into slots of a few minutes. At the start of each one every launcher makes the same choice
        // (from the date and the slot), so the cat goes to the same room or does the same thing on every screen; in
        // between it lives its own little life, and the next slot brings them together again.
        public const double SlotSeconds = 150;
        public Func<DateTime> Clock = () => DateTime.Now;
        long lastSlot = long.MinValue;
        public int SlotsSynced;

        static uint SlotHash(long a)
        {
            unchecked
            {
                ulong x = (ulong)a * 0x9E3779B97F4A7C15UL;
                x ^= x >> 31; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 27;
                return (uint)(x >> 16);
            }
        }

        void SyncSlot(DateTime now)
        {
            long day = now.Year * 372 + now.Month * 31 + now.Day;
            long slot = day * 1000 + (long)Math.Floor(now.TimeOfDay.TotalSeconds / SlotSeconds);
            if (slot == lastSlot) return;
            bool first = lastSlot == long.MinValue;
            lastSlot = slot;
            uint h = SlotHash(slot);
            rnd = new Random((int)(h & 0x7fffffff));
            SlotsSynced++;
            int n = Map.Rooms.Count, target = (int)(SlotHash(slot + 77) % (uint)n);
            if (first)
            {
                // where it is when the launcher starts: the same room for everybody
                room = (int)(SlotHash(slot + 13) % (uint)n);
                Pos = new Point(Map.Rooms[room].X + Map.Rooms[room].Width / 2, Map.Rooms[room].Y + Map.Rooms[room].Height * 0.65);
                path.Clear();
            }
            if (Gathering != null && Gathering(now).HasValue) return;       // with everybody at the igloo
            if (holdT > 0) return;          // somebody is stroking it: it stays for that
            double r = (h % 1000) / 1000.0;
            if (r < 0.14 && GoSun(false)) return;
            if (r >= 0.14 && r < 0.28 && GoFriend()) return;
            if (r >= 0.28 && r < 0.36 && Map.Naps.Count > 0) { GoNap(); return; }
            if (room == target) Begin(r < 0.6 ? Mode.Loaf : Mode.Sit, 8 + rnd.NextDouble() * 12);
            else Go(target, 28, null);
        }

        public void Step(double dt, Point? mouse)
        {
            if (Map == null || !Map.Valid) return;
            SyncSlot(Clock());
            if (room >= Map.Rooms.Count) Settle();
            if (dt > 0.1) dt = 0.1;
            t += dt;
            tail += dt * tailRate;
            breath += dt * 2.1;
            pounceCool -= dt;
            if (sayT > 0) sayT -= dt;
            if (holdT > 0) holdT -= dt;
            if (petT > 0) petT -= dt;
            if (loveT > 0) loveT -= dt;
            headTurn += Store.Clamp(headWant - headTurn, -3.5 * dt, 3.5 * dt);
            if (Meet()) return;

            // the patch of sunlight comes up as the cat gets to the window, and goes when it leaves
            bool sunny = mode == Mode.Bask || (errand == Errand.Sun && mode == Mode.Walk && path.Count <= 1);
            sunShow = Store.Clamp(sunShow + (sunny ? 0.9 : -0.45) * dt, 0, 1);

            // a moving pointer in the same room is interesting
            bool watching = false;
            if (mouse.HasValue)
            {
                Point mp = mouse.Value;
                mouseHot = (mp - lastMouse).Length > 1.5 ? 1.2 : Math.Max(0, mouseHot - dt);
                lastMouse = mp;
                if (mouseHot > 0 && room >= 0 && (mode == Mode.Sit || mode == Mode.Loaf))
                {
                    Rect r = Map.Rooms[room];
                    r.Inflate(12, 12);
                    if (r.Contains(mp))
                    {
                        watching = true;
                        Vector d = mp - Pos;
                        headWant = Store.Clamp(Norm(Math.Atan2(d.Y, d.X) - heading), -1.1, 1.1);
                        if (mode == Mode.Sit && holdT <= 0 && pounceCool <= 0 && d.Length > 40 && rnd.NextDouble() < dt * 0.3)
                        {
                            pounceCool = 20 + rnd.NextDouble() * 20;
                            path.Clear();
                            path.Add(ClampTo(Map.Rooms[room], mp));
                            destRoom = room;
                            speed = 60;
                            BeginWalk();
                        }
                    }
                }
            }
            else mouseHot = 0;
            watchNow = watching;

            if (mode == Mode.Walk)
            {
                if (path.Count == 0) { Arrive(); return; }
                Point target = path[0];
                Vector d = target - Pos;
                double dist = d.Length;
                if (legT == 0) legMax = dist / Math.Max(8, speed) * 2.5 + 6;      // far longer than that on one stretch: it is stuck
                legT += dt;
                if (dist < (path.Count == 1 ? 2.5 : 4.5) || legT > legMax)
                {
                    if (legT > legMax) Pos = target;
                    path.RemoveAt(0);
                    legT = 0;
                    return;
                }
                double err = Norm(Math.Atan2(d.Y, d.X) - heading);
                double turn = (speed > 50 ? 7.0 : 4.2) * (1 + 28 / (dist + 4));
                heading = Norm(heading + Store.Clamp(err, -turn * dt, turn * dt));
                double f = Math.Abs(err) > 1.3 ? 0.12 : 0.3 + 0.7 * Math.Cos(err);
                double step = Math.Min(speed * f * dt, dist);
                Pos = new Point(Pos.X + Math.Cos(heading) * step, Pos.Y + Math.Sin(heading) * step);
                gait += step * 0.25;
                Travelled += step;
            }
            else
            {
                if (mode == Mode.Sit && !watching && rnd.NextDouble() < dt * 0.45) headWant = (rnd.NextDouble() - 0.5) * 1.7;
                if (t >= dur)
                {
                    if (holdT > 0) t = Math.Max(0, dur - 1);      // company: stay put a little longer
                    else Next();
                }
            }
        }

        // the igloo: off to its place beside it, and there it loafs, grooms or sits until four
        bool Meet()
        {
            Point? meet = Gathering != null ? Gathering(Clock()) : null;
            if (!meet.HasValue || holdT > 0) { toMeet = false; return false; }
            Point g = meet.Value;
            if ((Pos - g).Length > 7)
            {
                if (mode != Mode.Walk || !toMeet) GoMeet(g);
                return false;           // the walk itself goes on as usual
            }
            toMeet = false;
            if (mode == Mode.Walk || mode == Mode.Stretch || mode == Mode.Bask || mode == Mode.Belly || mode == Mode.Sleep || t >= dur)
            {
                errand = Errand.None;
                double r = rnd.NextDouble();
                Begin(r < 0.55 ? Mode.Loaf : r < 0.8 ? Mode.Groom : Mode.Sit, 20 + rnd.NextDouble() * 25);
                heading = Math.PI;          // turned to the igloo
            }
            return false;
        }

        void GoMeet(Point g)
        {
            errand = Errand.None;
            wish = Errand.None;
            napNext = false;
            zoomLeft = 0;
            rubLeft = 0;
            toMeet = true;
            int b = -1;
            if (Map.Lobby >= 0 && Map.Lobby < Map.Rooms.Count && Map.Rooms[Map.Lobby].Contains(g)) b = Map.Lobby;
            for (int i = 0; i < Map.Rooms.Count && b < 0; i++) if (Map.Rooms[i].Contains(g)) b = i;
            if (b >= 0) { Go(b, 34, g); return; }
            // in the corridor
            int lane = 0;
            for (int k = 1; k < Map.LaneY.Count; k++) if (Math.Abs(Map.LaneY[k] - g.Y) < Math.Abs(Map.LaneY[lane] - g.Y)) lane = k;
            path.Clear();
            int from;
            if (room >= 0 && room < Map.Rooms.Count)
            {
                from = Map.Lane[room];
                path.Add(Map.DoorIn[room]);
                path.Add(new Point(Map.DoorIn[room].X, Map.LaneY[from]));
            }
            else from = Math.Min(Map.LaneY.Count - 1, Math.Max(0, -1 - room));
            AlongLanes(from, lane, g.X);
            path.Add(g);
            destRoom = -1 - lane;
            speed = 34;
            BeginWalk();
        }

        // the light a window throws on the floor: two or three panes, slanting a little
        static void DrawSun(DrawingContext dc, Point win, Vector dir, double len, double show)
        {
            var across = new Vector(-dir.Y, dir.X);
            int panes = len < 70 ? 2 : 3;
            double gap = 3, pane = (len - gap * (panes - 1)) / panes, near = 3, far = CatMap.SunDepth;
            Brush warm = Ui.B(Color.FromArgb((byte)(120 * show), 255, 221, 112)), glow = Ui.B(Color.FromArgb((byte)(44 * show), 255, 240, 176));
            bool sideways = Math.Abs(dir.X) > 0.5;
            double mid = (near + far) / 2;
            dc.DrawEllipse(glow, null, win + across * (CatMap.SunSlant * mid) + dir * mid, sideways ? far * 0.72 : len * 0.66, sideways ? len * 0.66 : far * 0.72);
            for (int i = 0; i < panes; i++)
            {
                double u0 = -len / 2 + i * (pane + gap), u1 = u0 + pane;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(win + across * (u0 + CatMap.SunSlant * near) + dir * near, true, true);
                    c.LineTo(win + across * (u1 + CatMap.SunSlant * near) + dir * near, true, false);
                    c.LineTo(win + across * (u1 + CatMap.SunSlant * far) + dir * far, true, false);
                    c.LineTo(win + across * (u0 + CatMap.SunSlant * far) + dir * far, true, false);
                }
                g.Freeze();
                dc.DrawGeometry(warm, null, g);
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Map == null || !Map.Valid || Away) return;
            if (sunShow > 0.01 && sunAt >= 0 && sunAt < Map.Suns.Count) DrawSun(dc, Map.SunWin[sunAt], Map.SunDir[sunAt], Map.SunLen[sunAt], sunShow);
            CatPose pose = mode == Mode.Walk ? CatPose.Walk : mode == Mode.Sit ? CatPose.Sit : mode == Mode.Groom ? CatPose.Groom
                : mode == Mode.Loaf ? CatPose.Loaf : mode == Mode.Sleep ? CatPose.Sleep : mode == Mode.Belly ? CatPose.Belly
                : mode == Mode.Bask ? CatPose.Bask : CatPose.Stretch;
            double ht = mode == Mode.Groom ? 1.15 + 0.16 * Math.Sin(t * 11) : headTurn;
            double turn = mode == Mode.Belly ? 0.2 * Math.Sin(t * 4.6) : 0;       // rolling from side to side
            CatArt.Draw(dc, Pos, heading + turn, pose, gait, tail, ht, breath, Scale);
            if (mode == Mode.Sleep)
            {
                for (int i = 0; i < 3; i++)
                {
                    double ph = (t * 0.4 + i / 3.0) % 1.0;
                    byte alpha = (byte)(200 * Math.Sin(Math.PI * ph));
                    FormattedText z = Ui.Text("z", Ui.Head, 8 + 6 * ph, FontWeights.Bold, Ui.B(Color.FromArgb(alpha, 120, 108, 96)));
                    dc.DrawText(z, new Point(Pos.X + 12 + 10 * ph + 3 * Math.Sin(ph * 7), Pos.Y - 16 - 24 * ph));
                }
            }
            if (petT > 0 || loveT > 0)
            {
                // little hearts while it is being stroked, or making a fuss of somebody
                for (int i = 0; i < 2; i++)
                {
                    double ph = (breath * 0.2 + i / 2.0) % 1.0;
                    byte alpha = (byte)(230 * Math.Sin(Math.PI * ph));
                    FormattedText heart = Ui.Text("\u2665", Ui.Body, 9 + 4 * ph, FontWeights.Bold, Ui.B(Color.FromArgb(alpha, 232, 96, 120)));
                    dc.DrawText(heart, new Point(Pos.X - 7 + 11 * i + 3 * Math.Sin(ph * 6 + i), Pos.Y - 22 - 22 * ph));
                }
            }
            if (sayT > 0)
            {
                FormattedText ft = Ui.Text(sayText, Ui.Head, 10.5, FontWeights.Bold, Ui.B(Ui.Ink));
                var box = new Rect(Math.Round(Pos.X + 10), Math.Round(Pos.Y - 38), Math.Round(ft.Width + 14), Math.Round(ft.Height + 8));
                dc.DrawRoundedRectangle(Brushes.White, Ui.P(Ui.Line, 1), box, 9, 9);
                dc.DrawText(ft, new Point(box.X + 7, box.Y + 4));
            }
        }
    }

    // ------------------------------------------------------------------ coworkers
    // Little people seen from above. Who they are and what they do comes from plan.json ("people").
    // Local space: the nose points to +X, 1 unit is about 1px.
    static class PersonArt
    {
        static readonly Brush Skin = Ui.B(Ui.C(0xF4CBA8)), SkinDark = Ui.B(Ui.C(0xDFA987)), Hair = Ui.B(Ui.C(0x2A2422)), Shoe = Ui.B(Ui.C(0x3A3531)),
            Under = Ui.B(Ui.C(0x45464C)), Shadow = Ui.B(Color.FromArgb(34, 60, 40, 20)), Chair = Ui.B(Ui.C(0xCFC6BA)), TagBack = Ui.B(Color.FromArgb(228, 255, 255, 255)),
            Ember = Ui.B(Ui.C(0xF0703A)), Bag = Ui.B(Ui.C(0xF6D36B)), BagLid = Ui.B(Ui.C(0xFBE7A3)), Coffee = Ui.B(Ui.C(0x7A5236));
        static readonly Pen ChairEdge = Ui.P(Ui.C(0xA99F92), 0.8), Glass = Ui.P(Ui.C(0x1E1B1A), 1.5), GlassThin = Ui.P(Ui.C(0x1E1B1A), 0.8), Part = Ui.P(Ui.C(0x5E524C), 0.8),
            TagEdge = Ui.P(Ui.Line, 1), Cig = Ui.P(Colors.White, 1.5), Stick = Ui.P(Ui.C(0x8A6A4A), 0.8), BagEdge = Ui.P(Ui.C(0xC79A2C), 0.9), Strap = Ui.P(Ui.C(0xC79A2C), 1.3), CupEdge = Ui.P(Ui.C(0xA99F92), 0.7),
            PenBody = Ui.P(Ui.C(0x2F3B5C), 1.4), NoteEdge = Ui.P(Ui.C(0xE0B53C), 1.1);
        static readonly Brush LunchSpotSnow = Ui.B(Ui.C(0xFAFCFF));
        static readonly Pen SnowBlockEdge = Ui.P(Ui.C(0x9FB6CC), 0.8);
        static readonly Brush NoteBack = Ui.B(Ui.C(0xFFF1A8)), OrnamentA = Ui.B(Ui.C(0xE2483D)), OrnamentB = Ui.B(Ui.C(0xF2C230));

        public static readonly string[] ColorNames = { "흰색", "검정", "남색", "회색", "베이지", "카키", "빨강", "분홍", "하늘", "갈색" };
        static readonly uint[] ColorValues = { 0xFAFAF6, 0x2B2B2E, 0x2F3B5C, 0x8E9096, 0xD9C7A6, 0x6F7550, 0xC8463C, 0xF0B6C4, 0x9CC3E6, 0x7A5A44 };

        // a colour name, "#RRGGBB", or empty for the outfit's usual colour
        public static Color TopColor(Person who)
        {
            string c = (who.Color ?? "").Trim();
            int i = Array.IndexOf(ColorNames, c);
            if (i >= 0) return Ui.C(ColorValues[i]);
            uint v;
            if (c.Length == 7 && c[0] == '#' && uint.TryParse(c.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return Ui.C(v);
            switch (who.Outfit)
            {
                case "vest": return Ui.C(0x2F3B5C);
                case "padding": return Ui.C(0xFAFAF6);
                case "jacket": return Ui.C(0x3F4147);
                case "hoodie": return Ui.C(0x9A9AA2);
            }
            return Ui.C(0x8FB4DC);
        }
        static Color Shade(Color c, double k) { return Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k)); }

        // pose: 0 walking, 1 sitting at the desk, 2 standing, 3 outside on a break, 4 stroking the cat, 5 at the desk with a coffee, 6 eating at the table,
        //       7 at the table with a coffee (talking, when there is something to say), 8 at the table with a book and a pen
        // doing: the break under way ("smoke", "coffee", "walk", "cat"), or empty
        // tagAbove: the name goes above the head (for somebody whose food is below them on the screen)
        public static void Draw(DrawingContext dc, Point pos, double heading, Person who, int pose, double gait, double anim, double scale, string say, string doing, bool tagAbove = false, bool note = false, double roomRight = 1e9)
        {
            Color topC = TopColor(who);
            bool vest = who.Outfit == "vest", puffy = vest || who.Outfit == "padding";
            bool light = topC.R * 0.3 + topC.G * 0.59 + topC.B * 0.11 > 150;
            Brush top = Ui.B(topC), sleeve = vest ? Under : top;
            Pen edge = Ui.P(Shade(topC, light ? 0.72 : 0.6), 0.9), quilt = Ui.P(light ? Color.FromArgb(52, 0, 0, 0) : Color.FromArgb(74, 255, 255, 255), 0.9);
            Pen sleeveEdge = vest ? Ui.P(Ui.C(0x2E2F33), 0.8) : edge;
            double deg = heading * 180 / Math.PI, s1 = pose == 0 ? Math.Sin(gait) : 0;
            double brx = puffy ? 9.6 : 8.8, bry = puffy ? 14.4 : 13.6, arx = who.Outfit == "padding" ? 6.2 : 5.4, ary = who.Outfit == "padding" ? 5.0 : 4.3;
            const double hx = 2.6, hr = 7.7;

            dc.PushTransform(new TranslateTransform(pos.X, pos.Y));
            dc.PushTransform(new TranslateTransform(1.4 * scale, 2.4 * scale));
            dc.PushTransform(new RotateTransform(deg));
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.DrawEllipse(Shadow, null, new Point(0, 0), brx + 1.2, bry + 1.4);
            dc.Pop(); dc.Pop(); dc.Pop();

            dc.PushTransform(new RotateTransform(deg));
            dc.PushTransform(new ScaleTransform(scale, scale));
            if ((pose == 1 || pose >= 5) && pose != 9 && pose != 10) dc.DrawRoundedRectangle(Chair, ChairEdge, new Rect(-14.5, -10.5, 17, 21), 5, 5);
            else
            {
                dc.DrawEllipse(Shoe, null, new Point(3.5 + 6 * s1, -5.2), 5, 3.1);
                dc.DrawEllipse(Shoe, null, new Point(3.5 - 6 * s1, 5.2), 5, 3.1);
            }

            // arms: left is -Y, right is +Y
            Point la, ra;
            double reach = 0, bite = pose == 6 ? Math.Max(0, Math.Sin(anim * 2.3)) : 0;      // eating: the hand goes from the food to the mouth and back
            if (pose == 6)
            {
                la = new Point(8.2, -8.6);
                ra = new Point(8.2 - 1.8 * bite, 8.6 - 5.2 * bite);
            }
            else if (pose == 7)
            {
                // coffee and a chat: the cup comes up for a sip now and then, and the other hand talks along
                double sip = Math.Max(0, Math.Sin(anim * 0.7));
                bool talking = !string.IsNullOrEmpty(say);
                la = new Point(8.2 + (talking ? 1.4 * Math.Sin(anim * 8) : 0), -8.6 - (talking ? 1.2 * Math.Cos(anim * 8) : 0));
                ra = new Point(8.2 - 1.8 * sip, 8.6 - 5.2 * sip);
            }
            else if (pose == 8)
            {
                if (doing == "type")
                {
                    // at a laptop: both hands on the keys
                    la = new Point(8.6 + 0.6 * Math.Sin(anim * 11), -4.4);
                    ra = new Point(8.6 + 0.6 * Math.Sin(anim * 11 + 2.2), 4.4);
                }
                else
                {
                    // one hand holds the page down, the other writes
                    la = new Point(8.2, -8.6);
                    ra = new Point(8.6 + 0.7 * Math.Sin(anim * 9), 7.4 + 0.6 * Math.Sin(anim * 6.1 + 1));
                }
            }
            else if (pose == 9 || pose == 10)
            {
                // at the tree (or the igloo): the hands go up in turn, hanging things on the branches or laying a block
                double up = Math.Max(0, Math.Sin(anim * 1.6)), up2 = Math.Max(0, Math.Sin(anim * 1.6 + 2.4));
                la = new Point(7 + 5 * up2, -8.4 + 2 * up2);
                ra = new Point(7 + 5 * up, 8.4 - 2 * up);
            }
            else if (pose == 1) { la = new Point(6.5 + 0.9 * Math.Sin(anim * 10), -9.8); ra = new Point(6.5 + 0.9 * Math.Sin(anim * 10 + 2.1), 9.8); }
            else if (pose == 5)
            {
                double sip = Math.Max(0, Math.Sin(anim * 0.8));       // the cup comes up for a sip now and then
                la = new Point(6.5, -9.8);
                ra = new Point(6.5 + 1.5 * sip, 9.8 - 4.8 * sip);
            }
            else if (pose == 4)
            {
                // one arm reaches out and strokes
                la = new Point(0, -bry - 0.4);
                ra = new Point(7 + 2.4 * Math.Sin(anim * 7), bry * 0.5);
                reach = 3.5;
            }
            else if (pose == 3 && doing != "walk")
            {
                double lift = Math.Max(0, Math.Sin(anim * 0.9));      // the hand comes up to the mouth now and then
                la = new Point(0, -bry - 0.4);
                ra = new Point(3 + 6 * lift, bry - 0.6 - 5.5 * lift);
            }
            else { la = new Point(-4.5 * s1, -bry - 0.4); ra = new Point(4.5 * s1, bry + 0.4); }
            Point lh = new Point(la.X + arx - 0.6, la.Y * 0.97), rh = new Point(ra.X + arx - 0.6 + reach, ra.Y * 0.97);

            if (who.Item == "lunchbag" && pose < 6)
            {
                // a big lunch bag hanging from the right hand (at the table it is unpacked)
                var bag = new Rect(rh.X - 9.5, rh.Y + 3.2, 17, 12.5);
                dc.DrawLine(Strap, new Point(rh.X - 3.2, rh.Y), new Point(rh.X - 5.5, bag.Top + 1));
                dc.DrawLine(Strap, new Point(rh.X + 1.6, rh.Y), new Point(rh.X + 3.4, bag.Top + 1));
                dc.DrawRoundedRectangle(Bag, BagEdge, bag, 3.2, 3.2);
                dc.DrawRoundedRectangle(BagLid, null, new Rect(bag.X + 2.2, bag.Y + 2.2, bag.Width - 4.4, bag.Height - 4.4), 2, 2);
                dc.DrawLine(BagEdge, new Point(bag.X + 2.5, bag.Y + bag.Height / 2), new Point(bag.Right - 2.5, bag.Y + bag.Height / 2));
            }
            if (pose == 6)
            {
                // chopsticks
                var tip = new Point(rh.X + 4.6 - 5.4 * bite, rh.Y - 1.2 - 2.4 * bite);
                dc.DrawLine(Stick, new Point(rh.X - 1.5, rh.Y + 1.5), tip);
                dc.DrawLine(Stick, new Point(rh.X - 0.4, rh.Y + 2.4), new Point(tip.X + 0.9, tip.Y + 0.9));
            }
            else if (pose == 8 && doing != "type") dc.DrawLine(PenBody, new Point(rh.X - 1.6, rh.Y + 2.6), new Point(rh.X + 4.4, rh.Y - 2.8));      // a pen
            else if (pose == 9) dc.DrawEllipse(who.Name != null && who.Name.Length % 2 == 0 ? OrnamentA : OrnamentB, null, new Point(rh.X + 2.2, rh.Y), 2.4, 2.4);      // a bauble
            else if (pose == 10) dc.DrawRoundedRectangle(LunchSpotSnow, SnowBlockEdge, new Rect(rh.X - 0.5, rh.Y - 2.8, 6, 5.6), 1.2, 1.2);      // a snow block
            dc.DrawEllipse(Skin, null, lh, 2.5, 2.5);
            dc.DrawEllipse(Skin, null, rh, 2.5, 2.5);
            dc.DrawEllipse(sleeve, sleeveEdge, la, arx, ary);
            dc.DrawEllipse(sleeve, sleeveEdge, ra, arx, ary);
            if (who.Outfit == "padding")
            {
                dc.DrawLine(quilt, new Point(la.X - 0.6, la.Y - ary + 0.8), new Point(la.X - 0.6, la.Y + ary - 0.8));
                dc.DrawLine(quilt, new Point(ra.X - 0.6, ra.Y - ary + 0.8), new Point(ra.X - 0.6, ra.Y + ary - 0.8));
            }
            if (pose == 7 || ((who.Item == "coffee" || doing == "coffee") && pose < 6))
            {
                dc.DrawEllipse(Brushes.White, CupEdge, rh, 3.3, 3.3);
                dc.DrawEllipse(Coffee, null, rh, 2.2, 2.2);
            }

            var torso = new EllipseGeometry(new Point(0, 0), brx, bry);
            dc.DrawGeometry(top, null, torso);
            dc.PushClip(torso);
            if (puffy)
            {
                if (vest) dc.DrawEllipse(Under, null, new Point(brx - 0.6, 0), 3.4, 4.4);        // the dark top showing at the open collar
                foreach (double x in new[] { -5.2, -1.3, 2.6 }) dc.DrawLine(quilt, new Point(x, -bry), new Point(x, bry));
            }
            else if (who.Outfit == "jacket")
            {
                dc.DrawEllipse(Brushes.White, null, new Point(brx - 0.4, 0), 3.2, 3.4);
                dc.DrawLine(quilt, new Point(brx - 0.2, 0), new Point(2.5, -6));
                dc.DrawLine(quilt, new Point(brx - 0.2, 0), new Point(2.5, 6));
            }
            dc.Pop();
            dc.DrawGeometry(null, edge, torso);

            // head
            bool longHair = who.Hair == "long", bob = who.Hair == "bob", perm = who.Hair == "perm", full = longHair || bob || perm;
            if (longHair) dc.DrawEllipse(Hair, null, new Point(hx - 5.6, 0), 7.2, 8.6);                   // hair falling over the back
            else if (bob) dc.DrawEllipse(Hair, null, new Point(hx - 1.5, 0), 8.7, 9.8);                    // a bob: full round the sides, cut at the neck
            else if (perm)
            {
                // a permed bob: a ring of curls from one temple round the back to the other
                for (int i = 0; i < 11; i++)
                {
                    double a = Math.PI * (0.36 + 1.28 * i / 10.0);
                    dc.DrawEllipse(Hair, null, new Point(hx - 1.2 + 8.4 * Math.Cos(a), 9.3 * Math.Sin(a)), 3.6, 3.6);
                }
            }
            else
            {
                dc.DrawEllipse(Skin, null, new Point(hx + 0.5, -hr), 1.7, 1.5);
                dc.DrawEllipse(Skin, null, new Point(hx + 0.5, hr), 1.7, 1.5);
            }
            var head = new EllipseGeometry(new Point(hx, 0), hr, full ? hr + 0.5 : hr);
            dc.DrawGeometry(Hair, null, head);
            dc.PushClip(head);
            dc.DrawEllipse(Skin, null, new Point(hx + (full ? 6.9 : 6.2), 0), full ? 4.2 : 4.6, full ? 5.4 : 6.4);
            dc.Pop();
            if (perm)
            {
                // a few curls on top
                Point[] curls = { new Point(hx - 4.3, -3.7), new Point(hx - 4.7, 2.7), new Point(hx - 1.0, -0.5), new Point(hx - 0.7, 4.7), new Point(hx - 1.3, -5.3) };
                foreach (Point curl in curls) dc.DrawEllipse(null, Part, curl, 1.7, 1.7);
            }
            else if (longHair) dc.DrawLine(Part, new Point(hx - 6.5, 0), new Point(hx + 2.6, 0));            // middle parting
            else if (bob) dc.DrawLine(Part, new Point(hx - 5.6, 1.9), new Point(hx + 2.4, 2.7));             // parted a little to one side
            else dc.DrawLine(Part, new Point(hx - 4.5, -2.6), new Point(hx + 1.6, -3.4));                    // side parting
            dc.DrawEllipse(SkinDark, null, new Point(hx + hr + 0.3, 0), 1.2, 1.4);
            if (who.Glasses)
            {
                double gx = hx + 5.0;
                dc.DrawLine(Glass, new Point(gx, -5.4), new Point(gx, 5.4));
                dc.DrawLine(GlassThin, new Point(gx, -5.4), new Point(hx + 0.8, -7.3));
                dc.DrawLine(GlassThin, new Point(gx, 5.4), new Point(hx + 0.8, 7.3));
            }
            bool smoking = pose == 3 && doing == "smoke", steam = pose == 7 || ((pose == 3 || pose == 5) && doing == "coffee");
            if (smoking)
            {
                dc.DrawLine(Cig, new Point(hx + hr + 0.8, 2.0), new Point(hx + hr + 5.4, 2.8));
                dc.DrawEllipse(Ember, null, new Point(hx + hr + 5.9, 2.9), 1.0, 1.0);
            }
            dc.Pop(); dc.Pop();

            if (smoking || steam)
            {
                // smoke (or steam) drifts up the screen, whichever way the person faces
                double c = Math.Cos(heading), sn = Math.Sin(heading);
                double lx = (smoking ? hx + hr + 6 : rh.X) * scale, ly = (smoking ? 3 : rh.Y) * scale;
                var tip = new Point(lx * c - ly * sn, lx * sn + ly * c);
                for (int i = 0; i < 3; i++)
                {
                    double ph = (anim * (smoking ? 0.33 : 0.25) + i / 3.0) % 1.0, grow = smoking ? 4.2 : 2.4;
                    byte a = (byte)((smoking ? 120 : 80) * Math.Sin(Math.PI * ph));
                    dc.DrawEllipse(Ui.B(Color.FromArgb(a, 150, 150, 150)), null, new Point(tip.X - 4 * ph + 2.5 * Math.Sin(ph * 6 + i), tip.Y - 24 * ph), 1.6 + grow * ph, 1.6 + grow * ph);
                }
            }
            if (!string.IsNullOrEmpty(who.Name))
            {
                FormattedText ft = Ui.Text(who.Name, Ui.Head, 9.5, FontWeights.Bold, Ui.B(Ui.Ink));
                var box = new Rect(Math.Round(-ft.Width / 2 - 5), Math.Round(tagAbove ? -16.5 * scale - ft.Height - 3 : 18 * scale), Math.Round(ft.Width + 10), Math.Round(ft.Height + 3));
                dc.DrawRoundedRectangle(TagBack, TagEdge, box, 6, 6);
                dc.DrawText(ft, new Point(box.X + 5, box.Y + 1));
            }
            if (!string.IsNullOrEmpty(say))
            {
                if (Collect != null) Collect.Add(new Bubble { At = pos, Text = say, Note = note, Above = tagAbove, RoomRight = roomRight });       // placed later, clear of the others
                else DrawBubble(dc, pos, Place(pos, say, tagAbove, roomRight, 0, false), say, note, false);
            }
            dc.Pop();
        }

        // Speech bubbles are gathered while the people are drawn, then laid out so that none covers another.
        public class Bubble { public Point At; public string Text; public bool Note, Above; public double RoomRight; }
        public static List<Bubble> Collect;

        static FormattedText BubbleText(string say) { return Ui.Text(say, Ui.Head, 10.5, FontWeights.Bold, Ui.B(Ui.Ink)); }

        // where a bubble goes, relative to the person: to the right of the head (left near the right edge), lifted by
        // 'up' rows, or on the other side
        static Rect Place(Point at, string say, bool above, double roomRight, int up, bool otherSide)
        {
            FormattedText ft = BubbleText(say);
            double bw = Math.Round(ft.Width + 14), bh = Math.Round(ft.Height + 8);
            bool left = 12 + bw > roomRight - 4;
            if (otherSide) left = !left;
            return new Rect(left ? -12 - bw : 12, (above ? -64 : -42) - up * (bh + 3), bw, bh);
        }

        static void DrawBubble(DrawingContext dc, Point at, Rect box, string say, bool note, bool leader)
        {
            FormattedText ft = BubbleText(say);
            if (leader) dc.DrawLine(TagEdge, new Point(0, -14), new Point(box.X < 0 ? box.Right - 8 : box.X + 8, box.Bottom));
            dc.DrawRoundedRectangle(note ? NoteBack : Brushes.White, note ? NoteEdge : TagEdge, box, 9, 9);
            dc.DrawText(ft, new Point(box.X + 7, box.Y + 4));
        }

        public static void DrawBubbles(DrawingContext dc, List<Bubble> all, double width)
        {
            var taken = new List<Rect>();
            // from the top of the screen down, so the ones above keep their place
            foreach (Bubble b in all.OrderBy(x => x.At.Y))
            {
                Rect pick = Rect.Empty;
                bool moved = false;
                for (int pass = 0; pass < 2 && pick.IsEmpty; pass++)
                    for (int up = 0; up < 5 && pick.IsEmpty; up++)
                    {
                        Rect r = Place(b.At, b.Text, b.Above, b.RoomRight, up, pass == 1);
                        var abs = new Rect(b.At.X + r.X, b.At.Y + r.Y, r.Width, r.Height);
                        if (abs.Left < 0 || abs.Right > width) continue;
                        Rect grown = abs; grown.Inflate(2, 2);
                        if (taken.Any(t => t.IntersectsWith(grown))) continue;
                        pick = r; moved = up > 0 || pass == 1;
                        taken.Add(abs);
                    }
                if (pick.IsEmpty) { pick = Place(b.At, b.Text, b.Above, b.RoomRight, 0, false); taken.Add(new Rect(b.At.X + pick.X, b.At.Y + pick.Y, pick.Width, pick.Height)); }
                dc.PushTransform(new TranslateTransform(b.At.X, b.At.Y));
                DrawBubble(dc, b.At, pick, b.Text, b.Note, moved);
                dc.Pop();
            }
        }

        // for the self-test: the boxes the layout gives, in screen coordinates
        public static List<Rect> Layout(List<Bubble> all, double width)
        {
            var dv = new DrawingVisual();
            var got = new List<Rect>();
            var taken = new List<Rect>();
            foreach (Bubble b in all.OrderBy(x => x.At.Y))
            {
                Rect pick = Rect.Empty;
                for (int pass = 0; pass < 2 && pick.IsEmpty; pass++)
                    for (int up = 0; up < 5 && pick.IsEmpty; up++)
                    {
                        Rect r = Place(b.At, b.Text, b.Above, b.RoomRight, up, pass == 1);
                        var abs = new Rect(b.At.X + r.X, b.At.Y + r.Y, r.Width, r.Height);
                        if (abs.Left < 0 || abs.Right > width) continue;
                        Rect grown = abs; grown.Inflate(2, 2);
                        if (taken.Any(t => t.IntersectsWith(grown))) continue;
                        pick = abs; taken.Add(abs);
                    }
                got.Add(pick);
            }
            return got;
        }

        // two people out for a smoke together, as they stand outside, for checking the drawing
        public static void SavePair(string path)
        {
            var one = new Person { Name = "조끼", Outfit = "vest", Glasses = true };
            var two = new Person { Name = "파마", Outfit = "vest", Hair = "perm", Color = "카키" };
            const double zoom = 2;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Ui.B(Ui.C(0xFDEFE6)), null, new Rect(0, 0, 240, 360));
                dc.PushTransform(new ScaleTransform(zoom, zoom));
                Draw(dc, new Point(60, 40 + PersonSim.OutGap), -Math.PI / 2, one, 3, 0, 1.2, PeopleLayer.Scale, null, "smoke");
                Draw(dc, new Point(60, 40), Math.PI / 2, two, 3, 0, 2.9, PeopleLayer.Scale, "담배 타임~", "smoke");
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(240, 360, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
        }

        // every pose of three sample people, for checking the drawing
        public static void SaveSheet(string path)
        {
            Person[] who =
            {
                new Person { Name = "조끼", Outfit = "vest", Glasses = true },
                new Person { Name = "패딩", Outfit = "padding", Hair = "long", Item = "lunchbag" },
                new Person { Name = "단발", Outfit = "shirt", Hair = "bob" },
                new Person { Name = "파마", Outfit = "vest", Hair = "perm", Color = "카키" },
            };
            string[] outside = { "smoke", "walk", "coffee", "smoke" };
            const int cell = 150;
            int w = cell * 9, h = cell * who.Length;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(Ui.B(Ui.C(0xFDEFE6)), null, new Rect(0, 0, w, h));
                for (int r = 0; r < who.Length; r++)
                    for (int pose = 0; pose < 9; pose++)
                        Draw(dc, new Point(64 + pose * cell, 62 + r * cell), pose == 0 ? 0.5 : (pose == 3 ? Math.PI : 0), who[r], pose, 1.2, pose >= 6 ? 0.5 + r * 0.3 : 1.4, 2.2,
                            pose == 3 && r == 0 ? "담배 타임~" : pose == 7 && r == 1 ? "진짜요?" : null, pose == 3 ? outside[r] : pose == 5 ? "coffee" : "");
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
        }
    }

    // A word somebody left on a character: it floats over their head for an hour. Kept in one small text file, in a
    // shared folder when there is one (then every launcher that reads the same folder shows it), else next to plan.json.
    // One line per note: name, tab, the end time (UTC ticks), tab, the words.
    static class Notes
    {
        public const string FileName = "haemaplan-notes.txt";
        public const int MaxLength = 40;
        public const double Hours = 1;

        // a web address (a small web app that keeps the notes, such as a Google Apps Script one) instead of a folder
        public static bool IsWeb(string where)
        {
            string w = (where ?? "").Trim();
            return w.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || w.StartsWith("http://", StringComparison.OrdinalIgnoreCase);
        }

        // With a key the notes go into one encrypted file a day (haemaplan-notes-20261211.dat): from midnight on, the
        // day before is no longer read, and it is deleted by whoever reads or writes next.
        public const string DayPrefix = "haemaplan-notes-", DayExt = ".dat";
        public static string Key = "";
        public static string DayFile(DateTime localDay) { return DayPrefix + localDay.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + DayExt; }

        public static string PathFor(string share) { return PathFor(share, DateTime.Now); }
        // the key of a server folder: the one in plan.json if there is one, otherwise the folder's own key file, made by
        // whoever comes first. Only those who can open the folder can read it (and so the notes): it never goes anywhere else.
        public const string KeyName = "haemaplan-notes.key";
        static string folderKey, folderKeyDir;
        static void EnsureKey(string path)
        {
            if (Key.Length > 0) return;
            string dir = IOPath.GetDirectoryName(path);
            if (folderKey != null && folderKeyDir == dir) { Key = folderKey; return; }
            string kf = IOPath.Combine(dir, KeyName);
            if (!File.Exists(kf))
            {
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                byte[] b = new byte[24];
                using (var rng = new System.Security.Cryptography.RNGCryptoServiceProvider()) rng.GetBytes(b);
                try
                {
                    using (var fs = new FileStream(kf, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] t = Encoding.ASCII.GetBytes(Convert.ToBase64String(b));
                        fs.Write(t, 0, t.Length);
                    }
                }
                catch (IOException) { }          // somebody else made it at the same moment: theirs counts
            }
            string k = "";
            for (int i = 0; i < 20 && k.Length == 0; i++)
            {
                try { k = File.ReadAllText(kf, Encoding.ASCII).Trim(); } catch (IOException) { }
                if (k.Length == 0) Thread.Sleep(50);
            }
            if (k.Length == 0) throw new Exception("한마디 열쇠 파일을 읽을 수 없어요");
            folderKey = k; folderKeyDir = dir; Key = k;
        }

        public static string PathFor(string share, DateTime localNow)
        {
            if (IsWeb(share)) return share.Trim();
            if (!string.IsNullOrWhiteSpace(share))       // a server folder: always encrypted, one file a day
                return IOPath.Combine(Environment.ExpandEnvironmentVariables(share.Trim()), DayFile(localNow));
            if (!string.IsNullOrWhiteSpace(share)) return IOPath.Combine(Environment.ExpandEnvironmentVariables(share.Trim()), FileName);
            return IOPath.Combine(IOPath.GetDirectoryName(IOPath.GetFullPath(Store.FilePath)), FileName);
        }

        public static string Clean(string text)
        {
            string t = (text ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
            return t.Length > MaxLength ? t.Substring(0, MaxLength) : t;
        }

        // the notes still showing at that moment (UTC), by name
        // the web app answers a GET with {"name": "words", ...}: the notes still showing
        public static Dictionary<string, string> ParseWeb(string json)
        {
            string t = (json ?? "").Trim();
            if (!t.StartsWith("{")) throw new Exception("웹 주소가 한마디 목록 대신 다른 페이지를 돌려줬어요");
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var raw = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(t);
            foreach (var kv in raw)
            {
                string text = Clean(kv.Value == null ? "" : Convert.ToString(kv.Value, CultureInfo.InvariantCulture));
                if (kv.Key.Trim().Length > 0 && text.Length > 0) d[kv.Key.Trim()] = text;
            }
            return d;
        }

        static string Web(string url, string body)
        {
            try { System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; } catch { }   // TLS 1.2
            var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            req.Timeout = 20000;
            req.ReadWriteTimeout = 20000;
            req.AllowAutoRedirect = true;
            req.UserAgent = "HaemaPlan";
            if (body != null)
            {
                byte[] data = new UTF8Encoding(false).GetBytes(body);
                req.Method = "POST";
                req.ContentType = "text/plain; charset=utf-8";
                req.ContentLength = data.Length;
                using (Stream st = req.GetRequestStream()) st.Write(data, 0, data.Length);
            }
            using (var resp = req.GetResponse())
            using (var rd = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) return rd.ReadToEnd();
        }

        static bool Sealed(string path) { return path.EndsWith(DayExt, StringComparison.OrdinalIgnoreCase); }

        static byte[] keyBytes;
        static string keyFor;
        static byte[] KeyBytes()
        {
            if (keyBytes == null || keyFor != Key)
            {
                using (var kdf = new System.Security.Cryptography.Rfc2898DeriveBytes(Key, Encoding.UTF8.GetBytes("HaemaPlan notes"), 20000))
                    keyBytes = kdf.GetBytes(64);
                keyFor = Key;
            }
            return keyBytes;
        }

        // AES-256 with a fresh IV each time, and an HMAC so a damaged or foreign file is refused
        public static byte[] Seal(string text)
        {
            byte[] k = KeyBytes(), plain = Encoding.UTF8.GetBytes(text);
            using (var aes = new System.Security.Cryptography.AesCryptoServiceProvider())
            {
                aes.Key = k.Take(32).ToArray();
                aes.GenerateIV();
                byte[] body;
                using (var enc = aes.CreateEncryptor()) body = enc.TransformFinalBlock(plain, 0, plain.Length);
                byte[] data = aes.IV.Concat(body).ToArray();
                using (var mac = new System.Security.Cryptography.HMACSHA256(k.Skip(32).ToArray()))
                    return mac.ComputeHash(data).Concat(data).ToArray();
            }
        }

        public static string Open(byte[] blob)
        {
            if (blob.Length == 0) return "";
            byte[] k = KeyBytes();
            if (blob.Length < 32 + 16 + 16) throw new Exception("한마디 파일이 망가졌어요");
            byte[] data = blob.Skip(32).ToArray();
            using (var mac = new System.Security.Cryptography.HMACSHA256(k.Skip(32).ToArray()))
                if (!mac.ComputeHash(data).SequenceEqual(blob.Take(32))) throw new Exception("한마디 파일을 열 수 없어요 (열쇠가 달라요)");
            using (var aes = new System.Security.Cryptography.AesCryptoServiceProvider())
            {
                aes.Key = k.Take(32).ToArray();
                aes.IV = data.Take(16).ToArray();
                using (var dec = aes.CreateDecryptor())
                {
                    byte[] plain = dec.TransformFinalBlock(data, 16, data.Length - 16);
                    return Encoding.UTF8.GetString(plain);
                }
            }
        }

        static string[] Lines(string text) { return text.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.TrimEnd('\r')).ToArray(); }

        // earlier days' files go (at most every few minutes, a server folder can be slow to list)
        static DateTime lastSweep = DateTime.MinValue;
        public static int Sweep(string path, bool now)
        {
            if (!Sealed(path) || (!now && (DateTime.UtcNow - lastSweep).TotalMinutes < 5)) return 0;
            lastSweep = DateTime.UtcNow;
            int gone = 0;
            string dir = IOPath.GetDirectoryName(path), keep = IOPath.GetFileName(path);
            try
            {
                foreach (string f in Directory.GetFiles(dir, DayPrefix + "*" + DayExt))
                    if (!string.Equals(IOPath.GetFileName(f), keep, StringComparison.OrdinalIgnoreCase))
                        try { File.Delete(f); gone++; } catch { }
            }
            catch { }
            return gone;
        }

        public static Dictionary<string, string> Read(string path, DateTime utcNow)
        {
            if (IsWeb(path)) return ParseWeb(Web(path, null));
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Sweep(path, false);
            if (!File.Exists(path)) return d;
            string[] all;
            if (Sealed(path))
            {
                EnsureKey(path);
                byte[] blob;
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var ms = new MemoryStream()) { fs.CopyTo(ms); blob = ms.ToArray(); }
                all = Lines(Open(blob));
            }
            else all = File.ReadAllLines(path, Encoding.UTF8);
            foreach (string line in all)
            {
                string[] p = line.Split('\t');
                long ticks;
                if (p.Length < 3 || !long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks)) continue;
                if (ticks <= utcNow.Ticks || p[0].Trim().Length == 0) continue;
                d[p[0].Trim()] = Clean(string.Join(" ", p.Skip(2)));
            }
            return d;
        }

        // puts a note on somebody (empty text: takes it off), keeping everybody else's
        public static void Write(string path, string name, string text, DateTime utcNow)
        {
            if (IsWeb(path))
            {
                var ser = new JavaScriptSerializer();
                string answer = Web(path, ser.Serialize(new Dictionary<string, string> { { "name", name.Trim() }, { "text", Clean(text) } }));
                if (!answer.Trim().StartsWith("ok")) throw new Exception("웹 주소가 한마디를 받지 않았어요");
                return;
            }
            string dir = IOPath.GetDirectoryName(path);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            if (Sealed(path)) { EnsureKey(path); WriteSealed(path, name, text, utcNow); return; }
            var keep = new List<string>();
            if (File.Exists(path))
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] p = line.Split('\t');
                    long ticks;
                    if (p.Length < 3 || !long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks) || ticks <= utcNow.Ticks) continue;
                    if (string.Equals(p[0].Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                    keep.Add(line);
                }
            text = Clean(text);
            if (text.Length > 0) keep.Add(name.Trim() + "\t" + utcNow.AddHours(Hours).Ticks.ToString(CultureInfo.InvariantCulture) + "\t" + text);
            string temp = path + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            File.WriteAllLines(temp, keep, new UTF8Encoding(false));
            try { File.Copy(temp, path, true); }
            finally { try { File.Delete(temp); } catch { } }
        }

        // the day's file is opened for this launcher alone while it is changed, so two people writing at once both count
        static void WriteSealed(string path, string name, string text, DateTime utcNow)
        {
            FileStream fs = null;
            for (int i = 0; fs == null; i++)
            {
                try { fs = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
                catch (IOException) { if (i >= 40) throw; Thread.Sleep(75); }
            }
            using (fs)
            {
                byte[] blob;
                using (var ms = new MemoryStream()) { fs.CopyTo(ms); blob = ms.ToArray(); }
                var keep = new List<string>();
                foreach (string line in Lines(blob.Length == 0 ? "" : Open(blob)))
                {
                    string[] p = line.Split('\t');
                    long ticks;
                    if (p.Length < 3 || !long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks) || ticks <= utcNow.Ticks) continue;
                    if (string.Equals(p[0].Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                    keep.Add(line);
                }
                text = Clean(text);
                if (text.Length > 0) keep.Add(name.Trim() + "\t" + utcNow.AddHours(Hours).Ticks.ToString(CultureInfo.InvariantCulture) + "\t" + text);
                byte[] sealedBytes = Seal(string.Join("\n", keep));
                fs.SetLength(0);
                fs.Position = 0;
                fs.Write(sealedBytes, 0, sealedBytes.Length);
            }
            Sweep(path, true);
        }
    }

    // What brings everybody to the table: lunch, coffee and a chat, or the study group.
    static class Gather
    {
        public const int None = -1, Meal = 0, Coffee = 1, Study = 2, Tree = 3, Igloo = 4;
        public static bool Ring(int kind) { return kind == Tree || kind == Igloo; }        // standing round something in the middle instead of sitting at the table

        // the last days of December, ten to four (lunch as usual): everybody builds an igloo together, a new one each day
        public const int IglooFrom = 10 * 60, IglooTo = 16 * 60, IglooFirstDay = 23, IglooLastDay = 31;
        public static bool IglooDay(DateTime now) { return now.Month == 12 && now.Day >= IglooFirstDay && now.Day <= IglooLastDay; }
        public static bool IglooTime(DateTime now)
        {
            double m = now.TimeOfDay.TotalMinutes;
            return IglooDay(now) && m >= IglooFrom && m < IglooTo;
        }
        // how far today's igloo has come: the last block goes on at half past three
        public static double IglooDone(DateTime now)
        {
            if (!IglooDay(now)) return 1;
            return Store.Clamp((now.TimeOfDay.TotalMinutes - IglooFrom) / (IglooTo - 30 - IglooFrom), 0.04, 1);
        }

        // December: from the 12th to Christmas Day, 4 to 6 in the afternoon, the four of them put up the tree together
        public const int TreeFrom = 16 * 60, TreeTo = 18 * 60, TreeFirstDay = 11, TreeLastDay = 25;
        // each day half an hour of it, somewhere between 4 and 6 (the same on every screen: it follows from the date)
        public const int TreeFor = 30;
        public static int TreeStart(DateTime day)
        {
            var rnd = new Random(day.Year * 372 + day.Month * 31 + day.Day + 7919);
            return TreeFrom + rnd.Next(TreeTo - TreeFrom - TreeFor + 1);
        }
        public static bool TreeTime(DateTime now)
        {
            if (now.Month != 12 || now.Day < TreeFirstDay || now.Day > TreeLastDay) return false;
            double m = now.TimeOfDay.TotalMinutes;
            int start = TreeStart(now);
            return m >= start && m < start + TreeFor;
        }
        public static string TreeText(DateTime day)
        {
            int start = TreeStart(day);
            return LunchSpot.TimeText(start) + "~" + LunchSpot.TimeText(start + TreeFor);
        }

        // how far the tree has come: a little more each afternoon, done on the 25th
        public static double TreeDone(DateTime now)
        {
            if (now.Month != 12 || now.Day < TreeFirstDay) return 0.15;
            if (now.Day > TreeLastDay) return 1;
            double today = Store.Clamp((now.TimeOfDay.TotalMinutes - TreeStart(now)) / TreeFor, 0, 1);
            return Store.Clamp((now.Day - TreeFirstDay + today) / (TreeLastDay - TreeFirstDay + 1.0), 0.15, 1);
        }
        static DateTime slotDay = DateTime.MinValue;
        static List<int[]> slots;

        // Coffee together comes round a few times a day, at times that follow from the date: every launcher in an office
        // shows it at the same moment. Wednesdays and Thursdays have twice as many. Each entry: the start and the end,
        // in minutes after midnight.
        public static List<int[]> CoffeeSlots(DateTime day)
        {
            day = day.Date;
            if (slots != null && day == slotDay) return slots;
            bool often = day.DayOfWeek == DayOfWeek.Wednesday || day.DayOfWeek == DayOfWeek.Thursday;
            // the breaks start somewhere in these stretches of the day
            int[][] spans = often
                ? new[] { new[] { 580, 610 }, new[] { 635, 660 }, new[] { 840, 890 }, new[] { 940, 1000 } }
                : new[] { new[] { 600, 650 }, new[] { 900, 980 } };
            var rnd = new Random(day.Year * 372 + day.Month * 31 + day.Day);
            var list = new List<int[]>();
            foreach (int[] span in spans)
            {
                int start = span[0] + rnd.Next(span[1] - span[0] + 1);
                list.Add(new[] { start, start + 8 + rnd.Next(5) });
            }
            slotDay = day;
            slots = list;
            return list;
        }

        // a coffee break that would run into the lunch hour is left out
        static bool NearLunch(int[] slot, int lunchFrom, int lunchTo)
        {
            return lunchFrom >= 0 && lunchFrom < lunchTo && slot[1] > lunchFrom - 10 && slot[0] < lunchTo + 10;
        }

        public static bool CoffeeOn(DateTime now, int lunchFrom, int lunchTo)
        {
            double m = now.TimeOfDay.TotalMinutes;
            foreach (int[] slot in CoffeeSlots(now))
                if (m >= slot[0] && m < slot[1]) return !NearLunch(slot, lunchFrom, lunchTo);
            return false;
        }

        // the day's coffee breaks, for the menu: "10:23, 15:41"
        public static string CoffeeText(DateTime day, int lunchFrom, int lunchTo)
        {
            return string.Join(", ", CoffeeSlots(day).Where(x => !NearLunch(x, lunchFrom, lunchTo)).Select(x => LunchSpot.TimeText(x[0])));
        }

        // what the clock says: the lunch hour (on Thursdays the study group meets instead), a coffee break, or nothing
        public static int At(DateTime now, int lunchFrom, int lunchTo, bool coffee, bool study, bool tree = true)
        {
            if (tree && TreeTime(now)) return Tree;
            if (lunchFrom >= 0 && LunchSpot.On(lunchFrom, lunchTo, now)) return study && now.DayOfWeek == DayOfWeek.Thursday ? Study : Meal;
            if (tree && IglooTime(now)) return Igloo;
            return coffee && CoffeeOn(now, lunchFrom, lunchTo) ? Coffee : None;
        }
    }

    // The table everybody eats at: where it stands, who sits where, and how to reach a seat without walking across it.
    class LunchSpot
    {
        public const double Pitch = 50, Depth = 50, Sit = 12;       // room per seat along the table, how deep the table is, how far a seat is from its edge
        public int Room = -1;
        public Rect Table, Bounds;                                  // Bounds: the floor of the room the table stands in
        public readonly List<Point> Seats = new List<Point>();
        public readonly List<double> Facing = new List<double>();
        public readonly List<bool> Boxed = new List<bool>();        // true for somebody who brings a lunch box from home
        // round the Christmas tree everybody stands in a ring instead of sitting at the table
        public const double TreeR = 34;
        readonly List<Point> tableSeats = new List<Point>(), ringSeats = new List<Point>();
        readonly List<double> tableFacing = new List<double>(), ringFacing = new List<double>();
        public bool TreeMode { get; private set; }
        public Point Center { get { return new Point(Table.X + Table.Width / 2, Table.Y + Table.Height / 2); } }
        // the tree stands in the middle of the plan, in the corridor, when there is one
        public bool InHall;
        public int HallLane = -1;
        public Point HallAt;
        public readonly List<int> Side = new List<int>();     // in the corridor: which side of the tree each one comes from (-1 left, 1 right)
        public Point TreeCenter { get { return InHall ? HallAt : Center; } }
        public double TreeRadius { get { return InHall ? 25 : TreeR; } }
        public void UseTree(bool tree)
        {
            if (tableSeats.Count == 0) { tableSeats.AddRange(Seats); tableFacing.AddRange(Facing); MakeRing(); }
            if (tree == TreeMode) return;
            TreeMode = tree;
            Seats.Clear(); Facing.Clear();
            Seats.AddRange(tree ? ringSeats : tableSeats);
            Facing.AddRange(tree ? ringFacing : tableFacing);
        }
        void MakeRing()
        {
            int n = tableSeats.Count;
            Point c = TreeCenter;
            if (InHall)
            {
                // in the corridor: on both sides of the tree, turned to it
                int[] count = new int[2];
                for (int i = 0; i < n; i++)
                {
                    // on the side their own door is on, so nobody has to get past the tree
                    int side = i < Side.Count ? Side[i] : (i % 2 == 0 ? -1 : 1), k = count[side < 0 ? 0 : 1]++;
                    ringSeats.Add(new Point(c.X + side * (TreeRadius + 20 + 44 * k), c.Y + (k % 2 == 0 ? -4 : 5)));
                    ringFacing.Add(side < 0 ? 0 : Math.PI);
                }
                return;
            }
            for (int i = 0; i < n; i++)
            {
                double a = -Math.PI / 2 + 2 * Math.PI * (i + 0.5) / n, r = TreeR + 26;
                var p = new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));
                ringSeats.Add(new Point(Store.Clamp(p.X, Bounds.Left + 4, Bounds.Right - 4), Store.Clamp(p.Y, Bounds.Top + 4, Bounds.Bottom - 4)));
                ringFacing.Add(a + Math.PI);
            }
        }
        static readonly string[] Words = { "식당", "탕비", "라운지", "휴게", "카페", "회의", "lounge", "cafe", "kitchen", "dining", "canteen", "meeting" };
        static readonly Brush Wood = Ui.B(Ui.C(0xE9CDA6)), Shade = Ui.B(Color.FromArgb(38, 60, 40, 20)), Tray = Ui.B(Ui.C(0xF5F2EC)), Box = Ui.B(Ui.C(0xF6D36B)), Rice = Ui.B(Ui.C(0xFFFDF8)),
            Soup = Ui.B(Ui.C(0xD98B4A)), Green = Ui.B(Ui.C(0x8DB36B)), Red = Ui.B(Ui.C(0xD9583B)), Egg = Ui.B(Ui.C(0xF2CF63)), Pot = Ui.B(Ui.C(0x4A4744)), Stew = Ui.B(Ui.C(0xD5653A));
        static readonly Pen WoodEdge = Ui.P(Ui.C(0xB98F63), 1.2), Grain = Ui.P(Color.FromArgb(70, 185, 143, 99), 0.8), TrayEdge = Ui.P(Ui.C(0xBDB5A8), 0.8), BoxEdge = Ui.P(Ui.C(0xC79A2C), 0.9),
            BowlEdge = Ui.P(Ui.C(0xA99F92), 0.7);
        // for coffee and for the study group
        static readonly Brush Cake = Ui.B(Ui.C(0xF7E3B5)), Biscuit = Ui.B(Ui.C(0xD9A766)), Choc = Ui.B(Ui.C(0x6B4A32)), Pink = Ui.B(Ui.C(0xF2A7BC)), Brew = Ui.B(Ui.C(0x7A5236)),
            Sheet = Ui.B(Ui.C(0xFFFDF8)), CoverA = Ui.B(Ui.C(0x5A8FC8)), CoverB = Ui.B(Ui.C(0xD9785A)), CoverC = Ui.B(Ui.C(0x6FA57C)), Laptop = Ui.B(Ui.C(0xD4D7DC)), Keys = Ui.B(Ui.C(0xB9BDC4)),
            Screen = Ui.B(Ui.C(0x3E4756)), Glow = Ui.B(Ui.C(0x9CC3E6)), Sticky = Ui.B(Ui.C(0xFFE27A)), Highlight = Ui.B(Color.FromArgb(130, 255, 214, 64));
        static readonly Pen CakeEdge = Ui.P(Ui.C(0xC9A25E), 0.8), CreamLine = Ui.P(Ui.C(0xFFF8EC), 1.2), SheetEdge = Ui.P(Ui.C(0xA99F92), 0.7), TextLine = Ui.P(Color.FromArgb(120, 110, 100, 92), 0.7),
            LaptopEdge = Ui.P(Ui.C(0x8E939B), 0.8), Rule = Ui.P(Color.FromArgb(110, 120, 160, 210), 0.6), PenInk = Ui.P(Ui.C(0x2F3B5C), 1.1);

        // "11:30", "1130", "11" or "11시 30분" as minutes after midnight
        public static bool ParseTime(string text, out int minutes)
        {
            minutes = -1;
            string s = (text ?? "").Replace("시", ":").Replace("분", "").Replace(" ", "");
            if (s.EndsWith(":")) s += "00";
            int h, m = 0, colon = s.IndexOf(':');
            if (colon < 0)
            {
                if (s.Length == 0 || s.Length > 4 || !int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out h)) return false;
                if (s.Length > 2) { m = h % 100; h /= 100; }
            }
            else if (!int.TryParse(s.Substring(0, colon), NumberStyles.None, CultureInfo.InvariantCulture, out h)
                || !int.TryParse(s.Substring(colon + 1), NumberStyles.None, CultureInfo.InvariantCulture, out m)) return false;
            if (h > 23 || m > 59) return false;
            minutes = h * 60 + m;
            return true;
        }

        // "11:30-12:00" (or with ~); false when it is not a span of time
        public static bool ParseSpan(string text, out int from, out int to)
        {
            from = to = -1;
            string[] parts = (text ?? "").Split(new[] { '-', '~' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length == 2 && ParseTime(parts[0], out from) && ParseTime(parts[1], out to) && from != to;
        }

        public static string TimeText(int minutes) { return (minutes / 60) + ":" + (minutes % 60).ToString("00"); }

        public static bool On(int from, int to, DateTime now)
        {
            double m = now.TimeOfDay.TotalMinutes;
            return from < to ? m >= from && m < to : m >= from || m < to;
        }

        static double FloorTop(CatMap map, int i)
        {
            Rect r = map.Rooms[i];
            return i < map.Floor.Count ? Store.Clamp(map.Floor[i], r.Top, r.Bottom) : r.Top;
        }

        // Picks the room (the one asked for; otherwise one where the table covers no folders, a lounge or a canteen
        // first) and lays the table: people sit along both long sides, in the order they are listed.
        public static LunchSpot Make(CatMap map, IList<PersonSim> sims, string roomName)
        {
            if (map == null || !map.Valid || sims.Count == 0) return null;
            int n = sims.Count, perSide = (n + 1) / 2, best = 0;
            double len = perSide * Pitch + 12, half = Depth / 2 + Sit + 40, bestScore = double.MinValue;
            string want = (roomName ?? "").Trim();
            for (int i = 0; i < map.Rooms.Count; i++)
            {
                Rect r = map.Rooms[i];
                double free = r.Bottom - FloorTop(map, i);
                double lack = Math.Max(0, 2 * half - 14 - free) + Math.Max(0, len + 16 - r.Width);     // how far the table would reach over the folders or the walls
                double score = Math.Min(free, 400) * 0.5 + Math.Min(r.Width, 600) * 0.1 - 8 * lack;
                string name = (map.Names[i] ?? "").ToLowerInvariant();
                if (Words.Any(w => name.Contains(w))) score += 300;                        // sounds like the place to eat
                if (want.Length > 0 && string.Equals(name.Trim(), want.ToLowerInvariant(), StringComparison.Ordinal)) score += 1000000;
                if (score > bestScore) { bestScore = score; best = i; }
            }
            if (map.Lobby >= 0) best = map.Lobby;          // there is a lobby: everything happens there
            Rect room = map.Rooms[best];
            var spot = new LunchSpot { Room = best, Bounds = room };
            double top = FloorTop(map, best);
            // in the middle of the free floor; with width to spare a little to the left, clear of the furniture in the corner
            double cx = room.Left + (best != map.Lobby && room.Width >= len + 110 ? (room.Width - 76) / 2 : room.Width / 2);
            double cy = room.Bottom - top >= 2 * half + 8 ? (top + room.Bottom) / 2 : room.Bottom - half + 14;
            cy = Math.Max(cy, room.Top + Math.Min(half, room.Height / 2));
            spot.Table = new Rect(Math.Round(cx - len / 2), Math.Round(cy - Depth / 2), len, Depth);
            for (int k = 0; k < map.LaneY.Count && map.Lobby < 0; k++)
                if (map.LaneHall[k]) { spot.InHall = true; spot.HallLane = k; spot.HallAt = new Point(Math.Round(map.Plan.Left + map.Plan.Width / 2), map.LaneY[k]); break; }
            if (spot.InHall)
                foreach (PersonSim sim in sims)
                {
                    int h = PersonSim.HomeRoom(sim.Who, sim.Index, map);
                    spot.Side.Add(map.DoorIn[h].X < spot.HallAt.X ? -1 : 1);
                }
            for (int i = 0; i < n; i++)
            {
                bool up = i % 2 == 0;       // the upper side of the table
                spot.Seats.Add(new Point(spot.Table.Left + 6 + Pitch * (i / 2 + 0.5), up ? spot.Table.Top - Sit : spot.Table.Bottom + Sit));
                spot.Facing.Add(up ? Math.PI / 2 : -Math.PI / 2);
                spot.Boxed.Add(sims[i].Who.Item == "lunchbag");
            }
            return spot;
        }

        // the way from a point in the room to a seat: round the end of the table when the seat is on the far side
        public List<Point> Approach(Point from, int seat)
        {
            var way = new List<Point>();
            Point s = Seats[seat];
            if (TreeMode && InHall) { way.Add(s); return way; }
            if (TreeMode)
            {
                // round the tree, never across it: along a circle outside the ring to one's own place, then in
                Point c = TreeCenter;
                double r = TreeRadius + 50, a0 = Math.Atan2(from.Y - c.Y, from.X - c.X), a1 = Math.Atan2(s.Y - c.Y, s.X - c.X);
                double turn = a1 - a0;
                while (turn > Math.PI) turn -= 2 * Math.PI;
                while (turn < -Math.PI) turn += 2 * Math.PI;
                int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(turn) / (Math.PI / 8)));
                for (int i = 0; i <= steps; i++)
                {
                    double a = a0 + turn * i / steps;
                    way.Add(new Point(Store.Clamp(c.X + r * Math.Cos(a), Bounds.Left - 6, Bounds.Right + 6), Store.Clamp(c.Y + r * Math.Sin(a), Bounds.Top - 6, Bounds.Bottom + 6)));
                }
                way.Add(s);
                return way;
            }
            bool up = s.Y < Table.Top, fromUp = from.Y < Table.Top + Table.Height / 2;
            double behind = Store.Clamp(up ? s.Y - 22 : s.Y + 22, Bounds.Top - 8, Bounds.Bottom + 8);
            if (up != fromUp)
            {
                bool left = s.X - Table.Left < Table.Right - s.X;
                double endX = Store.Clamp(left ? Table.Left - 26 : Table.Right + 26, Bounds.Left - 8, Bounds.Right + 8);
                double near = Store.Clamp(fromUp ? Table.Top - Sit - 44 : Table.Bottom + Sit + 44, Bounds.Top - 8, Bounds.Bottom + 8);
                way.Add(new Point(endX, near));
                way.Add(new Point(endX, behind));
            }
            way.Add(new Point(s.X, behind));
            way.Add(s);
            return way;
        }

        // and back from the seat towards that point (the point itself is not included)
        public List<Point> Leave(Point to, int seat)
        {
            List<Point> way = Approach(to, seat);
            way.Reverse();
            way.RemoveAt(0);
            return way;
        }

        // kind: what is on the table (Gather.Meal, Gather.Coffee or Gather.Study)
        public void Draw(DrawingContext dc, double show, double anim, int kind = Gather.Meal)
        {
            if (show <= 0.01) return;
            dc.PushOpacity(Math.Min(1, show));
            if (kind == Gather.Tree) { DrawTree(dc, anim); dc.Pop(); return; }
            if (kind == Gather.Igloo) { DrawIgloo(dc, anim); dc.Pop(); return; }
            dc.DrawRoundedRectangle(Shade, null, new Rect(Table.X + 2, Table.Y + 4, Table.Width, Table.Height), 10, 10);
            dc.DrawRoundedRectangle(Wood, WoodEdge, Table, 9, 9);
            dc.DrawRoundedRectangle(null, Grain, new Rect(Table.X + 3.5, Table.Y + 3.5, Table.Width - 7, Table.Height - 7), 6, 6);
            if (kind == Gather.Coffee) DrawCoffee(dc, anim);
            else if (kind == Gather.Study) DrawStudy(dc);
            else DrawMeal(dc, anim);
            dc.Pop();
        }

        void DrawMeal(DrawingContext dc, double anim)
        {
            double cy = Table.Top + Table.Height / 2;
            for (int i = 0; i < Seats.Count; i++)
            {
                double x = Seats[i].X, y = Seats[i].Y < Table.Top ? Table.Top + 11.5 : Table.Bottom - 11.5;
                if (Boxed[i])
                {
                    // a lunch box from home: rice on one side, the rest on the other
                    var a = new Rect(x - 16, y - 8, 17, 16);
                    var b = new Rect(x + 2, y - 7.5, 14.5, 15);
                    dc.DrawRoundedRectangle(Box, BoxEdge, a, 3, 3);
                    dc.DrawRoundedRectangle(Rice, null, new Rect(a.X + 2.2, a.Y + 2.2, a.Width - 4.4, a.Height - 4.4), 2, 2);
                    dc.DrawEllipse(Red, null, new Point(a.X + a.Width / 2, a.Y + a.Height / 2), 1.7, 1.7);
                    dc.DrawRoundedRectangle(Box, BoxEdge, b, 3, 3);
                    dc.DrawEllipse(Egg, BowlEdge, new Point(b.X + 4.6, b.Y + 4.8), 2.6, 2.6);
                    dc.DrawEllipse(Green, null, new Point(b.X + 10, b.Y + 5.2), 2.5, 2.5);
                    dc.DrawEllipse(Soup, null, new Point(b.X + 7.2, b.Y + 10.6), 2.7, 2.3);
                }
                else
                {
                    // a tray: rice, soup and two side dishes
                    dc.DrawRoundedRectangle(Tray, TrayEdge, new Rect(x - 15, y - 8, 30, 16), 3.5, 3.5);
                    dc.DrawEllipse(Rice, BowlEdge, new Point(x - 8.2, y), 4.6, 4.6);
                    dc.DrawEllipse(Soup, BowlEdge, new Point(x + 2.2, y), 4.6, 4.6);
                    dc.DrawEllipse(Green, null, new Point(x + 10.8, y - 3.7), 2.4, 2.4);
                    dc.DrawEllipse(Red, null, new Point(x + 10.8, y + 3.7), 2.4, 2.4);
                }
            }
            // dishes to share down the middle, and a pot between the seats
            int perSide = (Seats.Count + 1) / 2;
            for (int k = 0; k < perSide; k++)
            {
                double x = Table.Left + 6 + Pitch * (k + 0.5);
                dc.DrawEllipse(Brushes.White, BowlEdge, new Point(x, cy), 4.5, 4.5);
                dc.DrawEllipse(k % 3 == 0 ? Red : k % 3 == 1 ? Egg : Green, null, new Point(x, cy), 3, 3);
                if (k + 1 >= perSide) continue;
                var pot = new Point(x + Pitch / 2, cy);
                dc.DrawEllipse(Pot, null, pot, 7.4, 7.4);
                dc.DrawEllipse(Stew, null, pot, 5.6, 5.6);
                dc.DrawEllipse(Green, null, new Point(pot.X - 1.6, pot.Y - 1.2), 1.5, 1.5);
                dc.DrawEllipse(Rice, null, new Point(pot.X + 1.8, pot.Y + 1.4), 1.5, 1.2);
                for (int i = 0; i < 3; i++)
                {
                    double ph = (anim * 0.3 + i / 3.0 + k * 0.17) % 1.0;
                    byte alpha = (byte)(120 * Math.Sin(Math.PI * ph));
                    dc.DrawEllipse(Ui.B(Color.FromArgb(alpha, 255, 255, 255)), null, new Point(pot.X + 2.5 * Math.Sin(ph * 6 + i), pot.Y - 5 - 18 * ph), 2 + 3 * ph, 2 + 3 * ph);
                }
            }
        }

        // coffee and a chat: something sweet at each place (the cups are in people's hands), biscuits to share and the pot in the middle
        void DrawCoffee(DrawingContext dc, double anim)
        {
            double cy = Table.Top + Table.Height / 2;
            for (int i = 0; i < Seats.Count; i++)
            {
                bool up = Seats[i].Y < Table.Top;
                // beside the free hand: the cup is in the right one
                double x = Seats[i].X + (up ? 9 : -9), y = up ? Table.Top + 12 : Table.Bottom - 12;
                dc.DrawEllipse(Brushes.White, BowlEdge, new Point(x, y), 5.6, 5.6);
                if (i % 3 == 0)
                {
                    // a slice of cake
                    var slice = new StreamGeometry();
                    using (StreamGeometryContext g = slice.Open())
                    {
                        g.BeginFigure(new Point(x - 3.6, y - 2.9), true, true);
                        g.LineTo(new Point(x + 3.8, y), true, true);
                        g.LineTo(new Point(x - 3.6, y + 2.9), true, true);
                    }
                    slice.Freeze();
                    dc.DrawGeometry(Cake, CakeEdge, slice);
                    dc.DrawLine(CreamLine, new Point(x - 3.0, y), new Point(x + 2.4, y));
                    dc.DrawEllipse(Red, null, new Point(x - 2.2, y), 1.2, 1.2);
                }
                else if (i % 3 == 1)
                {
                    // a biscuit
                    dc.DrawEllipse(Biscuit, CakeEdge, new Point(x, y), 3.5, 3.5);
                    dc.DrawEllipse(Choc, null, new Point(x - 1.2, y - 0.9), 0.7, 0.7);
                    dc.DrawEllipse(Choc, null, new Point(x + 1.3, y - 0.2), 0.7, 0.7);
                    dc.DrawEllipse(Choc, null, new Point(x - 0.2, y + 1.5), 0.7, 0.7);
                }
                else
                {
                    // two macarons
                    dc.DrawEllipse(Pink, null, new Point(x - 1.9, y - 0.9), 2.4, 2.4);
                    dc.DrawEllipse(Green, null, new Point(x + 2.0, y + 1.1), 2.4, 2.4);
                }
            }
            int perSide = (Seats.Count + 1) / 2;
            for (int k = 0; k < perSide; k++)
            {
                double x = Table.Left + 6 + Pitch * (k + 0.5);
                dc.DrawEllipse(Brushes.White, BowlEdge, new Point(x, cy), 7.2, 5.2);
                dc.DrawEllipse(Biscuit, null, new Point(x - 3, cy - 0.6), 2.2, 2.2);
                dc.DrawEllipse(Egg, null, new Point(x + 1.2, cy - 1.6), 2.0, 2.0);
                dc.DrawEllipse(Choc, null, new Point(x + 1.6, cy + 1.9), 1.9, 1.9);
                if (k + 1 >= perSide) continue;
                var pot = new Point(x + Pitch / 2, cy);
                dc.DrawRoundedRectangle(Pot, null, new Rect(pot.X + 4.5, pot.Y - 1.7, 6, 3.4), 1.6, 1.6);       // the handle
                dc.DrawEllipse(Pot, null, pot, 6.8, 6.8);
                dc.DrawEllipse(Brew, null, pot, 4.8, 4.8);
                for (int i = 0; i < 3; i++)
                {
                    double ph = (anim * 0.3 + i / 3.0 + k * 0.17) % 1.0;
                    byte alpha = (byte)(120 * Math.Sin(Math.PI * ph));
                    dc.DrawEllipse(Ui.B(Color.FromArgb(alpha, 255, 255, 255)), null, new Point(pot.X + 2.5 * Math.Sin(ph * 6 + i), pot.Y - 5 - 18 * ph), 2 + 3 * ph, 2 + 3 * ph);
                }
            }
        }

        // the study group: a book, a laptop or a notebook at each place, and a pile of books down the middle
        // the Christmas tree, seen from above: layers of branches, tinsel, baubles and lights (more of them each day), the star at the end
        public static double TreeDone = 0.5;
        static readonly Brush[] Needles = { Ui.B(Ui.C(0x2F7A4B)), Ui.B(Ui.C(0x3C8F58)), Ui.B(Ui.C(0x4FA468)) };
        static readonly Brush[] Baubles = { Ui.B(Ui.C(0xE2483D)), Ui.B(Ui.C(0xF2C230)), Ui.B(Ui.C(0x4E8FD9)), Ui.B(Ui.C(0xF4F4F4)), Ui.B(Ui.C(0xC66BD1)) };
        static readonly Brush StarGold = Ui.B(Ui.C(0xFFD54A)), TreeShade = Ui.B(Color.FromArgb(46, 30, 50, 30)), BoxRed = Ui.B(Ui.C(0xD9534A)), BoxGreen = Ui.B(Ui.C(0x5BA36E)), Ribbon = Ui.B(Ui.C(0xFFE08A));
        static readonly Pen NeedleEdge = Ui.P(Ui.C(0x235E39), 0.9), Tinsel = Ui.P(Ui.C(0xF3CF5A), 1.4), StarEdge = Ui.P(Ui.C(0xC9961A), 0.8);

        static StreamGeometry StarShape(Point c, double outer, double inner, int points, double turn)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                for (int i = 0; i < points * 2; i++)
                {
                    double a = turn + Math.PI * i / points, r = i % 2 == 0 ? outer : inner;
                    var p = new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));
                    if (i == 0) ctx.BeginFigure(p, true, true); else ctx.LineTo(p, true, false);
                }
            }
            g.Freeze();
            return g;
        }

        // the igloo, seen from above: rings of snow blocks laid from the outside in (more of them as the day goes on),
        // the entrance tunnel at the front, a few blocks waiting, snow drifting down
        public static double IglooDone = 0.5;
        static readonly Brush Snow = Ui.B(Ui.C(0xFAFCFF)), SnowLight = Ui.B(Ui.C(0xEEF4FA)), SnowGround = Ui.B(Color.FromArgb(175, 233, 241, 249)),
            IglooShade = Ui.B(Color.FromArgb(40, 60, 80, 110)), Doorway = Ui.B(Ui.C(0x4A5A70)), Flake = Ui.B(Colors.White);
        static readonly Pen BlockEdge = Ui.P(Ui.C(0xAFC3D6), 0.9), GroundEdge = Ui.P(Color.FromArgb(120, 170, 195, 220), 1), FlakeEdge = Ui.P(Color.FromArgb(110, 140, 170, 205), 0.5);

        static StreamGeometry Block(Point c, double r0, double r1, double a0, double a1)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                ctx.BeginFigure(new Point(c.X + r1 * Math.Cos(a0), c.Y + r1 * Math.Sin(a0)), true, true);
                ctx.ArcTo(new Point(c.X + r1 * Math.Cos(a1), c.Y + r1 * Math.Sin(a1)), new Size(r1, r1), 0, false, SweepDirection.Clockwise, true, false);
                ctx.LineTo(new Point(c.X + r0 * Math.Cos(a1), c.Y + r0 * Math.Sin(a1)), true, false);
                ctx.ArcTo(new Point(c.X + r0 * Math.Cos(a0), c.Y + r0 * Math.Sin(a0)), new Size(r0, r0), 0, false, SweepDirection.Counterclockwise, true, false);
            }
            g.Freeze();
            return g;
        }

        void DrawIgloo(DrawingContext dc, double anim)
        {
            Point c = TreeCenter;
            double done = Store.Clamp(IglooDone, 0, 1), R = TreeRadius;
            if (!InHall) dc.DrawEllipse(SnowGround, GroundEdge, c, R + 12, R + 10);         // trampled snow (in a corridor there is no room for it)
            int[] per = { 14, 11, 8, 5 };
            int total = per.Sum() + 1, placed = (int)Math.Round(done * total), k = 0;
            if (placed > 0) dc.DrawEllipse(IglooShade, null, new Point(c.X + 2, c.Y + 3), R + 1, R + 1);
            // the tunnel at the front, once the walls stand half way
            double tunnel = Store.Clamp((done - 0.45) / 0.25, 0, 1);
            if (tunnel > 0 && !InHall)
            {
                var t = new Rect(c.X - 8, c.Y + R * 0.55, 16, Math.Max(4, (R * 0.45 + 12) * tunnel));
                dc.DrawRoundedRectangle(Snow, BlockEdge, t, 6, 6);
                if (tunnel >= 1) dc.DrawEllipse(Doorway, null, new Point(c.X, t.Bottom - 5), 5, 3.4);
            }
            for (int ring = 0; ring < per.Length; ring++)
            {
                double r1 = R * (1 - ring * 0.24), r0 = R * (1 - (ring + 1) * 0.24), turn = ring * 0.35;
                for (int i = 0; i < per[ring] && k < placed; i++, k++)
                {
                    double a0 = turn + 2 * Math.PI * i / per[ring], a1 = turn + 2 * Math.PI * (i + 1) / per[ring];
                    dc.DrawGeometry(ring % 2 == 0 ? Snow : SnowLight, BlockEdge, Block(c, r0, r1, a0 + 0.025, a1 - 0.025));
                }
            }
            if (placed >= total) dc.DrawEllipse(Snow, BlockEdge, c, R * 0.06 + 2.5, R * 0.06 + 2.5);     // the last block, on top
            // blocks waiting to be laid, behind it
            int waiting = InHall ? 0 : Math.Min(4, total - placed);
            for (int i = 0; i < waiting; i++)
                dc.DrawRoundedRectangle(Snow, BlockEdge, new Rect(c.X - 9 + (i % 2) * 9, c.Y - R - 21 + (i / 2) * 7, 8, 6), 1.5, 1.5);
            // a few flakes drifting down
            for (int i = 0; i < 8; i++)
            {
                double ph = (anim * 0.11 + i * 0.37) % 1;
                double x = c.X - R - 12 + ((i * 53) % 100) / 100.0 * (2 * R + 24) + 4 * Math.Sin(anim * 0.9 + i);
                dc.DrawEllipse(Flake, FlakeEdge, new Point(x, c.Y - R - 16 + ph * (2 * R + 32)), 1.5, 1.5);
            }
        }

        void DrawTree(DrawingContext dc, double anim)
        {
            Point c = TreeCenter;
            double done = Store.Clamp(TreeDone, 0, 1), R = TreeRadius;
            dc.DrawEllipse(TreeShade, null, new Point(c.X + 3, c.Y + 5), R + 2, R + 2);
            // presents round the foot of the tree, more as Christmas comes
            int boxes = (int)Math.Round(done * 6);
            for (int i = 0; i < boxes; i++)
            {
                double a = 0.5 + i * 1.05, r = R + 6;
                var b = new Rect(c.X + r * Math.Cos(a) - 5, c.Y + r * Math.Sin(a) - 5, 10, 10);
                dc.DrawRoundedRectangle(i % 2 == 0 ? BoxRed : BoxGreen, null, b, 1.5, 1.5);
                dc.DrawRectangle(Ribbon, null, new Rect(b.X + 4, b.Y, 2, 10));
                dc.DrawRectangle(Ribbon, null, new Rect(b.X, b.Y + 4, 10, 2));
            }
            for (int layer = 0; layer < 3; layer++)
            {
                double r = R * (1 - layer * 0.3);
                dc.DrawGeometry(Needles[layer], NeedleEdge, StarShape(c, r, r * 0.72, 9, layer * 0.35));
            }
            // tinsel: a spiral that grows with the days
            if (done > 0.2)
            {
                var g = new StreamGeometry();
                using (StreamGeometryContext ctx = g.Open())
                {
                    double turns = 2.2 * Store.Clamp((done - 0.2) / 0.5, 0, 1);
                    ctx.BeginFigure(new Point(c.X + R * 0.85, c.Y), false, false);
                    for (double t = 0; t <= turns * 2 * Math.PI; t += 0.2)
                    {
                        double r = R * 0.85 * (1 - t / (2.6 * 2 * Math.PI));
                        ctx.LineTo(new Point(c.X + r * Math.Cos(t), c.Y + r * Math.Sin(t)), true, true);
                    }
                }
                g.Freeze();
                dc.DrawGeometry(null, Tinsel, g);
            }
            // baubles and lights
            var rnd = new Random(7);
            int count = (int)Math.Round(4 + done * 22);
            for (int i = 0; i < count; i++)
            {
                double a = rnd.NextDouble() * 2 * Math.PI, r = R * (0.25 + 0.65 * rnd.NextDouble());
                var p = new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));
                if (i % 3 == 2)
                {
                    double on = 0.5 + 0.5 * Math.Sin(anim * 3 + i);       // a twinkling light
                    dc.DrawEllipse(Ui.B(Color.FromArgb((byte)(90 + 160 * on), 255, 236, 150)), null, p, 1.8, 1.8);
                }
                else dc.DrawEllipse(Baubles[i % Baubles.Length], null, p, 2.6, 2.6);
            }
            // the star goes on top at the very end
            if (done >= 0.93) dc.DrawGeometry(StarGold, StarEdge, StarShape(c, 7.5, 3.2, 5, -Math.PI / 2));
        }

        void DrawStudy(DrawingContext dc)
        {
            double cy = Table.Top + Table.Height / 2;
            for (int i = 0; i < Seats.Count; i++)
            {
                bool up = Seats[i].Y < Table.Top;
                double x = Seats[i].X, y = up ? Table.Top + 12.5 : Table.Bottom - 12.5, far = up ? 1 : -1;       // far: towards the middle of the table
                if (i % 3 == 0)
                {
                    // an open book
                    dc.DrawRoundedRectangle(i % 2 == 0 ? CoverA : CoverB, null, new Rect(x - 13, y - 8, 26, 16), 2, 2);
                    dc.DrawRectangle(Sheet, SheetEdge, new Rect(x - 12, y - 7, 12, 14));
                    dc.DrawRectangle(Sheet, SheetEdge, new Rect(x, y - 7, 12, 14));
                    dc.DrawRectangle(Highlight, null, new Rect(x + 2, y - 1.3, 8, 2.6));
                    foreach (double dy in new[] { -4.0, 0, 4.0 })
                    {
                        dc.DrawLine(TextLine, new Point(x - 10, y + dy), new Point(x - 2.5, y + dy));
                        dc.DrawLine(TextLine, new Point(x + 2.5, y + dy), new Point(x + 10, y + dy));
                    }
                }
                else if (i % 3 == 1)
                {
                    // a laptop: the keys towards whoever sits there, the screen standing up at the far edge
                    dc.DrawRoundedRectangle(Laptop, LaptopEdge, new Rect(x - 11.5, y - 7.5, 23, 15), 2.5, 2.5);
                    dc.DrawRoundedRectangle(Keys, null, new Rect(x - 8.5, y - 1.2 * far - 3.2, 17, 6.4), 1.2, 1.2);
                    dc.DrawRoundedRectangle(Screen, null, new Rect(x - 11.5, far > 0 ? y + 4.3 : y - 7.5, 23, 3.2), 1.4, 1.4);
                    dc.DrawRectangle(Glow, null, new Rect(x - 9.5, far > 0 ? y + 4.3 : y - 5.4, 19, 1.1));
                }
                else
                {
                    // a notebook with a sticky note beside it
                    dc.DrawRoundedRectangle(Sheet, SheetEdge, new Rect(x - 10, y - 7.5, 16, 15), 1.5, 1.5);
                    foreach (double dy in new[] { -4.0, -1.3, 1.4, 4.1 }) dc.DrawLine(Rule, new Point(x - 8, y + dy), new Point(x + 4, y + dy));
                    dc.DrawLine(PenInk, new Point(x - 7, y - 4.2), new Point(x - 1, y - 4.2));
                    dc.DrawLine(PenInk, new Point(x - 7, y - 1.5), new Point(x + 2, y - 1.5));
                    dc.DrawRectangle(Sticky, null, new Rect(x + 7.5, y - 3, 6, 6));
                }
            }
            int perSide = (Seats.Count + 1) / 2;
            for (int k = 0; k < perSide; k++)
            {
                double x = Table.Left + 6 + Pitch * (k + 0.5);
                // a small pile of books
                dc.DrawRoundedRectangle(k % 2 == 0 ? CoverC : CoverA, SheetEdge, new Rect(x - 8.5, cy - 3.5, 16, 8), 1.5, 1.5);
                dc.DrawRoundedRectangle(k % 2 == 0 ? CoverB : CoverC, SheetEdge, new Rect(x - 6.5, cy - 4.5, 15, 8), 1.5, 1.5);
                dc.DrawRectangle(Sheet, null, new Rect(x - 4, cy - 2.8, 7, 1.8));
                if (k + 1 >= perSide) continue;
                // pens in a pot, and notes
                var cup = new Point(x + Pitch / 2, cy);
                dc.DrawRectangle(Sticky, null, new Rect(cup.X - 11, cup.Y - 1, 5.5, 5.5));
                dc.DrawRectangle(Pink, null, new Rect(cup.X + 5.5, cup.Y - 4.5, 5.5, 5.5));
                dc.DrawEllipse(Pot, null, cup, 4.4, 4.4);
                dc.DrawEllipse(Red, null, new Point(cup.X - 1.4, cup.Y - 1.0), 1.1, 1.1);
                dc.DrawEllipse(CoverA, null, new Point(cup.X + 1.5, cup.Y - 0.6), 1.1, 1.1);
                dc.DrawEllipse(Egg, null, new Point(cup.X - 0.1, cup.Y + 1.6), 1.1, 1.1);
            }
        }
    }

    // One coworker: works at a desk, wanders from room to room, and takes a break when the clock says so:
    // a smoke or some air outside, a coffee at the desk, a visit to the cat. Several kinds take turns.
    class PersonSim
    {
        enum Mode { Desk, Walk, Visit, Out, Sip, Pet, Lunch }
        static readonly string[] KindNames = { "coffee", "smoke", "walk", "cat" };

        public readonly Person Who;
        public readonly int Index;
        public Point Pos;
        public double Heading, Gait, Anim, SayT;
        public string Say = "", Doing = "";     // Doing: the break under way, or empty
        public int Rank;                        // how many people before this one sit in the same room
        public int OutRank, OutMates;           // place among the people who go outside, and how many of them there are
        public LunchSpot Lunch;                 // the table everybody eats at (set by the layer)
        public int Meet;                        // what the table is for this time: Gather.Meal, Gather.Coffee or Gather.Study (set by the layer)
        readonly Random rnd;
        readonly List<string> kinds;
        readonly List<Point> path = new List<Point>();
        Mode mode = Mode.Desk, then = Mode.Desk;
        double t, dur = 20, retry;
        int room = -1, home = -1, dest = -1, hops, forcedCount;
        bool placed, wasOut, onBreak, lunching;
        DateTime forcedUntil = DateTime.MinValue;
        string forcedKind = "";

        public PersonSim(Person who, int index, int seed)
        {
            Who = who;
            Index = index;
            kinds = Kinds(who);
            rnd = seed < 0 ? new Random() : new Random(seed);
        }

        public string ModeName { get { return mode.ToString(); } }
        public bool Moving { get { return mode == Mode.Walk || mode == Mode.Pet; } }
        public int Pose
        {
            get
            {
                switch (mode)
                {
                    case Mode.Walk: return 0;
                    case Mode.Desk: return 1;
                    case Mode.Out: return 3;
                    case Mode.Pet: return 4;
                    case Mode.Sip: return 5;
                    case Mode.Lunch: return Meet == Gather.Coffee ? 7 : Meet == Gather.Study ? 8 : Meet == Gather.Tree ? 9 : Meet == Gather.Igloo ? 10 : 6;
                }
                return 2;
            }
        }
        public void Reset() { placed = false; }
        public bool GoesOut { get { return kinds.Contains("smoke") || kinds.Contains("walk"); } }
        public bool AtLunch { get { return lunching; } }        // on the way to the table, or at it
        public bool AtTable { get { return mode == Mode.Lunch; } }
        // small talk at the table (the layer sees to it that they speak one at a time)
        public void Chat(int k)
        {
            if (mode != Mode.Lunch || Meet == Gather.Meal) return;
            string[] list = Meet == Gather.Study ? StudyChat : Meet == Gather.Tree ? TreeChat : Meet == Gather.Igloo ? IglooChat : CoffeeChat;
            Speak(list[(k & 0x7fffffff) % list.Length]);
        }
        public void Chat() { if (mode == Mode.Lunch && Meet != Gather.Meal) Speak(Pick(Meet == Gather.Study ? StudyChat : Meet == Gather.Tree ? TreeChat : Meet == Gather.Igloo ? IglooChat : CoffeeChat)); }
        string Pick(string[] words) { return words[rnd.Next(words.Length)]; }
        public bool Seated { get { return mode == Mode.Desk || mode == Mode.Sip; } }
        public int RoomNow { get { return room; } }
        // the cat has come over to say hello
        public void Notice(string text) { if (Seated && SayT <= 0) Speak(text); }
        bool HasSeat(CatMap map) { return Lunch != null && Index < Lunch.Seats.Count && Lunch.Room >= 0 && Lunch.Room < map.Rooms.Count; }

        // the kinds of break somebody takes; "cat,coffee" means the two take turns
        public static List<string> Kinds(Person w)
        {
            var list = new List<string>();
            foreach (string part in (w.Break ?? "").Split(',', '+', '/', ' '))
            {
                string k = part.Trim().ToLowerInvariant();
                if (Array.IndexOf(KindNames, k) >= 0 && !list.Contains(k)) list.Add(k);
            }
            return list;
        }

        // Breaks come round by the clock. About one round in four everybody keeps the usual time (with 60 and 5: ten
        // to the hour until five to), so those who go out together now and then do; the other rounds each person goes
        // at a time of their own, so nobody trails after somebody else all day. It follows from the date, the round
        // and the name: every launcher shows the same.
        static bool Window(Person w, DateTime now)
        {
            if (w.BreakFor <= 0) return false;
            double every = Math.Max(1, w.BreakEvery), length = Math.Min(w.BreakFor, every * 0.9);
            double usual = Math.Min(every * 5 / 6, every - length);
            double total = now.TimeOfDay.TotalMinutes;
            long round = (long)Math.Floor(total / every);
            long day = now.Year * 372 + now.Month * 31 + now.Day;
            bool together = Mix(day * 1000 + round, 0) % 4 == 0 || KindAt(w, now) == "smoke";       // the smokers go out together
            double start = usual;
            if (!together)
            {
                uint name = 2166136261;
                foreach (char c in w.Name ?? "") name = (name ^ c) * 16777619;
                start = (Mix(day * 1000 + round, name) % 1000) / 1000.0 * (every - length);
            }
            double m = total - round * every;
            return m >= start && m < start + length;
        }

        public static uint Hash(long a) { return Mix(a, 2654435761); }

        static uint NameHash(string name)
        {
            uint h = 2166136261;
            unchecked { foreach (char c in name ?? "") h = (h ^ c) * 16777619; }
            return h;
        }

        // Where somebody goes, by the clock and their name alone, so every launcher shows the same: the day is cut into
        // slots (8 minutes at a desk, 2 for someone who wanders); in some of them they look into another room for a while.
        // The room is picked by its place in the plan, so it is the same room wherever the plan is the same.
        public static bool AwayAt(Person w, DateTime now, int rooms, out int pick, out double fx, out double fy)
        {
            bool wanders = w.Habit == "wander";
            double slotMin = wanders ? 2 : 8, sec = now.TimeOfDay.TotalSeconds;
            long day = now.Year * 372 + now.Month * 31 + now.Day, slot = (long)Math.Floor(sec / 60 / slotMin);
            uint h = Mix(day * 10000 + slot, NameHash(w.Name));
            double into = sec - slot * slotMin * 60, len = slotMin * 60;
            pick = (int)((h >> 12) % (uint)Math.Max(1, rooms - 1));
            fx = ((h >> 4) % 100) / 100.0;
            fy = ((h >> 20) % 100) / 100.0;
            if (wanders) return h % 100 < 85 && into >= 8 && into < len - 8;
            if (h % 100 >= 45) return false;
            double start = (h % 1000) / 1000.0 * (len - 120);
            return into >= start && into < start + 70;
        }

        static uint Mix(long a, uint b)
        {
            unchecked
            {
                ulong x = (ulong)a * 0x9E3779B97F4A7C15UL ^ b * 0xC2B2AE3D27D4EB4FUL;
                x ^= x >> 31; x *= 0xBF58476D1CE4E5B9UL; x ^= x >> 27;
                return (uint)(x >> 16);
            }
        }
        public static bool InBreak(Person w, DateTime now) { return Kinds(w).Count > 0 && Window(w, now); }

        // which kind it is this time round: with two kinds and a break every hour they swap every hour
        public static string KindAt(Person w, DateTime now)
        {
            List<string> list = Kinds(w);
            if (list.Count == 0) return "";
            long round = (long)Math.Floor(now.TimeOfDay.TotalMinutes / Math.Max(1, w.BreakEvery));
            return list[(int)(round % list.Count)];
        }

        // "take a break now": each press sends them on the next kind
        public void ForceBreak(DateTime now)
        {
            if (kinds.Count == 0) return;
            forcedKind = kinds[forcedCount++ % kinds.Count];
            forcedUntil = now.AddMinutes(Math.Max(0.5, Who.BreakFor));
            onBreak = false;
        }

        public static int HomeRoom(Person w, int index, CatMap map)
        {
            string want = (w.Room ?? "").Trim();
            if (want.Length > 0)
                for (int i = 0; i < map.Names.Count; i++)
                    if (string.Equals(map.Names[i], want, StringComparison.OrdinalIgnoreCase)) return i;
            return index % Math.Max(1, map.RealRooms);
        }

        static double Norm(double a)
        {
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a < -Math.PI) a += 2 * Math.PI;
            return a;
        }
        void Turn(double want, double dt) { Heading = Norm(Heading + Store.Clamp(Norm(want - Heading), -5 * dt, 5 * dt)); }
        // one desk each: side by side from the left along the bottom wall, a second row above when the room is full
        public const double DeskPitch = 64, DeskRow = 58;
        Point Seat(CatMap map)
        {
            Point p = map.Seats[home];
            Rect r = map.Rooms[home];
            int per = Math.Max(1, (int)((r.Right - 120 - p.X) / DeskPitch) + 1);
            return new Point(p.X + DeskPitch * (Rank % per), Math.Max(r.Top + 20, p.Y - DeskRow * (Rank / per)));
        }
        public Point Desk(CatMap map) { return Seat(map); }
        public const double OutGap = 62;        // between people standing outside
        // side by side in a row outside the top wall, turned to each other in pairs
        Point OutSpot(CatMap map) { Point o = map.SmokeSpot; return new Point(o.X - OutGap * 0.6 * OutRank, o.Y); }
        void Speak(string text) { Say = text; SayT = 2.6; }
        public void SayNow(string text, double seconds) { Say = text; SayT = seconds; }
        public bool Gone;             // gone home for the day
        bool Wanders { get { return Who.Habit == "wander"; } }
        // mostly at work: those with a desk get up every five to twelve minutes, even the one who likes to wander sits a while
        double DeskTime() { return Wanders ? 40 + rnd.NextDouble() * 80 : 300 + rnd.NextDouble() * 420; }

        public void Settle(CatMap map)
        {
            if (placed && home >= 0 && home < map.Rooms.Count) return;
            home = HomeRoom(Who, Index, map);
            path.Clear();
            placed = true;
            if (mode == Mode.Out) { Pos = OutSpot(map); return; }
            if (mode == Mode.Lunch && HasSeat(map))
            {
                // the window changed size during lunch: stay at the table
                room = Lunch.Room;
                Pos = Lunch.Seats[Index];
                Heading = Lunch.Facing[Index];
                return;
            }
            mode = Mode.Desk;
            then = Mode.Desk;
            Doing = "";
            onBreak = false;
            lunching = false;
            hops = 0;
            room = home;
            Pos = Seat(map);
            Heading = 0;
            t = 0;
            dur = Wanders ? 20 + rnd.NextDouble() * 40 : 60 + rnd.NextDouble() * 180;
        }

        void SetPath(List<Point> way, int to, Mode after)
        {
            path.Clear();
            path.AddRange(way);
            dest = to;
            then = after;
            mode = Mode.Walk;
            t = 0;
        }

        // off to some other room, picked at random
        void Visit(CatMap map, int b, double fx, double fy)
        {
            Rect r = map.Rooms[b];
            var target = new Point(r.X + fx * r.Width, r.Y + r.Height * (0.3 + 0.7 * fy));
            hops++;
            SetPath(map.Way(room, b, target), b, Mode.Visit);
        }

        void Stroll(CatMap map)
        {
            int n = map.Rooms.Count, b = room;
            if (n > 1) { b = rnd.Next(n - 1); if (b >= room) b++; }
            Rect r = map.Rooms[b];
            var target = new Point(r.X + rnd.NextDouble() * r.Width, r.Y + r.Height * (0.3 + 0.7 * rnd.NextDouble()));
            hops++;
            SetPath(map.Way(room, b, target), b, Mode.Visit);
        }

        void GoHome(CatMap map, Mode after) { SetPath(map.Way(room, home, Seat(map)), home, after); }

        void GoOut(CatMap map, string kind)
        {
            SetPath(map.WayOut(room, OutSpot(map)), room, Mode.Out);
            Speak(kind == "smoke" ? "담배 타임~" : "바람 쐬고 올게요~");
        }

        void GoIn(CatMap map)
        {
            List<Point> back = map.WayOut(home, OutSpot(map));
            back.Reverse();
            back.RemoveAt(0);
            back.Add(Seat(map));
            SetPath(back, home, Mode.Desk);
            wasOut = true;
            Doing = "";
        }

        // where to stand to reach the cat: beside it, inside the room
        static Point PetSpot(Rect r, Point c)
        {
            const double d = 31;
            Point[] tries = { new Point(c.X - d, c.Y), new Point(c.X + d, c.Y), new Point(c.X, c.Y + d), new Point(c.X, c.Y - d) };
            foreach (Point p in tries) if (r.Contains(p)) return p;
            return new Point(Store.Clamp(c.X - d, r.Left, r.Right), Store.Clamp(c.Y, r.Top, r.Bottom));
        }

        // false when the break cannot start just yet (the cat is between rooms)
        bool StartBreak(string kind, CatMap map, CatLayer cat)
        {
            if (kind == "cat" && (cat == null || !cat.Active)) kind = "coffee";       // no cat about
            if (kind == "cat")
            {
                int cr = cat.RoomAt();
                if (cr < 0 || cr >= map.Rooms.Count || !cat.Hold(3)) return false;
                SetPath(map.Way(room, cr, PetSpot(map.Rooms[cr], cat.Pos)), cr, Mode.Pet);
                Speak("야옹아~");
            }
            else if (kind == "coffee")
            {
                if (mode == Mode.Desk) { mode = Mode.Sip; t = 0; Speak("커피 한 잔~"); }
                else GoHome(map, Mode.Sip);
            }
            else GoOut(map, kind);
            Doing = kind;
            onBreak = true;
            return true;
        }

        // everybody to the table, from wherever they are
        void GoLunch(CatMap map)
        {
            var way = new List<Point>();
            int from = room;
            Point entry = Pos;
            if (mode == Mode.Out)
            {
                // in through the entrance first
                List<Point> back = map.WayOut(home, OutSpot(map));
                back.Reverse();
                back.RemoveAt(0);
                way.AddRange(back);
                from = home;
                entry = map.DoorIn[home];
            }
            if (Lunch.TreeMode && Lunch.InHall) way.AddRange(map.WayToLane(from, Lunch.HallLane, Lunch.Seats[Index]));     // out to the tree in the corridor
            else
            {
                if (from != Lunch.Room)
                {
                    entry = map.DoorIn[Lunch.Room];
                    way.AddRange(map.Way(from, Lunch.Room, entry));
                }
                way.AddRange(Lunch.Approach(entry, Index));
            }
            SetPath(way, Lunch.Room, Mode.Lunch);
            lunching = true;
            wasOut = false;
            Doing = "";
            if (rnd.NextDouble() < 0.6) Speak(Meet == Gather.Coffee ? Pick(CoffeeGo) : Meet == Gather.Study ? Pick(StudyGo) : Who.Item == "lunchbag" ? "도시락 먹자~♪" : "밥 먹으러 가요~");
        }

        // back to work
        void LeaveLunch(CatMap map)
        {
            lunching = false;
            var way = new List<Point>();
            if (HasSeat(map) && Lunch.TreeMode && Lunch.InHall)
            {
                List<Point> back = map.WayToLane(home, Lunch.HallLane, Pos);
                back.Reverse();
                back.RemoveAt(0);
                way.AddRange(back);
                way.Add(Seat(map));
                SetPath(way, home, Mode.Desk);
                Speak(Pick(TreeChat));
                return;
            }
            if (HasSeat(map) && room == Lunch.Room) way.AddRange(Lunch.Leave(home == room ? Seat(map) : map.DoorIn[room], Index));
            if (home == room) way.Add(Seat(map));
            else way.AddRange(map.Way(room, home, Seat(map)));
            SetPath(way, home, Mode.Desk);
            if (rnd.NextDouble() < 0.5) Speak(Meet == Gather.Coffee ? Pick(CoffeeBye) : Meet == Gather.Study ? Pick(StudyBye) : "잘 먹었습니다~");
        }

        // for a still picture: already at the table
        public void SitAtLunch(CatMap map)
        {
            Settle(map);
            if (!HasSeat(map)) return;
            path.Clear();
            mode = Mode.Lunch;
            lunching = true;
            Doing = "";
            room = Lunch.Room;
            Pos = Lunch.Seats[Index];
            Heading = Lunch.Facing[Index];
        }

        public void EndLunch()
        {
            if (mode == Mode.Lunch) { mode = Mode.Desk; SayT = 0; }
            lunching = false;
            placed = false;
        }

        void Arrive()
        {
            room = dest;
            mode = then;
            t = 0;
            switch (mode)
            {
                case Mode.Desk:
                    dur = DeskTime();
                    hops = 0;
                    if (wasOut) { wasOut = false; Speak("복귀!"); }
                    break;
                case Mode.Visit:
                    dur = Wanders ? 6 + rnd.NextDouble() * 9 : 8 + rnd.NextDouble() * 12;
                    if (rnd.NextDouble() < 0.14) Speak(Who.Item == "lunchbag" ? "도시락~♪" : "안녕하세요~");
                    break;
                case Mode.Sip:
                    Speak("커피 한 잔~");
                    break;
                case Mode.Pet:
                    Speak("쓰담쓰담~");
                    break;
                case Mode.Lunch:
                    if (Lunch != null && Index < Lunch.Seats.Count) Pos = Lunch.Seats[Index];
                    if (rnd.NextDouble() < 0.7) Speak(Meet == Gather.Coffee ? Pick(CoffeeSit) : Meet == Gather.Study ? Pick(StudySit) : LunchWords[rnd.Next(LunchWords.Length)]);
                    break;
            }
        }
        static readonly string[] LunchWords = { "잘 먹겠습니다~", "맛있겠다~", "배고팠어요~", "오늘 메뉴 좋네요" };
        static readonly string[] CoffeeGo = { "커피 타임~", "커피 한 잔 해요~", "잠깐 쉬어요~" };
        static readonly string[] CoffeeSit = { "커피 향 좋다~", "한 잔 할까요~", "오늘은 뭐 마셔요?" };
        static readonly string[] CoffeeChat = { "ㅋㅋㅋ", "진짜요?", "주말에 뭐 했어요?", "이 커피 맛있네~", "오늘 점심 뭐 먹죠?", "그 얘기 들었어요?", "아 맞다!", "대박", "저도요~", "그러니까요~", "하하하", "요즘 바쁘죠?" };
        static readonly string[] CoffeeBye = { "잘 마셨어요~", "다시 일하러~", "또 얘기해요~" };
        static readonly string[] StudyGo = { "스터디 가요~", "공부하러 가요~", "책 챙겨서~" };
        static readonly string[] StudySit = { "오늘은 어디부터죠?", "시작할까요~", "책 펴요~" };
        static readonly string[] IglooChat = { "눈 벽돌 하나 더!", "여기 틈 막아요~", "춥다 추워 ㅋㅋ", "입구는 이쪽으로!", "단단하게 다져요", "야롱이 발자국 ㅋㅋ", "거의 다 됐다!", "안에 들어가 볼까요?", "핫초코 마시고 해요", "벽돌 모양 예쁘다", "한 층 더 올려요", "내일 또 쌓아요" };
        static readonly string[] TreeChat = { "여기 하나 더!", "전구 켜 볼까요?", "조금 더 왼쪽~", "예쁘다~", "줄 엉켰어요 ㅋㅋ", "별은 마지막에!", "리본 어디 있어요?", "사진 찍어요!", "메리 크리스마스~", "오너먼트 주세요", "반짝반짝✨", "내일 마저 해요" };
        static readonly string[] StudyChat = { "음…", "아하!", "여기 중요해요", "다음 장!", "질문 있어요", "필기 중…", "이건 왜 그렇죠?", "오~ 그렇구나", "밑줄 쫙", "한 번 더요" };
        static readonly string[] StudyBye = { "수고하셨어요~", "오늘은 여기까지!", "다음 주에 또~" };

        // lunchNow: it is the time everybody eats together
        public void Step(double dt, DateTime now, CatMap map, CatLayer cat, bool lunchNow)
        {
            if (map == null || !map.Valid) return;
            Settle(map);
            if (dt > 0.1) dt = 0.1;
            t += dt;
            Anim += dt;
            if (SayT > 0) SayT -= dt;
            if (retry > 0) retry -= dt;
            bool forced = now < forcedUntil;
            bool breakNow = forced || (kinds.Count > 0 && Window(Who, now));
            if (!breakNow) onBreak = false;
            bool eat = lunchNow && HasSeat(map);
            bool due = breakNow && !onBreak && !eat;       // no breaks during lunch
            if (eat && !lunching && mode != Mode.Walk) GoLunch(map);      // somebody who is walking gets there first
            switch (mode)
            {
                case Mode.Walk:
                    if (then == Mode.Pet && cat != null) cat.Hold(2);          // the cat waits for its visitor
                    if (path.Count == 0) { Arrive(); break; }
                    Vector d = path[0] - Pos;
                    double dist = d.Length;
                    if (dist < 2.5) { path.RemoveAt(0); break; }
                    Heading = Norm(Heading + Store.Clamp(Norm(Math.Atan2(d.Y, d.X) - Heading), -9 * dt, 9 * dt));
                    double step = Math.Min((Wanders ? 46 : 54) * dt, dist);
                    Pos = new Point(Pos.X + d.X / dist * step, Pos.Y + d.Y / dist * step);
                    Gait += step * 0.2;
                    break;
                case Mode.Desk:
                case Mode.Visit:
                    if (mode == Mode.Desk) Turn(0, dt);
                    if (due)
                    {
                        if (retry <= 0 && !StartBreak(forced ? forcedKind : KindAt(Who, now), map, cat)) retry = 1;
                    }
                    else
                    {
                        // by the clock (the same on every screen): off to another room in the away slots, back home after
                        int pick;
                        double fx, fy;
                        bool away = AwayAt(Who, now, map.Rooms.Count, out pick, out fx, out fy);
                        int to = map.Rooms.Count > 1 ? (pick >= home ? pick + 1 : pick) : home;
                        if (away && to != home && (mode == Mode.Desk || room != to) && t > 1) Visit(map, to, fx, fy);
                        else if (!away && mode == Mode.Visit && t > 1) GoHome(map, Mode.Desk);
                    }
                    break;
                case Mode.Out:
                    // those who go out at the same time stand in pairs, turned to each other
                    Turn(OutRank % 2 == 1 ? 0 : (OutRank + 1 < OutMates ? Math.PI : Math.PI / 2), dt);
                    if (!breakNow && t > 2) GoIn(map);
                    break;
                case Mode.Sip:
                    Turn(0, dt);
                    if (!breakNow && t > 4)
                    {
                        mode = Mode.Desk;
                        Doing = "";
                        t = 0;
                        dur = DeskTime();
                    }
                    break;
                case Mode.Pet:
                    bool there = cat != null && cat.Active && (cat.Pos - Pos).Length < 80;
                    if (there)
                    {
                        cat.Hold(1);
                        cat.Pet();
                        Vector to = cat.Pos - Pos;
                        Turn(Math.Atan2(to.Y, to.X), dt);
                    }
                    if (!there || (!breakNow && t > 6))
                    {
                        Doing = "";
                        GoHome(map, Mode.Desk);
                    }
                    break;
                case Mode.Lunch:
                    if (HasSeat(map))
                    {
                        Pos = Lunch.Seats[Index];
                        Turn(Lunch.Facing[Index], dt);
                    }
                    if (!eat && t > 3) LeaveLunch(map);
                    break;
            }
        }
    }

    class PeopleLayer : FrameworkElement
    {
        public const double Scale = 1.3;
        public readonly List<PersonSim> Sims = new List<PersonSim>();
        public CatMap Map;
        public CatLayer Cat;        // so that people can find the cat
        public LunchSpot Lunch;     // the table, once the rooms are known
        public bool Active;
        public bool CoffeeOn = true, StudyOn = true, TreeOn = true;     // coffee together now and then; the study group in Thursday's lunch hour
        int lunchFrom = -1, lunchTo = -1;       // minutes after midnight; -1: nobody eats together
        string lunchRoom = "";
        DateTime lunchForced = DateTime.MinValue;
        int forcedKind = Gather.Meal, tableKind = Gather.Meal;      // what "now, for a look" asked for; what is on the table
        double tableShow, steam, talkIn = 2;
        int lastTalker = -1;
        long lastBucket = -1;
        DateTime talkClock = DateTime.Now;
        Random talk = new Random();

        public PeopleLayer() { IsHitTestVisible = false; }

        public void SetPeople(IList<Person> people, int seed)
        {
            Sims.Clear();
            for (int i = 0; i < people.Count; i++) Sims.Add(new PersonSim(people[i], i, seed < 0 ? -1 : seed + i));
            talk = seed < 0 ? new Random() : new Random(seed + 77);
            tableShow = 0;
            Arrange();
        }

        public void SetMap(CatMap m)
        {
            if (m != null && m.Same(Map))
            {
                // the same rooms: only how far down the folders reach may have changed, and with it the best place for the table
                if (!m.Floor.SequenceEqual(Map.Floor) && !Sims.Any(x => x.AtLunch))
                {
                    Map = m;
                    SetSpot();
                    InvalidateVisual();
                }
                return;
            }
            Map = m;
            Arrange();
        }

        // when everybody eats together ("11:30-12:00", or empty for never) and in which room (empty: wherever there is room)
        public void SetLunch(string span, string room)
        {
            if (!LunchSpot.ParseSpan(span, out lunchFrom, out lunchTo)) lunchFrom = lunchTo = -1;
            lunchRoom = room ?? "";
            SetSpot();
            InvalidateVisual();
        }

        void SetSpot()
        {
            Lunch = Map != null && Map.Valid ? LunchSpot.Make(Map, Sims, lunchRoom) : null;
            foreach (PersonSim s in Sims) s.Lunch = Lunch;
        }

        // what brings everybody to the table right now: Gather.Meal, Gather.Coffee, Gather.Study, or Gather.None
        public int GatherNow(DateTime now)
        {
            if (Lunch == null) return Gather.None;
            if (now < lunchForced) return forcedKind;
            return Gather.At(now, lunchFrom, lunchTo, CoffeeOn, StudyOn, TreeOn);
        }

        // the cat's place while the igloo goes up (null at any other time)
        public Point? MeetSpot(DateTime clock)
        {
            if (!Active || Lunch == null || Map == null || !Map.Valid || Sims.Count == 0 || GatherNow(clock) != Gather.Igloo) return null;
            Point c = Lunch.TreeCenter;
            double R = Lunch.TreeRadius;
            if (Lunch.InHall)
            {
                double right = c.X + R + 64;
                if (Lunch.TreeMode) foreach (Point p in Lunch.Seats) right = Math.Max(right, p.X);
                return new Point(Math.Min(Map.Plan.Right - 24, right + 30), c.Y + 3);
            }
            return new Point(Store.Clamp(c.X + R + 18, Lunch.Bounds.Left + 8, Lunch.Bounds.Right - 8), Store.Clamp(c.Y + 4, Lunch.Bounds.Top + 8, Lunch.Bounds.Bottom - 8));
        }

        // "now", for a look at it
        // The time counts from the moment everybody has sat down (walking over takes a minute or so); if somebody
        // never gets there, it ends anyway once GatherMax minutes are up.
        public const double GatherMax = 4;
        double forceStay;
        DateTime forceFrom = DateTime.MinValue;
        public void Force(int kind, double minutes)
        {
            forcedKind = kind;
            forceFrom = DateTime.Now;
            forceStay = minutes > 0 ? minutes : 0;
            lunchForced = minutes > 0 ? DateTime.Now.AddMinutes(GatherMax + minutes) : DateTime.MinValue;
        }
        public void ForceLunch(double minutes) { Force(Gather.Meal, minutes); }
        public bool ForcedNow { get { return DateTime.Now < lunchForced; } }

        // for a still picture: everybody at the table, or back at work
        public void ShowLunch(bool on, int kind = Gather.Meal)
        {
            if (on && Lunch != null && Map != null && Map.Valid)
            {
                tableKind = kind;
                Lunch.UseTree(Gather.Ring(kind));
                foreach (PersonSim s in Sims) { s.Meet = kind; s.SitAtLunch(Map); }
                for (int i = 0; i < Sims.Count; i += 3) Sims[i].Chat();     // a word or two, for the picture
                tableShow = 1;
            }
            else
            {
                tableShow = 0;
                foreach (PersonSim s in Sims) s.EndLunch();
            }
            InvalidateVisual();
        }

        // people who share a room sit side by side; everyone goes back to where they belong
        void Arrange()
        {
            if (Map != null && Map.Valid)
            {
                var count = new Dictionary<int, int>();
                foreach (PersonSim s in Sims)
                {
                    int home = PersonSim.HomeRoom(s.Who, s.Index, Map), n;
                    count.TryGetValue(home, out n);
                    s.Rank = n;
                    count[home] = n + 1;
                }
            }
            int outside = 0;
            foreach (PersonSim s in Sims) s.OutRank = s.GoesOut ? outside++ : 0;
            foreach (PersonSim s in Sims) s.OutMates = outside;
            SetSpot();
            foreach (PersonSim s in Sims) s.Reset();
            InvalidateVisual();
        }

        public void ForceBreak(int index)
        {
            if (index >= 0 && index < Sims.Count) Sims[index].ForceBreak(DateTime.Now);
        }

        // Small talk over coffee, and the odd word at the study group: one at a time, and not the same one twice running.
        void Talk(double dt, int kind)
        {
            if (kind != Gather.Coffee && kind != Gather.Study && kind != Gather.Tree && kind != Gather.Igloo) return;
            // who speaks and what, by the clock: the same on every screen
            double period = kind == Gather.Study ? 4 : kind == Gather.Igloo ? 4 : kind == Gather.Tree ? 3.5 : 3;
            long bucket = (long)Math.Floor(talkClock.TimeOfDay.TotalSeconds / period) + (talkClock.Year * 372L + talkClock.Month * 31 + talkClock.Day) * 100000;
            if (bucket == lastBucket) return;
            lastBucket = bucket;
            uint h = PersonSim.Hash(bucket);
            if (kind == Gather.Study && h % 3 != 0) return;         // a quiet room, mostly
            List<PersonSim> seated = Sims.Where(x => x.AtTable).OrderBy(x => x.Index).ToList();
            if (seated.Count == 0 || seated.Any(x => x.SayT > 0.6)) return;
            int pick = (int)(h % (uint)seated.Count);
            if (seated.Count > 1 && seated[pick].Index == lastTalker) pick = (pick + 1) % seated.Count;
            seated[pick].Chat((int)(h >> 8));
            lastTalker = seated[pick].Index;
        }

        // One tick of the window's animation clock. Returns true while somebody is walking.
        // People at their desks (or eating) only fidget, so they are redrawn on the slow frames only.
        public bool Tick(double dt, bool slowFrame) { return Tick(dt, slowFrame, DateTime.Now); }

        public bool Tick(double dt, bool slowFrame, DateTime clock)
        {
            if (!Active || Sims.Count == 0) return false;
            bool moving = false, anyone = false;
            int kind = GatherNow(clock);
            if (forceStay > 0 && clock < lunchForced && Sims.All(x => x.AtTable))
            {
                lunchForced = clock.AddMinutes(forceStay);       // everybody is seated: from now on
                forceStay = 0;
            }
            bool lunch = kind != Gather.None;
            if (lunch && Lunch != null && !Sims.Any(x => x.AtLunch && x.Meet != kind)) Lunch.UseTree(Gather.Ring(kind));
            if (lunch) tableKind = kind;
            LunchSpot.TreeDone = Gather.TreeDone(clock);
            LunchSpot.IglooDone = clock < lunchForced && forcedKind == Gather.Igloo ? 0.3 + 0.65 * Store.Clamp((clock - forceFrom).TotalMinutes / 4, 0, 1) : Gather.IglooDone(clock);
            talkClock = clock;
            Talk(Math.Min(dt, 0.1), kind);
            foreach (PersonSim s in Sims)
            {
                if (s.Gone) continue;
                if (lunch) s.Meet = kind;
                s.Step(dt, clock, Map, Cat, lunch);
                if (s.Moving || s.SayT > 0) moving = true;
                if (s.AtLunch) anyone = true;
            }
            // the table is laid when lunch begins and cleared once the last one has got up
            double want = lunch || anyone ? 1 : 0, d = Math.Min(dt, 0.1);
            if (tableShow != want)
            {
                tableShow = Store.Clamp(tableShow + (want > tableShow ? 2.5 : -1.2) * d, 0, 1);
                moving = true;
            }
            steam += d;
            if (StepVisit(d, clock)) moving = true;
            if (StepRide(d, clock)) moving = true;
            if (StepKid(d, clock, kind)) moving = true;
            if (moving || slowFrame) InvalidateVisual();
            return moving;
        }

        // ------------------------------------------------ home on the cat's back
        // At the time set, the cat comes to that person, they climb on its back and it carries them out of the
        // entrance; they are gone for the rest of the day (the same on every screen: it goes by the clock).
        public string RideName = "", CatName = "";
        public int RideMinute = -1;
        int ridePhase;              // 0 nothing, 1 the cat comes, 2 climbing on, 3 riding (out, or round the office), 4 getting off again
        bool rideTour;              // this time only a lap of the office: back to the desk afterwards
        bool rideHomeAgain;         // the lap is the way back in, after going home
        DateTime tourDay = DateTime.MinValue, tourForced = DateTime.MinValue;
        static readonly string[] TourLines = { "이랴~!", "비켜주세요~", "고야롱 출발~", "다녀갑니다~", "우와 빠르다!", "한 바퀴 더?" };
        Point ridePos;
        double rideHeading, rideGait, rideT, rideTail;
        List<Point> ridePath = new List<Point>();
        DateTime rideDay = DateTime.MinValue, rideForced = DateTime.MinValue, rideBackAt = DateTime.MinValue;
        string rideSay;
        double rideSayT;
        public int RidePhase { get { return ridePhase; } }
        public void ForceRide() { rideForced = DateTime.Now; }
        public void ForceTour() { tourForced = DateTime.Now; }
        public bool Touring { get { return ridePhase != 0 && rideTour; } }

        // once a day, at a quiet moment that follows from the date (the same on every screen), a lap of the office on the cat
        public int TourMinute(DateTime day)
        {
            var rnd = new Random(day.Year * 372 + day.Month * 31 + day.Day + 7717);
            int visit = VisitMinute(day), pick = 15 * 60;
            for (int i = 0; i < 60; i++)
            {
                pick = 10 * 60 + rnd.Next(7 * 60 + 20);
                DateTime at = day.Date.AddMinutes(pick);
                bool clash = Math.Abs(pick - visit) < 20 || (RideMinute >= 0 && pick > RideMinute - 30);
                for (int k = -15; k <= 20 && !clash; k += 5) clash = Gather.At(at.AddMinutes(k), lunchFrom, lunchTo, true, true, true) != Gather.None;
                if (!clash) break;
            }
            return pick;
        }

        // a point a little way into room b, below the folders
        Point Inside(int b)
        {
            Rect r = Map.Rooms[b];
            if (b == Map.Lobby) return new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            double floor = b < Map.Floor.Count ? Map.Floor[b] : r.Y + r.Height / 2;
            double y = Store.Clamp(Math.Max(floor + 16, r.Y + r.Height * 0.55), r.Y + 16, r.Bottom - 16);
            return new Point(r.X + r.Width / 2, y);
        }

        List<Point> TourPath(int home, Point back)
        {
            var order = new List<int>();
            int n = Map.RealRooms;
            for (int k = 1; k < n; k++) order.Add((home + k) % n);
            if (Map.Lobby >= 0) order.Insert(order.Count / 2, Map.Lobby);
            order.Add(home);
            var way = new List<Point>();
            int cur = home;
            foreach (int b in order)
            {
                way.AddRange(Map.Way(cur, b, b == home ? back : Inside(b)));
                cur = b;
            }
            return way;
        }

        PersonSim Rider()
        {
            string n = (RideName ?? "").Trim();
            return n.Length == 0 ? null : Sims.FirstOrDefault(x => string.Equals((x.Who.Name ?? "").Trim(), n, StringComparison.OrdinalIgnoreCase));
        }

        bool StepRide(double dt, DateTime clock)
        {
            PersonSim rider = Rider();
            if (rider == null || Map == null || !Map.Valid || Cat == null) { ridePhase = 0; return false; }
            double m = clock.TimeOfDay.TotalMinutes;
            if (rideSayT > 0) rideSayT -= dt;
            rideTail += dt * 2.5;
            if (ridePhase == 0)
            {
                // a few minutes after going home they are back: the cat carries them in again, to the desk
                if (rideBackAt != DateTime.MinValue && clock >= rideBackAt)
                {
                    rideBackAt = DateTime.MinValue;
                    int home = rider.RoomNow;
                    if (!Cat.Away && home >= 0 && home < Map.RealRooms)
                    {
                        Cat.Away = true;
                        ridePos = new Point(Map.Outside.X - 60, Map.Outside.Y);
                        ridePath = Map.WayOut(home, Map.Outside);
                        ridePath.Reverse();
                        ridePath.Add(rider.Desk(Map));
                        rideTour = true; rideHomeAgain = true;
                        ridePhase = 3; rideT = 0;
                        rideSay = "다시 출근~!"; rideSayT = 2.6;
                        return true;
                    }
                    rider.Gone = false; rider.Reset();
                }
                bool forced = rideForced != DateTime.MinValue;
                bool due = RideMinute >= 0 && rideDay.Date != clock.Date && m >= RideMinute && m < RideMinute + 2;
                // the lap of the office: once a day, when they sit at their desk (asked for: as soon as they do)
                bool tour = false;
                if (!forced && !due && !rider.Gone && rider.Seated && !rider.AtLunch && rider.RoomNow >= 0 && rider.RoomNow < Map.RealRooms)
                {
                    int tm = TourMinute(clock);
                    tour = tourForced != DateTime.MinValue || (tourDay.Date != clock.Date && m >= tm && m < tm + 5);
                }
                // away only while the ride lasts: at any other time (also when the launcher starts later) at the desk
                if (!forced && !due && !tour)
                {
                    if (rideBackAt == DateTime.MinValue && rider.Gone) { rider.Gone = false; rider.Reset(); }
                    return false;
                }
                if (!forced && !tour && rider.Gone) return false;
                rideTour = tour;
                if (tour) { tourForced = DateTime.MinValue; tourDay = clock; }
                rideForced = DateTime.MinValue;
                if (forced || due) rideBackAt = clock.AddMinutes(forced ? 2 : 3);
                if (!tour) rideDay = clock;
                Cat.Away = true;
                int from = Cat.RoomAt();
                ridePos = Cat.Pos;
                int to = rider.RoomNow;
                ridePath = from >= 0 ? Map.Way(from, to, rider.Pos) : Map.WayToLane(to, Map.Lane[to], ridePos);
                if (from < 0) { ridePath.Reverse(); }
                ridePhase = 1;
                rider.SayNow((CatName.Length > 0 ? CatName : "야옹아") + (tour ? "~ 한 바퀴 돌자!" : "~ 퇴근하자!"), 3);
                return true;
            }
            if (ridePhase == 1)
            {
                Vector to = rider.Pos - ridePos;
                if (ridePath.Count > 0 && (ridePath[0] - ridePos).Length < 2.5) ridePath.RemoveAt(0);
                if (ridePath.Count == 0 && to.Length < 6) { ridePhase = 2; rideT = 0; rideSay = "야옹!"; rideSayT = 1.6; return true; }
                RideWalk(ridePath.Count > 0 ? ridePath[0] : rider.Pos, dt, 46);
                return true;
            }
            if (ridePhase == 2)
            {
                rideT += dt;
                if (rideT > 1.6 && rideTour)
                {
                    ridePhase = 3; rideT = 0;
                    rider.Gone = true;
                    ridePath = TourPath(rider.RoomNow, rider.Pos);
                    rideSay = TourLines[0]; rideSayT = 2.4;
                }
                else if (rideT > 1.6)
                {
                    ridePhase = 3;
                    rider.Gone = true;
                    ridePath = Map.WayOut(rider.RoomNow, Map.Outside);
                    ridePath.Add(new Point(Map.Outside.X - 60, Map.Outside.Y));
                    rideSay = "퇴근~!"; rideSayT = 2.4;
                }
                return true;
            }
            if (ridePhase == 4)
            {
                // off its back at the desk; a moment later the cat goes its own way again
                rideT += dt;
                if (rideT > 1.8) { ridePhase = 0; rideTour = false; Cat.Back(); }
                return true;
            }
            // out of the door and away, or round the office
            if (ridePath.Count > 0 && (ridePath[0] - ridePos).Length < 2.5) ridePath.RemoveAt(0);
            if (rideTour)
            {
                rideT += dt;
                int line = (int)(rideT / 6.5);
                if (rideSayT <= 0 && rideT - line * 6.5 < dt * 1.5) { rideSay = TourLines[line % TourLines.Length]; rideSayT = 2.2; }
                if (ridePath.Count == 0)
                {
                    ridePhase = 4; rideT = 0;
                    rider.Gone = false; rider.Reset();
                    rider.SayNow(rideHomeAgain ? "다녀왔습니다~" : "고마워 " + (CatName.Length > 0 ? CatName : "야옹아") + "~", 2.6);
                    rideHomeAgain = false;
                    rideSay = "야옹~"; rideSayT = 1.6;
                    return true;
                }
                RideWalk(ridePath[0], dt, 82);
                return true;
            }
            if (ridePath.Count == 0) { ridePhase = 0; Cat.Back(); return true; }
            RideWalk(ridePath[0], dt, 70);
            return true;
        }

        void RideWalk(Point to, double dt, double speed)
        {
            Vector d = to - ridePos;
            double dist = d.Length, step = Math.Min(speed * dt, dist);
            if (dist < 0.01) return;
            rideHeading = Math.Atan2(d.Y, d.X);
            ridePos = new Point(ridePos.X + d.X / dist * step, ridePos.Y + d.Y / dist * step);
            rideGait += step * 0.25;
        }

        void DrawRide(DrawingContext dc)
        {
            if (ridePhase == 0) return;
            PersonSim rider = Rider();
            CatArt.Draw(dc, ridePos, rideHeading, ridePhase == 2 || ridePhase == 4 ? CatPose.Sit : CatPose.Walk, rideGait, rideTail, 0, rideTail, CatLayer.Scale * (ridePhase == 3 ? 1.25 : 1));
            if (ridePhase == 3 && rider != null)
                PersonArt.Draw(dc, new Point(ridePos.X - 2 * Math.Cos(rideHeading), ridePos.Y - 2 * Math.Sin(rideHeading)), rideHeading, rider.Who, 2, 0, rideT, Scale * 0.8,
                    rideSayT > 0 ? rideSay : null, "", false, false, ActualWidth - ridePos.X);
            else if (rideSayT > 0)
            {
                FormattedText ft = Ui.Text(rideSay, Ui.Head, 10.5, FontWeights.Bold, Ui.B(Ui.Ink));
                var box = new Rect(ridePos.X + 10, ridePos.Y - 34, Math.Round(ft.Width + 14), Math.Round(ft.Height + 8));
                dc.DrawRoundedRectangle(Brushes.White, Ui.P(Ui.Line, 1), box, 9, 9);
                dc.DrawText(ft, new Point(box.X + 7, box.Y + 4));
            }
        }

        // ------------------------------------------------ the little visitor
        // Once a day, at a time that follows from the date (the same on every screen), the visitor comes in at the
        // entrance, goes to the one she visits, kisses them on the cheek and goes out again.
        public string Visitor = "", VisitTo = "";
        int visitPhase;                 // 0 away, 1 walking in, 2 kiss, 3 walking out
        Point visitPos;
        double visitHeading, visitGait, visitT, visitAnim;
        List<Point> visitPath = new List<Point>();
        DateTime visitDone = DateTime.MinValue, visitForced = DateTime.MinValue;
        string visitSay;
        double visitSayT;
        public bool Visiting { get { return visitPhase != 0; } }
        public int VisitPhase { get { return visitPhase; } }

        // a quiet moment of the working day: not at lunch, coffee or the tree
        public int VisitMinute(DateTime day)
        {
            var rnd = new Random(day.Year * 372 + day.Month * 31 + day.Day + 4243);
            int pick = 14 * 60;
            for (int i = 0; i < 60; i++)
            {
                pick = 10 * 60 + rnd.Next(7 * 60 + 30);
                DateTime at = day.Date.AddMinutes(pick);
                bool clash = false;
                for (int k = -15; k <= 20 && !clash; k += 5) clash = Gather.At(at.AddMinutes(k), lunchFrom, lunchTo, true, true, true) != Gather.None;
                if (!clash) break;
            }
            return pick;
        }

        public void ForceVisit() { visitForced = DateTime.Now; }

        PersonSim VisitTarget()
        {
            string to = (VisitTo ?? "").Trim();
            return to.Length == 0 ? null : Sims.FirstOrDefault(x => string.Equals((x.Who.Name ?? "").Trim(), to, StringComparison.OrdinalIgnoreCase));
        }

        bool StepVisit(double dt, DateTime clock)
        {
            if (Map == null || !Map.Valid || (Visitor ?? "").Trim().Length == 0) { visitPhase = 0; return false; }
            PersonSim target = VisitTarget();
            if (target == null) { visitPhase = 0; return false; }
            if (visitSayT > 0) visitSayT -= dt;
            visitAnim += dt;
            if (visitPhase == 0)
            {
                bool forced = visitForced != DateTime.MinValue;
                double m = clock.TimeOfDay.TotalMinutes, at = VisitMinute(clock);
                if (!forced && (visitDone.Date == clock.Date || m < at || m > at + 3)) return false;
                visitForced = DateTime.MinValue;
                visitDone = clock;
                visitPos = Map.Outside;
                visitPath = Map.WayOut(target.RoomNow, Map.Outside);
                visitPath.Reverse();
                visitPath.RemoveAt(0);
                visitPhase = 1;
                Say("다솜이 왔다~", 2.4);
                return true;
            }
            if (visitPhase == 1)
            {
                // the last stretch: straight to them, wherever they are in the room
                if (visitPath.Count == 0)
                {
                    // beside them (above them on the screen), turned to their cheek
                    Point spot = new Point(target.Pos.X + 2, target.Pos.Y - 24 * Scale);
                    if (spot.Y < Map.Plan.Top + 10) spot = new Point(target.Pos.X + 2, target.Pos.Y + 24 * Scale);
                    Vector to = spot - visitPos;
                    if (to.Length < 3)
                    {
                        visitPhase = 2; visitT = 0;
                        Vector face = target.Pos - visitPos;
                        visitHeading = Math.Atan2(face.Y, face.X);
                        Say("쪽♥", 3);
                        target.SayNow("다솜아~♥", 3);
                        return true;
                    }
                    Walk(spot, dt);
                    return true;
                }
                if ((visitPath[0] - visitPos).Length < 2.5) { visitPath.RemoveAt(0); return true; }
                Walk(visitPath[0], dt);
                return true;
            }
            if (visitPhase == 2)
            {
                visitT += dt;
                if (visitT > 3.6)
                {
                    visitPhase = 3;
                    visitPath = Map.WayOut(target.RoomNow, Map.Outside);
                    Say("안녕~", 2);
                }
                return true;
            }
            // out again
            if (visitPath.Count == 0) { visitPhase = 0; return true; }
            if ((visitPath[0] - visitPos).Length < 2.5) { visitPath.RemoveAt(0); return true; }
            Walk(visitPath[0], dt);
            return true;
        }

        void Say(string text, double seconds) { visitSay = text; visitSayT = seconds; }

        void Walk(Point to, double dt)
        {
            Vector d = to - visitPos;
            double dist = d.Length, step = Math.Min(62 * dt, dist);       // a child hurries
            if (dist < 0.01) return;
            visitHeading = Math.Atan2(d.Y, d.X);
            visitPos = new Point(visitPos.X + d.X / dist * step, visitPos.Y + d.Y / dist * step);
            visitGait += step * 0.3;
        }

        // ------------------------------------------------ the little one at the igloo
        // While the igloo goes up she is there too, beside the one she visits (at lunch as well): in at ten, home at four.
        int kidPhase;           // 0 away, 1 coming in, 2 there, 3 going home
        Point kidPos;
        double kidHeading, kidGait, kidAnim, kidSayT;
        string kidSay;
        List<Point> kidPath = new List<Point>();
        long kidBucket = -1;
        public int KidPhase { get { return kidPhase; } }
        static readonly string[] KidLines = { "나도 할래!", "눈 뭉치 받아요~", "우와 크다!", "여기 구멍 났어요!", "내 방은 여기!", "눈사람도 만들래!", "차가워~ ㅋㅋ" };

        Point KidSpot(PersonSim target)
        {
            if (Lunch == null || target.Index >= Lunch.Seats.Count) return new Point(target.Pos.X + 22, target.Pos.Y);
            Point s = Lunch.Seats[target.Index];
            if (Lunch.InHall) return new Point(s.X + (s.X < Lunch.TreeCenter.X ? -24 : 24), s.Y + 6);
            double f = Lunch.Facing[target.Index];
            var p = new Point(s.X - 24 * Math.Sin(f), s.Y + 24 * Math.Cos(f));
            return new Point(Store.Clamp(p.X, Lunch.Bounds.Left + 6, Lunch.Bounds.Right - 6), Store.Clamp(p.Y, Lunch.Bounds.Top + 6, Lunch.Bounds.Bottom - 6));
        }

        // from the entrance to the room where they meet (without the entrance itself)
        List<Point> KidWayIn()
        {
            var way = new List<Point>();
            if (Lunch.InHall && Lunch.HallLane >= 0 && Lunch.HallLane < Map.LaneY.Count) way.Add(new Point(Map.OutsideX, Map.LaneY[Lunch.HallLane]));
            else if (Lunch.Room >= 0 && Lunch.Room < Map.Rooms.Count)
            {
                way = Map.WayOut(Lunch.Room, Map.Outside);
                way.Reverse();
                way.RemoveAt(0);
            }
            return way;
        }

        bool StepKid(double dt, DateTime clock, int kind)
        {
            PersonSim target = VisitTarget();
            if (Map == null || !Map.Valid || Lunch == null || target == null || (Visitor ?? "").Trim().Length == 0 || visitPhase != 0) { kidPhase = 0; return false; }
            double m = clock.TimeOfDay.TotalMinutes;
            bool hours = Gather.IglooTime(clock);
            bool want = kind == Gather.Igloo || (kidPhase != 0 && hours && kind != Gather.None);
            if (kidSayT > 0) kidSayT -= dt;
            kidAnim += dt;
            Point spot = KidSpot(target);
            if (kidPhase == 0)
            {
                if (!want) return false;
                if (!hours || m - Gather.IglooFrom < 3)
                {
                    // asked for now, or the morning has only just begun: in she comes
                    kidPos = Map.Outside;
                    kidPath = KidWayIn();
                    kidPhase = 1;
                    kidSay = "이글루 만들러 왔어요~"; kidSayT = 2.6;
                }
                else { kidPos = spot; kidPhase = 2; }           // started later in the day: she is already there
                return true;
            }
            if (kidPhase == 1)
            {
                if (kidPath.Count > 0)
                {
                    if ((kidPath[0] - kidPos).Length < 2.5) kidPath.RemoveAt(0); else KidWalk(kidPath[0], dt, 62);
                    return true;
                }
                if ((spot - kidPos).Length < 2.5) kidPhase = 2; else KidWalk(spot, dt, 62);
                return true;
            }
            if (kidPhase == 2)
            {
                if (!want)
                {
                    kidPhase = 3;
                    kidPath = KidWayIn();
                    kidPath.Reverse();
                    kidPath.Add(Map.Outside);
                    kidSay = "내일 또 올게요~"; kidSayT = 2.4;
                    return true;
                }
                if ((spot - kidPos).Length > 2.5) { KidWalk(spot, dt, 50); return true; }
                Point look = kind == Gather.Igloo ? Lunch.TreeCenter : target.Pos;
                kidHeading = Math.Atan2(look.Y - kidPos.Y, look.X - kidPos.X);
                // a word now and then, by the clock (the same on every screen)
                long b = (long)Math.Floor(clock.TimeOfDay.TotalSeconds / 9);
                if (kind == Gather.Igloo && b != kidBucket)
                {
                    kidBucket = b;
                    uint h = PersonSim.Hash(b * 7 + 3);
                    if (h % 4 == 0) { kidSay = KidLines[(h >> 4) % (uint)KidLines.Length]; kidSayT = 2.6; }
                }
                return kidSayT > 0;
            }
            // home again
            if (kidPath.Count == 0) { kidPhase = 0; return true; }
            if ((kidPath[0] - kidPos).Length < 2.5) kidPath.RemoveAt(0); else KidWalk(kidPath[0], dt, 62);
            return true;
        }

        void KidWalk(Point to, double dt, double speed)
        {
            Vector d = to - kidPos;
            double dist = d.Length, step = Math.Min(speed * dt, dist);
            if (dist < 0.01) return;
            kidHeading = Math.Atan2(d.Y, d.X);
            kidPos = new Point(kidPos.X + d.X / dist * step, kidPos.Y + d.Y / dist * step);
            kidGait += step * 0.3;
        }

        void DrawKid(DrawingContext dc)
        {
            PersonSim target = VisitTarget();
            if (kidPhase == 0 || visitPhase != 0 || target == null) return;
            var kid = new Person { Name = Visitor, Hair = "bob", Outfit = "shirt", Color = "분홍" };
            int pose = kidPhase != 2 ? 0 : tableKind == Gather.Igloo && tableShow > 0.5 ? 10 : 2;
            if (kidPhase == 2 && (KidSpot(target) - kidPos).Length > 2.5) pose = 0;
            PersonArt.Draw(dc, kidPos, kidHeading, kid, pose, kidGait, kidAnim, Scale * 0.72, kidSayT > 0 ? kidSay : null, "", false, false, ActualWidth - kidPos.X);
        }

        static readonly Brush HeartRed = Ui.B(Ui.C(0xF0506E));
        static void Heart(DrawingContext dc, Point c, double r)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext ctx = g.Open())
            {
                ctx.BeginFigure(new Point(c.X, c.Y + r), true, true);
                ctx.BezierTo(new Point(c.X - r * 1.6, c.Y - r * 0.2), new Point(c.X - r * 0.8, c.Y - r * 1.5), new Point(c.X, c.Y - r * 0.5), true, true);
                ctx.BezierTo(new Point(c.X + r * 0.8, c.Y - r * 1.5), new Point(c.X + r * 1.6, c.Y - r * 0.2), new Point(c.X, c.Y + r), true, true);
            }
            g.Freeze();
            dc.DrawGeometry(HeartRed, null, g);
        }

        void DrawVisit(DrawingContext dc)
        {
            if (visitPhase == 0) return;
            var kid = new Person { Name = Visitor, Hair = "bob", Outfit = "shirt", Color = "분홍" };
            PersonArt.Draw(dc, visitPos, visitHeading, kid, visitPhase == 2 ? 2 : 0, visitGait, visitAnim, Scale * 0.72, visitSayT > 0 ? visitSay : null, "", visitPhase == 2, false, ActualWidth - visitPos.X);
            if (visitPhase == 2)
            {
                // hearts float up from the kiss
                for (int i = 0; i < 3; i++)
                {
                    double t = (visitT * 0.8 + i / 3.0) % 1;
                    Heart(dc, new Point(visitPos.X + 6 * Math.Cos(visitHeading) + 5 * Math.Sin(visitT * 3 + i * 2), visitPos.Y - 12 - 30 * t), 4 + 2 * (1 - t));
                }
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (Map == null || !Map.Valid) return;
            foreach (PersonSim s in Sims) s.Settle(Map);
            foreach (PersonSim s in Sims) DrawDesk(dc, s.Desk(Map), s.Index);
            if (Lunch != null) Lunch.Draw(dc, tableShow, steam, tableKind);
            var bubbles = new List<PersonArt.Bubble>();
            PersonArt.Collect = bubbles;
            DrawRide(dc);
            foreach (PersonSim s in Sims.Where(x => !x.Gone).OrderBy(x => x.Pos.Y))
            {
                string note = null;
                if (s.SayT <= 0 && s.Who.Name != null) Notes.TryGetValue(s.Who.Name.Trim(), out note);
                PersonArt.Draw(dc, s.Pos, s.Heading, s.Who, s.Pose, s.Gait, s.Anim + s.Index * 1.3, Scale, s.SayT > 0 ? s.Say : note,
                    s.Pose == 8 && s.Index % 3 == 1 ? "type" : s.Doing, s.Pose >= 6 && s.Heading > 0, note != null, ActualWidth - s.Pos.X);        // at the study group every third place has a laptop
            }
            DrawVisit(dc);
            DrawKid(dc);
            PersonArt.Collect = null;
            PersonArt.DrawBubbles(dc, bubbles, ActualWidth);
        }

        static readonly Brush DeskTop = Ui.B(Ui.C(0xE9D3B4)), DeskShade = Ui.B(Color.FromArgb(30, 60, 40, 20)), Screen = Ui.B(Ui.C(0x3A3F4B)), ScreenGlow = Ui.B(Ui.C(0x9CC3E6)),
            Keys = Ui.B(Ui.C(0xF7F5F2)), Mug = Ui.B(Ui.C(0xFFFFFF)), Paper = Ui.B(Ui.C(0xFFFDF6));
        static readonly Pen DeskEdge = Ui.P(Ui.C(0xC4A57E), 1), KeyEdge = Ui.P(Ui.C(0xBDB5A8), 0.6), MugEdge = Ui.P(Ui.C(0xA99F92), 0.7);

        // a desk in front of the chair (the person faces right, to +x): monitor at the far edge, keyboard, a mug or papers
        static void DrawDesk(DrawingContext dc, Point seat, int index)
        {
            var top = new Rect(seat.X + 11, seat.Y - 19, 22, 38);
            dc.DrawRoundedRectangle(DeskShade, null, new Rect(top.X + 1.5, top.Y + 2.5, top.Width, top.Height), 3, 3);
            dc.DrawRoundedRectangle(DeskTop, DeskEdge, top, 3, 3);
            dc.DrawRoundedRectangle(Screen, null, new Rect(top.Right - 6.5, seat.Y - 12, 4, 24), 1.5, 1.5);
            dc.DrawRectangle(ScreenGlow, null, new Rect(top.Right - 6.5, seat.Y - 10.5, 1.3, 21));
            dc.DrawRoundedRectangle(Keys, KeyEdge, new Rect(top.X + 5, seat.Y - 7, 5.5, 14), 1.2, 1.2);
            if (index % 2 == 0) { dc.DrawEllipse(Mug, MugEdge, new Point(top.X + 9, top.Bottom - 6), 2.8, 2.8); dc.DrawEllipse(Ui.B(Ui.C(0x7A5236)), null, new Point(top.X + 9, top.Bottom - 6), 1.7, 1.7); }
            else dc.DrawRectangle(Paper, MugEdge, new Rect(top.X + 5, top.Y + 3, 9, 7));
        }

        // the notes left on people, by name (set by the window)
        public Dictionary<string, string> Notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // whoever is drawn at that point (in this layer's coordinates), or null
        public PersonSim At(Point p)
        {
            PersonSim best = null;
            double near = 15 * Scale;
            foreach (PersonSim s in Sims)
            {
                double d = (s.Pos - p).Length;
                if (d < near) { near = d; best = s; }
            }
            return best;
        }
    }

    // ------------------------------------------------------------------ coworker dialog
    class PersonDialog : Window
    {
        static readonly string[] HairKeys = { "short", "bob", "perm", "long" }, HairLabels = { "짧은 머리", "단발머리", "파마 단발머리", "긴 머리" };
        static readonly string[] OutfitKeys = { "shirt", "vest", "padding", "jacket", "hoodie" }, OutfitLabels = { "셔츠", "패딩 조끼", "패딩 점퍼", "재킷", "후드" };
        static readonly string[] ItemKeys = { "", "lunchbag", "coffee" }, ItemLabels = { "없음", "큰 도시락 가방", "커피" };
        static readonly string[] HabitKeys = { "desk", "wander" }, HabitLabels = { "자리에서 일하다 가끔 돌아다님", "계속 돌아다님" };
        static readonly string[] BreakKeys = { "none", "coffee", "smoke", "walk", "cat", "cat,coffee" };
        static readonly string[] BreakLabels = { "따로 쉬지 않음", "자리에서 커피 마시기", "밖에 나가 담배 피우기", "밖에 나가 바람 쐬기", "고양이 쓰다듬기", "고양이 쓰다듬기 ↔ 커피 (번갈아)" };
        readonly List<string> restKeys = new List<string>(BreakKeys);

        readonly TextBox name, every, length;
        readonly ComboBox room, hair, outfit, color, item, habit, rest;
        readonly CheckBox glasses;

        static ComboBox Pick(IEnumerable<string> labels, int selected)
        {
            var cb = new ComboBox { Height = 26, VerticalContentAlignment = VerticalAlignment.Center };
            foreach (string l in labels) cb.Items.Add(l);
            cb.SelectedIndex = Math.Max(0, Math.Min(selected, cb.Items.Count - 1));
            return cb;
        }
        static TextBox Box(string text)
        {
            return new TextBox { Text = text, Padding = new Thickness(6, 4, 6, 4), BorderBrush = Ui.B(Ui.Line), Foreground = Ui.B(Ui.Ink) };
        }
        static string Num(double v) { return Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture); }

        public PersonDialog(Window owner, Person p, IList<string> rooms, bool isNew)
        {
            Title = isNew ? "동료 추가" : "동료 수정";
            if (owner != null && owner.IsVisible) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.Height;
            Width = 440;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Ui.B(Ui.Paper);
            FontFamily = Ui.Body;
            FontSize = 12.5;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            var sp = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
            Action<string, FrameworkElement> row = delegate(string label, FrameworkElement control)
            {
                var dp = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
                var tb = new TextBlock { Text = label, Width = 104, Foreground = Ui.B(Ui.Sub), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(tb, Dock.Left);
                dp.Children.Add(tb);
                dp.Children.Add(control);
                sp.Children.Add(dp);
            };

            name = Box(isNew ? "" : p.Name);
            row("이름", name);
            var roomLabels = new List<string> { "(자동)" };
            roomLabels.AddRange(rooms);
            int ri = 0;
            for (int i = 0; i < rooms.Count; i++) if (string.Equals(rooms[i], (p.Room ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ri = i + 1;
            room = Pick(roomLabels, ri);
            row("자리가 있는 방", room);
            hair = Pick(HairLabels, Array.IndexOf(HairKeys, p.Hair));
            row("머리", hair);
            glasses = new CheckBox { Content = "안경을 써요", IsChecked = p.Glasses, VerticalAlignment = VerticalAlignment.Center, Foreground = Ui.B(Ui.Ink) };
            row("안경", glasses);
            outfit = Pick(OutfitLabels, Array.IndexOf(OutfitKeys, p.Outfit));
            row("옷", outfit);
            var colorLabels = new List<string> { "(옷에 맞춰서)" };
            colorLabels.AddRange(PersonArt.ColorNames);
            int ci = Array.IndexOf(PersonArt.ColorNames, (p.Color ?? "").Trim()) + 1;
            if (ci == 0 && !string.IsNullOrEmpty(p.Color)) { colorLabels.Add(p.Color.Trim()); ci = colorLabels.Count - 1; }
            color = Pick(colorLabels, ci);
            row("옷 색", color);
            item = Pick(ItemLabels, Array.IndexOf(ItemKeys, p.Item ?? ""));
            row("손에 든 것", item);
            habit = Pick(HabitLabels, Array.IndexOf(HabitKeys, p.Habit));
            row("평소에는", habit);
            var restLabels = new List<string>(BreakLabels);
            List<string> kinds = PersonSim.Kinds(p);
            string restKey = kinds.Count == 0 ? "none" : string.Join(",", kinds);
            if (!restKeys.Contains(restKey)) { restKeys.Add(restKey); restLabels.Add(restKey + " (번갈아)"); }
            rest = Pick(restLabels, restKeys.IndexOf(restKey));
            row("쉬는 시간", rest);
            every = Box(Num(p.BreakEvery));
            length = Box(Num(p.BreakFor));
            every.Width = 52;
            length.Width = 52;
            var times = new StackPanel { Orientation = Orientation.Horizontal };
            times.Children.Add(every);
            times.Children.Add(new TextBlock { Text = "분마다 한 번,", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 10, 0), Foreground = Ui.B(Ui.Ink) });
            times.Children.Add(length);
            times.Children.Add(new TextBlock { Text = "분 동안", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), Foreground = Ui.B(Ui.Ink) });
            row("얼마나 자주", times);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var cancel = new Button { Content = "취소", IsCancel = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Margin = new Thickness(0, 0, 8, 0) };
            var ok = new Button { Content = "확인", IsDefault = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Background = Ui.B(Ui.Ink), Foreground = Brushes.White };
            ok.Click += delegate
            {
                if (name.Text.Trim().Length == 0) { name.Focus(); return; }
                p.Name = name.Text.Trim();
                p.Room = room.SelectedIndex <= 0 ? "" : rooms[room.SelectedIndex - 1];
                p.Hair = HairKeys[hair.SelectedIndex];
                p.Glasses = glasses.IsChecked == true;
                p.Outfit = OutfitKeys[outfit.SelectedIndex];
                p.Color = color.SelectedIndex <= 0 ? "" : (string)color.SelectedItem;
                p.Item = ItemKeys[item.SelectedIndex];
                p.Habit = HabitKeys[habit.SelectedIndex];
                p.Break = restKeys[rest.SelectedIndex];
                double v;
                if (double.TryParse(every.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) p.BreakEvery = Store.Clamp(v, 1, 1440);
                if (double.TryParse(length.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) p.BreakFor = Store.Clamp(v, 0.2, 600);
                DialogResult = true;
            };
            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            sp.Children.Add(btns);
            Content = sp;
            Loaded += delegate { name.Focus(); name.SelectAll(); };
        }
    }

    // ------------------------------------------------------------------ item tile
    class Tile : Border
    {
        public Item Item;
        public Room Room;
        Tone tone;
        bool pressed;
        Point down;

        public Tile(MainWindow win, Room room, Item item, Tone tone)
        {
            Item = item; Room = room; this.tone = tone;
            Height = 40;
            Margin = new Thickness(0, 0, 6, 6);
            CornerRadius = new CornerRadius(9);
            BorderThickness = new Thickness(1);
            Padding = new Thickness(9, 0, 8, 0);
            Cursor = Cursors.Hand;
            Hover(false);

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var icon = new FolderIcon { Tone = tone, Kind = PathInfo.Kind(item.Path), Width = 20, Height = 16, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
            g.Children.Add(icon);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(sp, 1);
            sp.Children.Add(new TextBlock { Text = item.Name, FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = Ui.B(Ui.Ink), TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(new TextBlock { Text = PathInfo.Hint(item.Path), FontSize = 10.5, Foreground = Ui.B(Ui.Sub), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) });
            g.Children.Add(sp);
            Child = g;
            ToolTip = item.Name + "\n" + item.Path;
            ToolTipService.SetInitialShowDelay(this, 700);

            MouseEnter += delegate { Hover(true); };
            MouseLeave += delegate { pressed = false; Hover(false); };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { pressed = true; down = e.GetPosition(null); };
            MouseLeftButtonUp += delegate { if (pressed) { pressed = false; win.Open(Item); } };
            MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
                Point p = e.GetPosition(null);
                if (Math.Abs(p.X - down.X) < 5 && Math.Abs(p.Y - down.Y) < 5) return;
                pressed = false;
                MainWindow.DragTile = this;
                try { DragDrop.DoDragDrop(this, new DataObject(MainWindow.DragFormat, "tile"), DragDropEffects.Move); }
                finally { MainWindow.DragTile = null; }
            };
        }

        void Hover(bool on)
        {
            Background = Ui.B(on ? Colors.White : Ui.A(Colors.White, 226));
            BorderBrush = Ui.B(on ? tone.Accent : Ui.A(tone.Accent, 80));
            RenderTransform = on ? new TranslateTransform(0, -1) : null;
        }
    }

    // ------------------------------------------------------------------ room
    class RoomView : Grid
    {
        public Room Room;
        public Row Row;
        public RoomChrome Chrome;
        public List<Tile> TileList = new List<Tile>();
        public Border NameLabel;            // the room's name: a click on it starts the renaming
        public TextBox NameEditor;          // the box the new name is typed in, while that is going on
        public const int NameMax = 40;
        readonly MainWindow main;
        readonly Tone look;
        Grid headGrid;
        Run nameRun;
        WrapPanel wrap;
        ScrollViewer scroll;
        Button addBtn;
        double nameNeed = MinTile;
        const double MinTile = 178, Pitch = 46;

        public RoomView(MainWindow win, Row row, Room room, int number, RoomChrome chrome)
        {
            Row = row; Room = room; Chrome = chrome;
            main = win;
            Tone tone = Tone.Of(room.Color);
            look = tone;
            chrome.Tone = tone;
            chrome.Decor = room.Decor;
            Children.Add(chrome);

            var dock = new DockPanel { Margin = new Thickness(chrome.TL + 10, chrome.TT + 8, chrome.TR + 4, chrome.TB + 6) };

            var head = new Grid { Height = 26, Margin = new Thickness(0, 0, 6, 6) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var badge = new Border
            {
                CornerRadius = new CornerRadius(6), Background = Ui.B(tone.Accent), Padding = new Thickness(6, 2, 6, 2), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = number.ToString(), Foreground = Brushes.White, FontSize = 10.5, FontWeight = FontWeights.Bold, FontFamily = Ui.Head }
            };
            head.Children.Add(badge);
            // the name: a click on it turns it into a box to type the new name in
            var name = new TextBlock { FontFamily = Ui.Head, FontSize = 14.5, FontWeight = FontWeights.ExtraBold, Foreground = Ui.B(Ui.Ink), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            nameRun = new Run(room.Name);
            name.Inlines.Add(nameRun);
            name.Inlines.Add(new Run("  " + room.Items.Count) { FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Ui.B(tone.Deep) });
            NameLabel = new Border
            {
                Child = name, CornerRadius = new CornerRadius(6), Background = Brushes.Transparent, Padding = new Thickness(5, 1, 5, 2), Margin = new Thickness(3, 0, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, ToolTip = "누르면 방 이름을 바꿀 수 있어요"
            };
            Brush hover = Ui.B(Ui.A(tone.Accent, 50));
            bool armed = false;
            NameLabel.MouseEnter += delegate { NameLabel.Background = hover; };
            NameLabel.MouseLeave += delegate { NameLabel.Background = Brushes.Transparent; armed = false; };
            NameLabel.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { armed = true; e.Handled = true; };
            NameLabel.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                if (!armed) return;
                armed = false;
                e.Handled = true;
                BeginRename();
            };
            Grid.SetColumn(NameLabel, 1);
            head.Children.Add(NameLabel);
            headGrid = head;
            addBtn = new Button { Content = "\uE710", Style = (Style)Application.Current.FindResource("IconBtn"), Width = 24, Height = 24, FontSize = 10.5, ToolTip = "폴더 추가", Opacity = 0 };
            addBtn.Click += delegate { win.AddItemDialog(room); };
            Grid.SetColumn(addBtn, 2);
            head.Children.Add(addBtn);
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);

            var body = new Grid();
            wrap = new WrapPanel();
            scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = wrap, Focusable = false };
            scroll.SizeChanged += delegate { Reflow(); };
            body.Children.Add(scroll);
            if (room.Items.Count == 0)
            {
                body.Children.Add(new TextBlock
                {
                    Text = "폴더를 여기로\n끌어다 놓으세요", TextAlignment = TextAlignment.Center, FontSize = 11.5, Foreground = Ui.B(Ui.A(tone.Deep, 150)),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, Margin = new Thickness(0, 0, 6, 20)
                });
            }
            dock.Children.Add(body);
            double maxName = 0;
            foreach (Item it in room.Items)
            {
                var t = new Tile(win, room, it, tone);
                TileList.Add(t);
                wrap.Children.Add(t);
                maxName = Math.Max(maxName, Ui.Text(it.Name, Ui.Body, 12.5, FontWeights.Bold, Brushes.Black).Width);
            }
            nameNeed = Store.Clamp(maxName + 58, MinTile, 300);
            Children.Add(dock);

            AllowDrop = true;
            MouseEnter += delegate { addBtn.Opacity = 1; };
            MouseLeave += delegate { addBtn.Opacity = 0; };
            DragEnter += OnDragOver;
            DragOver += OnDragOver;
            DragLeave += delegate(object s, DragEventArgs e)
            {
                Point p = e.GetPosition(this);
                if (p.X <= 0 || p.Y <= 0 || p.X >= ActualWidth || p.Y >= ActualHeight) SetHot(false);
            };
            Drop += delegate(object s, DragEventArgs e) { SetHot(false); win.HandleDrop(this, e); e.Handled = true; };
            MouseRightButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                Tile t = MainWindow.FindTile(e.OriginalSource);
                if (t != null) win.ShowItemMenu(this, t); else win.ShowRoomMenu(this);
                e.Handled = true;
            };
        }

        // The name becomes a box to type in. Enter, or a click somewhere else, keeps what was typed; Esc leaves the name alone.
        public void BeginRename()
        {
            if (NameEditor != null) return;
            var box = new TextBox
            {
                Text = Room.Name, MaxLength = NameMax, FontFamily = Ui.Head, FontSize = 14, FontWeight = FontWeights.ExtraBold, Foreground = Ui.B(Ui.Ink), Background = Brushes.White,
                BorderBrush = Ui.B(look.Accent), BorderThickness = new Thickness(1.5), Padding = new Thickness(4, 0, 4, 0), Margin = new Thickness(3, 0, 6, 0), MinWidth = 90,
                VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center
            };
            // (each only for the box that is up now: one that was closed gives up the keyboard a moment later)
            box.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (NameEditor != box) return;
                if (e.Key == Key.Enter) { EndRename(true); e.Handled = true; }
                else if (e.Key == Key.Escape) { EndRename(false); e.Handled = true; }
            };
            box.LostKeyboardFocus += delegate(object s, KeyboardFocusChangedEventArgs e)
            {
                if (NameEditor != box) return;
                if (e.NewFocus is ContextMenu || e.NewFocus is MenuItem) return;       // the box's own menu (paste): the keyboard comes back
                EndRename(true);
            };
            Grid.SetColumn(box, 1);
            NameEditor = box;
            NameLabel.Visibility = Visibility.Collapsed;
            headGrid.Children.Add(box);
            box.Focus();
            box.SelectAll();
            main.SetStatus("방 이름을 적고 Enter  ·  Esc는 취소");
        }

        // returns true when the room has a new name now
        public bool EndRename(bool keep)
        {
            TextBox box = NameEditor;
            if (box == null) return false;
            NameEditor = null;      // before anything else: taking the box away costs it the keyboard, which would end the renaming a second time
            string typed = box.Text;
            headGrid.Children.Remove(box);
            NameLabel.Background = Brushes.Transparent;
            NameLabel.Visibility = Visibility.Visible;
            if (!keep || !main.NameRoom(Room, typed)) return false;
            nameRun.Text = Room.Name;
            return true;
        }

        // how far down the folders reach, in this view's coordinates
        public double TilesBottom
        {
            get
            {
                double top = Chrome.TT + 8 + 32;
                int n = Room.Items.Count;
                if (n == 0 || scroll.ActualWidth <= 0) return top;
                double vw = Math.Max(80, scroll.ActualWidth - 10), iw = wrap.ItemWidth;
                int cols = double.IsNaN(iw) || iw <= 0 ? 1 : Math.Max(1, (int)Math.Round(vw / iw));
                return Math.Min(ActualHeight - Chrome.TB, top + (n + cols - 1) / cols * Pitch);
            }
        }

        // Columns: wide enough to show whole names, unless that would force scrolling.
        void Reflow()
        {
            double vw = Math.Max(80, scroll.ActualWidth - 10), vh = scroll.ActualHeight;
            int n = Room.Items.Count;
            int maxCols = Math.Max(1, (int)(vw / MinTile));
            int cols = Math.Max(1, (int)(vw / nameNeed));
            int cap = Math.Max(1, (int)((vh + 6) / Pitch));
            int needCols = (int)Math.Ceiling(n / (double)cap);
            if (needCols > cols) cols = Math.Min(needCols, maxCols);
            double iw = Math.Floor(vw / cols);
            wrap.ItemWidth = iw;

            // hide the furniture when tiles reach its corner
            bool clear = true;
            double left = Chrome.TL + 10, top = Chrome.TT + 8 + 32;
            double dl = ActualWidth - Chrome.TR - 80, dt = ActualHeight - Chrome.TB - 62;
            for (int c = 0; c < cols && clear; c++)
            {
                int rows = n > c ? (n - c + cols - 1) / cols : 0;
                if (rows == 0) continue;
                if (left + (c + 1) * iw - 6 > dl && top + rows * Pitch - 6 > dt) clear = false;
            }
            if (Chrome.DecorClear != clear) { Chrome.DecorClear = clear; Chrome.InvalidateVisual(); }
        }

        void SetHot(bool on)
        {
            if (Chrome.DropHot == on) return;
            Chrome.DropHot = on;
            Chrome.InvalidateVisual();
        }

        void OnDragOver(object s, DragEventArgs e)
        {
            bool tile = MainWindow.DragTile != null && e.Data.GetDataPresent(MainWindow.DragFormat);
            bool ext = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText);
            if (tile) e.Effects = DragDropEffects.Move;
            else if (ext) e.Effects = (e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : DragDropEffects.Copy;
            else e.Effects = DragDropEffects.None;
            SetHot(tile || ext);
            e.Handled = true;
        }
    }

    // ------------------------------------------------------------------ small input dialog
    class FormDialog : Window
    {
        List<TextBox> boxes = new List<TextBox>();

        FormDialog(Window owner, string title, string[] labels, string[] values, int browseIndex)
        {
            Title = title;
            if (owner != null && owner.IsVisible) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.Height;
            Width = 460;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Ui.B(Ui.Paper);
            FontFamily = Ui.Body;
            FontSize = 12.5;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            var sp = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
            for (int i = 0; i < labels.Length; i++)
            {
                sp.Children.Add(new TextBlock { Text = labels[i], Foreground = Ui.B(Ui.Sub), FontSize = 11.5, Margin = new Thickness(2, i == 0 ? 0 : 10, 0, 4) });
                var tb = new TextBox { Text = values[i] ?? "", Padding = new Thickness(6, 5, 6, 5), BorderBrush = Ui.B(Ui.Line), Foreground = Ui.B(Ui.Ink) };
                boxes.Add(tb);
                if (i == browseIndex)
                {
                    var dp = new DockPanel();
                    var br = new Button { Content = "찾아보기…", Style = (Style)Application.Current.FindResource("DlgBtn"), Margin = new Thickness(8, 0, 0, 0) };
                    TextBox pathBox = tb;
                    br.Click += delegate
                    {
                        using (var fb = new System.Windows.Forms.FolderBrowserDialog())
                        {
                            fb.Description = "방에 넣을 폴더를 고르세요";
                            if (fb.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                            pathBox.Text = fb.SelectedPath;
                            if (boxes[0] != pathBox && boxes[0].Text.Trim().Length == 0) boxes[0].Text = PathInfo.DefaultName(fb.SelectedPath);
                        }
                    };
                    DockPanel.SetDock(br, Dock.Right);
                    dp.Children.Add(br);
                    dp.Children.Add(tb);
                    sp.Children.Add(dp);
                }
                else sp.Children.Add(tb);
            }
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            var cancel = new Button { Content = "취소", IsCancel = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Margin = new Thickness(0, 0, 8, 0) };
            var ok = new Button { Content = "확인", IsDefault = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Background = Ui.B(Ui.Ink), Foreground = Brushes.White };
            ok.Click += delegate { DialogResult = true; };
            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            sp.Children.Add(btns);
            Content = sp;
            Loaded += delegate { boxes[0].Focus(); boxes[0].SelectAll(); };
        }

        public static FormDialog Create(Window owner, string title, string[] labels, string[] values, int browseIndex)
        {
            return new FormDialog(owner, title, labels, values, browseIndex);
        }

        public static string[] Ask(Window owner, string title, string[] labels, string[] values, int browseIndex)
        {
            var d = new FormDialog(owner, title, labels, values, browseIndex);
            if (d.ShowDialog() != true) return null;
            return d.boxes.Select(b => b.Text.Trim()).ToArray();
        }
    }

    // ------------------------------------------------------------------ updates from GitHub releases
    // Every push to the repository builds a release; the launcher reads that release's version.txt and,
    // when the user says yes, swaps its own exe for the new one.
    static class Updater
    {
        public const string Repo = "haemasue-alt/HaemaPlan";
        public const string Site = "https://github.com/" + Repo;

        public class Info { public Version Version; public string Tag = "", Sha256 = "", Notes = ""; public bool FromShare; }

        // the team's server folder for updates (HaemaPlan.exe + version.txt), used besides GitHub
        public static string Share = "";

        public static string ExePath { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }

        public static Version Current
        {
            get
            {
                Version v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build), 0);
            }
        }
        // builds made without a version number (0.x) never look for updates on their own
        public static bool IsDev { get { return Current.Major == 0; } }
        public static string Text(Version v) { return v.Major + "." + v.Minor + "." + v.Build; }

        static System.Net.WebClient Client()
        {
            try { System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072; } catch { }   // TLS 1.2
            var wc = new System.Net.WebClient();
            wc.Encoding = Encoding.UTF8;
            wc.Headers[System.Net.HttpRequestHeader.UserAgent] = "HaemaPlan-updater";
            wc.Headers[System.Net.HttpRequestHeader.CacheControl] = "no-cache";
            return wc;
        }

        // version.txt: line 1 the version (1.0.12), line 2 the SHA-256 of HaemaPlan.exe, line 3 a short note
        public static Info Parse(string text)
        {
            string[] lines = (text ?? "").Replace("\r", "").TrimStart('\uFEFF').Split('\n');
            string first = lines[0].Trim().TrimStart('v', 'V');
            string[] parts = first.Split('.');
            if (parts.Length < 2 || parts.Length > 3) return null;
            var n = new int[3];
            for (int i = 0; i < parts.Length; i++)
                if (parts[i].Length == 0 || parts[i].Length > 5 || !parts[i].All(char.IsDigit) || !int.TryParse(parts[i], out n[i])) return null;
            var info = new Info { Version = new Version(n[0], n[1], n[2], 0), Tag = "v" + first };
            if (lines.Length > 1) info.Sha256 = lines[1].Trim().ToLowerInvariant();
            if (lines.Length > 2) info.Notes = lines[2].Trim();
            if (info.Notes.Length > 60) info.Notes = info.Notes.Substring(0, 60) + "…";
            return info;
        }

        // the newer of GitHub's latest release and the team's server folder; an error only when neither answers
        public static Info Check()
        {
            Info web = null, share = null;
            Exception failed = null;
            try
            {
                using (System.Net.WebClient wc = Client())
                    web = Parse(wc.DownloadString(Site + "/releases/latest/download/version.txt"));
            }
            catch (Exception ex) { failed = ex; }
            try { share = FromShare(); }
            catch (Exception ex) { if (failed == null) failed = ex; }
            if (web == null && share == null && failed != null) throw failed;
            if (share != null && (web == null || share.Version > web.Version)) return share;
            return web;
        }

        public static Info FromShare()
        {
            if (string.IsNullOrWhiteSpace(Share)) return null;
            string v = IOPath.Combine(Share, "version.txt");
            if (!File.Exists(v) || !File.Exists(IOPath.Combine(Share, "HaemaPlan.exe"))) return null;
            Info info = Parse(File.ReadAllText(v, Encoding.UTF8));
            if (info != null) info.FromShare = true;
            return info;
        }

        public static void Apply(Info info)
        {
            string exe = ExePath, fresh = exe + ".new";
            if (File.Exists(fresh)) File.Delete(fresh);
            if (info.FromShare) File.Copy(IOPath.Combine(Share, "HaemaPlan.exe"), fresh, true);
            else
                using (System.Net.WebClient wc = Client())
                    wc.DownloadFile(Site + "/releases/download/" + info.Tag + "/HaemaPlan.exe", fresh);
            Swap(exe, fresh, info.Sha256);
        }

        // A launcher newer than the copy in the server folder puts itself there, so those who cannot reach GitHub
        // (a private repository) still get it. Exe first, version.txt last: a reader never sees a version without its file.
        public static bool Seed(string note)
        {
            if (string.IsNullOrWhiteSpace(Share) || IsDev || !Directory.Exists(Share)) return false;
            Info there = null;
            try { there = FromShare(); } catch { }
            if (there != null && there.Version >= Current) return false;
            string exe = IOPath.Combine(Share, "HaemaPlan.exe"), temp = exe + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp";
            File.Copy(ExePath, temp, true);
            string hash = Hash(temp);
            if (File.Exists(exe)) File.Delete(exe);
            File.Move(temp, exe);
            File.WriteAllText(IOPath.Combine(Share, "version.txt"), Text(Current) + "\n" + hash + "\n" + (note ?? "") + "\n", new UTF8Encoding(false));
            return true;
        }

        public static string Hash(string path)
        {
            using (var sha = new System.Security.Cryptography.SHA256CryptoServiceProvider())
            using (FileStream fs = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
        }

        // Checks the downloaded file, then puts it where the exe is. A running exe cannot be overwritten,
        // but it can be renamed: the old one becomes .old and is deleted on the next start.
        public static void Swap(string exe, string fresh, string sha256)
        {
            string old = exe + ".old";
            try
            {
                var fi = new FileInfo(fresh);
                if (!fi.Exists || fi.Length < 20000) throw new Exception("내려받은 파일이 올바르지 않아요");
                using (FileStream fs = File.OpenRead(fresh))
                    if (fs.ReadByte() != 0x4D || fs.ReadByte() != 0x5A) throw new Exception("내려받은 파일이 실행 파일이 아니에요");
                if (string.IsNullOrEmpty(sha256) || Hash(fresh) != sha256.Trim().ToLowerInvariant()) throw new Exception("내려받은 파일이 올린 파일과 달라요");
            }
            catch
            {
                try { File.Delete(fresh); } catch { }
                throw;
            }
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(fresh, exe); }
            catch
            {
                File.Move(old, exe);
                throw;
            }
        }

        public static void CleanOld()
        {
            foreach (string ext in new[] { ".old", ".new" })
                try { if (File.Exists(ExePath + ext)) File.Delete(ExePath + ext); } catch { }
        }
    }

    // ------------------------------------------------------------------ split-a-room dialog
    class SplitDialog : Window
    {
        public List<string> Names = new List<string>();
        public int[] Assign = new int[0];
        readonly TextBox namesBox;
        readonly TextBlock note;
        readonly Button ok;
        readonly List<ComboBox> picks = new List<ComboBox>();

        public static List<string> ParseNames(string text)
        {
            var list = new List<string>();
            foreach (string part in (text ?? "").Split(new[] { '/', ',', '|', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string n = part.Trim();
                if (n.Length > 0 && !list.Contains(n) && list.Count < 8) list.Add(n);
            }
            return list;
        }

        public SplitDialog(Window owner, Room room)
        {
            Title = "방 나누기";
            if (owner != null && owner.IsVisible) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.Height;
            Width = 480;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Ui.B(Ui.Paper);
            FontFamily = Ui.Body;
            FontSize = 12.5;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            var sp = new StackPanel { Margin = new Thickness(18, 14, 18, 16) };
            sp.Children.Add(new TextBlock { Text = "나눌 칸 이름  ·  / 또는 , 로 구분해서 적어 주세요", Foreground = Ui.B(Ui.Sub), FontSize = 11.5, Margin = new Thickness(2, 0, 0, 4) });
            namesBox = new TextBox { Text = room.Name + " 1 / " + room.Name + " 2", Padding = new Thickness(6, 5, 6, 5), BorderBrush = Ui.B(Ui.Line), Foreground = Ui.B(Ui.Ink) };
            sp.Children.Add(namesBox);
            note = new TextBlock { FontSize = 11.5, Margin = new Thickness(2, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(note);
            if (room.Items.Count > 0)
            {
                sp.Children.Add(new TextBlock { Text = "폴더를 어느 칸에 둘지 골라 주세요  ·  나중에 끌어서 옮겨도 돼요", Foreground = Ui.B(Ui.Sub), FontSize = 11.5, Margin = new Thickness(2, 14, 0, 6) });
                var list = new StackPanel();
                foreach (Item it in room.Items)
                {
                    var line = new DockPanel { Margin = new Thickness(0, 0, 6, 4) };
                    var cb = new ComboBox { Width = 150, Height = 26, VerticalContentAlignment = VerticalAlignment.Center };
                    DockPanel.SetDock(cb, Dock.Right);
                    line.Children.Add(cb);
                    line.Children.Add(new TextBlock { Text = it.Name, ToolTip = it.Path, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 0, 10, 0), Foreground = Ui.B(Ui.Ink) });
                    picks.Add(cb);
                    list.Children.Add(line);
                }
                sp.Children.Add(new ScrollViewer { Content = list, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            }
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            var cancel = new Button { Content = "취소", IsCancel = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Margin = new Thickness(0, 0, 8, 0) };
            ok = new Button { Content = "나누기", IsDefault = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Background = Ui.B(Ui.Ink), Foreground = Brushes.White };
            ok.Click += delegate
            {
                Names = ParseNames(namesBox.Text);
                if (Names.Count < 2) return;
                Assign = picks.Select(p => Math.Max(0, p.SelectedIndex)).ToArray();
                DialogResult = true;
            };
            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            sp.Children.Add(btns);
            Content = sp;
            namesBox.TextChanged += delegate { Sync(); };
            Sync();
            Loaded += delegate { namesBox.Focus(); namesBox.SelectAll(); };
        }

        // keeps the per-folder choices in step with the names typed so far
        void Sync()
        {
            List<string> names = ParseNames(namesBox.Text);
            foreach (ComboBox cb in picks)
            {
                int sel = cb.SelectedIndex;
                cb.Items.Clear();
                foreach (string n in names) cb.Items.Add(n);
                cb.SelectedIndex = names.Count == 0 ? -1 : Math.Max(0, Math.Min(sel, names.Count - 1));
            }
            ok.IsEnabled = names.Count >= 2;
            ok.Opacity = ok.IsEnabled ? 1 : 0.45;
            note.Foreground = Ui.B(names.Count >= 2 ? Ui.Sub : Ui.C(0xD0552F));
            note.Text = names.Count >= 2 ? names.Count + "칸으로 나눠요  →  " + string.Join("  |  ", names) : "이름을 두 개 이상 적어 주세요";
        }
    }

    // ------------------------------------------------------------------ checklist
    // The list down the right-hand side of the window: tick an entry to strike it through, the x takes it away.
    class TodoPanel : Border
    {
        public Plan Plan;
        readonly Action changed;            // after every edit, so that the window can save
        readonly StackPanel list = new StackPanel();
        readonly TextBox input;
        readonly TextBlock count, empty, inputHint, clear;

        public TodoPanel(Plan plan, Action changed)
        {
            Plan = plan;
            this.changed = changed;
            Width = 236;
            Margin = new Thickness(0, 34, 14, 14);
            Background = Ui.B(Ui.A(Colors.White, 165));
            BorderBrush = Ui.B(Ui.C(0xB5AB9F));
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(3);

            var dock = new DockPanel();
            var head = new Grid { Margin = new Thickness(12, 9, 10, 8) };
            head.ColumnDefinitions.Add(new ColumnDefinition());
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(new TextBlock { Text = "체크리스트", FontFamily = Ui.Head, FontWeight = FontWeights.ExtraBold, FontSize = 12.5, Foreground = Ui.B(Ui.Ink), VerticalAlignment = VerticalAlignment.Center });
            count = new TextBlock { FontSize = 10.5, Foreground = Ui.B(Ui.Sub), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 1, 0, 0) };
            title.Children.Add(count);
            head.Children.Add(title);
            clear = new TextBlock { Text = "끝낸 일 지우기", FontSize = 10.5, Foreground = Ui.B(Ui.Sub), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, TextDecorations = TextDecorations.Underline, Background = Brushes.Transparent };
            clear.MouseLeftButtonUp += delegate { Plan.Todo.RemoveAll(x => x.Done); Refresh(); this.changed(); };
            Grid.SetColumn(clear, 1);
            head.Children.Add(clear);
            DockPanel.SetDock(head, Dock.Top);
            dock.Children.Add(head);
            var rule = new Border { Height = 1, Background = Ui.B(Ui.C(0xB5AB9F)) };
            DockPanel.SetDock(rule, Dock.Top);
            dock.Children.Add(rule);

            // a new entry is typed at the bottom
            var box = new Border { CornerRadius = new CornerRadius(8), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), Height = 30, Margin = new Thickness(8, 6, 8, 8) };
            var bg = new Grid();
            bg.ColumnDefinitions.Add(new ColumnDefinition());
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            input = new TextBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new Thickness(7, 0, 0, 0), Foreground = Ui.B(Ui.Ink), MaxLength = 200 };
            inputHint = new TextBlock { Text = "할 일을 적고 Enter", Foreground = Ui.B(Ui.Sub), FontSize = 12, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) };
            input.TextChanged += delegate { inputHint.Visibility = input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            input.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Key != Key.Enter) return;
                Add(input.Text);
                input.Clear();
                e.Handled = true;
            };
            var plus = new Button { Content = "\uE710", Style = (Style)Application.Current.FindResource("IconBtn"), Width = 26, Height = 26, FontSize = 10.5, ToolTip = "추가", Margin = new Thickness(0, 0, 2, 0) };
            plus.Click += delegate { Add(input.Text); input.Clear(); };
            Grid.SetColumn(plus, 1);
            bg.Children.Add(inputHint);
            bg.Children.Add(input);
            bg.Children.Add(plus);
            box.Child = bg;
            DockPanel.SetDock(box, Dock.Bottom);
            dock.Children.Add(box);

            empty = new TextBlock { Text = "적어 둔 일이 없어요", FontSize = 11.5, Foreground = Ui.B(Ui.Sub), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            var mid = new Grid();
            mid.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Content = list, Padding = new Thickness(4, 4, 2, 2), Focusable = false });
            mid.Children.Add(empty);
            dock.Children.Add(mid);
            Child = dock;
            Refresh();
        }

        public void Add(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0 || Plan.Todo.Count >= 200) return;
            if (text.Length > 200) text = text.Substring(0, 200);
            Plan.Todo.Add(new Todo { Text = text });
            Refresh();
            changed();
        }

        public void Toggle(Todo item)
        {
            item.Done = !item.Done;
            Refresh();
            changed();
        }

        public void Remove(Todo item)
        {
            Plan.Todo.Remove(item);
            Refresh();
            changed();
        }

        FrameworkElement RowFor(Todo item)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Color accent = Ui.C(0xE0704A);
            var tick = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(4), Margin = new Thickness(6, 7, 8, 0), VerticalAlignment = VerticalAlignment.Top,
                Background = item.Done ? Ui.B(accent) : Brushes.White, BorderBrush = Ui.B(item.Done ? accent : Ui.C(0xB5AB9F)), BorderThickness = new Thickness(1.2)
            };
            if (item.Done) tick.Child = new TextBlock { Text = "\uE73E", FontFamily = Ui.Icons, FontSize = 9, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var text = new TextBlock { Text = item.Text, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 6, 4, 6), Foreground = Ui.B(item.Done ? Ui.Sub : Ui.Ink) };
            if (item.Done) text.TextDecorations = TextDecorations.Strikethrough;
            Grid.SetColumn(text, 1);
            var del = new Button { Content = "\uE711", Style = (Style)Application.Current.FindResource("IconBtn"), Width = 24, Height = 24, FontSize = 9, ToolTip = "지우기", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 2, 0) };
            del.Click += delegate { Remove(item); };
            Grid.SetColumn(del, 2);
            g.Children.Add(tick);
            g.Children.Add(text);
            g.Children.Add(del);
            var row = new Border { Child = g, CornerRadius = new CornerRadius(7), Background = Brushes.Transparent, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 1) };
            row.MouseEnter += delegate { row.Background = Ui.B(Color.FromArgb(14, 0, 0, 0)); };
            row.MouseLeave += delegate { row.Background = Brushes.Transparent; };
            row.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) { Toggle(item); e.Handled = true; };
            return row;
        }

        public void Refresh()
        {
            list.Children.Clear();
            foreach (Todo item in Plan.Todo) list.Children.Add(RowFor(item));
            int done = Plan.Todo.Count(x => x.Done);
            count.Text = Plan.Todo.Count == 0 ? "" : done + " / " + Plan.Todo.Count;
            empty.Visibility = Plan.Todo.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            clear.Visibility = done > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    // ------------------------------------------------------------------ layout dialog
    // a little picture of one arrangement: rows of rooms, with a hall between each pair of rows
    class LayoutThumb : FrameworkElement
    {
        public int[] Shape;
        public IList<Color> Floors;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (Shape == null || Shape.Length == 0 || w < 10 || h < 10) return;
            const double T = 2, Hall = 5;
            dc.DrawRectangle(Ui.B(Ui.Wall), null, new Rect(0, 0, w, h));
            int halls = Shape.Length / 2, at = 0;
            double rowH = (h - 2 * T - halls * (Hall + 1)) / Shape.Length, y = T;
            for (int i = 0; i < Shape.Length; i++)
            {
                if (i % 2 == 1)
                {
                    dc.DrawRectangle(Ui.B(Tone.Hall), null, new Rect(T, Math.Round(y), w - 2 * T, Hall));
                    y += Hall + 1;
                }
                double cw = (w - 2 * T + 1) / Shape[i], y0 = Math.Round(y), y1 = Math.Round(y + rowH) - (i < Shape.Length - 1 ? 1 : 0);
                for (int k = 0; k < Shape[i]; k++, at++)
                {
                    Color c = Floors != null && at < Floors.Count ? Floors[at] : Ui.C(0xF1EADF);
                    double x0 = T + Math.Round(k * cw), x1 = T + Math.Round((k + 1) * cw) - 1;
                    if (x1 > x0 && y1 > y0) dc.DrawRectangle(Ui.B(c), null, new Rect(x0, y0, x1 - x0, y1 - y0));
                }
                y += rowH;
            }
        }
    }

    // Choose how many rooms the plan has (2 to 10) and how they sit in rows.
    class LayoutDialog : Window
    {
        public const int MinRooms = 2, MaxRooms = 10;
        public int[] Result;            // rooms per row, top to bottom
        readonly IList<Room> rooms;     // the rooms as they are now, in reading order
        readonly int[] current;
        readonly WrapPanel countRow = new WrapPanel(), shapeRow = new WrapPanel();
        readonly TextBlock note;
        int count;
        int[] picked;

        // every tidy way to put n rooms into one to three rows (at most five to a row)
        public static List<int[]> Shapes(int n)
        {
            var list = new List<int[]>();
            for (int rows = 1; rows <= 3; rows++)
            {
                if (n < rows || n > rows * 5 || (rows == 1 && n > 4)) continue;
                Fill(n, new int[rows], 0, rows == 3 ? 1 : 2, list);
            }
            // the most usual shape first: one row for very few rooms, otherwise two rows; even rows before lopsided ones
            return list.OrderBy(x => x.Length == 2 ? (n <= 3 ? 1 : 0) : x.Length == 1 ? (n <= 3 ? 0 : 1) : 2)
                .ThenBy(x => x.Max() - x.Min()).ThenByDescending(x => x[0]).ToList();
        }

        static void Fill(int left, int[] cur, int i, int spread, List<int[]> list)
        {
            if (i == cur.Length)
            {
                if (left == 0 && cur.Max() - cur.Min() <= spread) list.Add((int[])cur.Clone());
                return;
            }
            for (int k = 1; k <= Math.Min(5, left); k++)
            {
                cur[i] = k;
                Fill(left - k, cur, i + 1, spread, list);
            }
        }

        static bool Same(int[] a, int[] b) { return a != null && b != null && a.SequenceEqual(b); }

        // the floor colours the rooms would have: the ones there are, then new rooms in colours not used yet
        static List<Color> Floors(IList<Room> rooms, int n)
        {
            var list = new List<Color>();
            var used = new HashSet<string>();
            foreach (Room r in rooms) used.Add(r.Color);
            for (int i = 0; i < n; i++)
            {
                if (i < rooms.Count) { list.Add(Tone.Of(rooms[i].Color).Floor); continue; }
                Tone t = Tone.Unused(used, i);
                used.Add(t.Key);
                list.Add(t.Floor);
            }
            return list;
        }

        public LayoutDialog(Window owner, IList<Room> rooms, int[] current)
        {
            this.rooms = rooms;
            this.current = current;
            Title = "평면 구성 바꾸기";
            if (owner != null && owner.IsVisible) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.Height;
            Width = 540;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Ui.B(Ui.Paper);
            FontFamily = Ui.Body;
            FontSize = 12.5;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            var sp = new StackPanel { Margin = new Thickness(18, 16, 18, 16) };
            sp.Children.Add(new TextBlock { Text = "방 개수", Foreground = Ui.B(Ui.Sub), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 6) });
            sp.Children.Add(countRow);
            sp.Children.Add(new TextBlock { Text = "배치 모양  ·  숫자는 윗줄부터 한 줄에 놓이는 방 수예요", Foreground = Ui.B(Ui.Sub), FontSize = 11.5, Margin = new Thickness(0, 14, 0, 6) });
            sp.Children.Add(shapeRow);
            note = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Ink), FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0), MinHeight = 32 };
            sp.Children.Add(note);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var cancel = new Button { Content = "취소", IsCancel = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Margin = new Thickness(0, 0, 8, 0) };
            var ok = new Button { Content = "바꾸기", IsDefault = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Background = Ui.B(Ui.Ink), Foreground = Brushes.White };
            ok.Click += delegate { Result = picked; DialogResult = true; };
            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            sp.Children.Add(btns);
            Content = sp;

            count = Math.Max(MinRooms, Math.Min(MaxRooms, rooms.Count));
            picked = Best(count);
            Refresh();
        }

        // the arrangement to offer first for n rooms: the present one if it is on the list, or one with as many rows
        int[] Best(int n)
        {
            List<int[]> shapes = Shapes(n);
            foreach (int[] x in shapes) if (Same(x, current)) return x;
            foreach (int[] x in shapes) if (current != null && x.Length == current.Length) return x;
            return shapes[0];
        }

        void Refresh()
        {
            countRow.Children.Clear();
            for (int n = MinRooms; n <= MaxRooms; n++)
            {
                int v = n;
                var b = new Button { Content = n.ToString(), Style = (Style)Application.Current.FindResource("DlgBtn"), MinWidth = 0, Width = 40, Height = 28, Margin = new Thickness(0, 0, 6, 0) };
                if (n == count) { b.Background = Ui.B(Ui.Ink); b.Foreground = Brushes.White; }
                b.Click += delegate { count = v; picked = Best(v); Refresh(); };
                countRow.Children.Add(b);
            }

            shapeRow.Children.Clear();
            List<Color> floors = Floors(rooms, count);
            foreach (int[] shape in Shapes(count))
            {
                int[] x = shape;
                bool on = Same(x, picked);
                var box = new StackPanel();
                box.Children.Add(new LayoutThumb { Shape = x, Floors = floors, Width = 100, Height = 66 });
                box.Children.Add(new TextBlock
                {
                    Text = string.Join(" + ", x) + (Same(x, current) && count == rooms.Count ? "  (지금)" : ""), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 0), Foreground = Ui.B(on ? Ui.Ink : Ui.Sub), FontWeight = on ? FontWeights.Bold : FontWeights.Normal
                });
                var card = new Border
                {
                    Child = box, Padding = new Thickness(on ? 6 : 7, on ? 6 : 7, on ? 6 : 7, on ? 4 : 5), Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand,
                    Background = on ? Brushes.White : Brushes.Transparent, BorderBrush = Ui.B(on ? Ui.C(0xE0704A) : Ui.Line), BorderThickness = new Thickness(on ? 2 : 1)
                };
                card.MouseLeftButtonDown += delegate { picked = x; Refresh(); };
                shapeRow.Children.Add(card);
            }

            int have = rooms.Count;
            if (count > have) note.Text = "지금 있는 방 " + have + "개에 빈 방 " + (count - have) + "개가 더해져요. 폴더는 그대로예요.";
            else if (count < have)
            {
                int moved = 0;
                var gone = new List<string>();
                for (int i = count; i < have; i++) { moved += rooms[i].Items.Count; gone.Add(rooms[i].Name); }
                note.Text = "뒤쪽 방 " + (have - count) + "개(" + string.Join(", ", gone) + ")가 없어지고, 그 안의 바로가기 " + moved + "개는 '" + rooms[count - 1].Name + "' 방으로 옮겨져요. 실제 폴더는 지워지지 않아요.";
            }
            else note.Text = "방 " + have + "개와 폴더는 그대로 두고, 놓이는 자리만 바뀌어요.";
        }
    }

    // Every room's name on one sheet, laid out like the plan itself. It comes up by itself the first time the launcher
    // is opened: the rooms it starts with are only a suggestion, and here they get the names their user wants.
    class NamesDialog : Window
    {
        public readonly List<TextBox> Boxes = new List<TextBox>();      // one for each room, in reading order
        public string[] Names;                                          // what was typed, once the button has been pressed

        public NamesDialog(Window owner, Plan plan, bool first)
        {
            Title = first ? "처음 오셨네요  ·  방 이름 정하기" : "방 이름 한꺼번에 바꾸기";
            if (owner != null && owner.IsVisible) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.Height;
            Width = 580;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Ui.B(Ui.Paper);
            FontFamily = Ui.Body;
            FontSize = 12.5;
            UseLayoutRounding = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

            int count = plan.Rows.Sum(x => x.Rooms.Count), number = 101;
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            sp.Children.Add(new TextBlock { Text = first ? "방 " + count + "개로 시작해요" : "방 이름", FontFamily = Ui.Head, FontSize = 16, FontWeight = FontWeights.ExtraBold, Foreground = Ui.B(Ui.Ink) });
            sp.Children.Add(new TextBlock
            {
                Text = first ? "추천 구성을 넣어 두었어요. 이름은 그대로 써도 되고, 쓰기 편한 이름으로 고쳐 적어도 돼요." : "바꾸고 싶은 이름만 고쳐 적으세요.",
                TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Sub), FontSize = 12, Margin = new Thickness(0, 5, 0, 12)
            });

            // the plan in small: walls round the rooms, a hall under every other row, and in each room a box to type its name in
            var rows = new StackPanel();
            for (int r = 0; r < plan.Rows.Count; r++)
            {
                Row row = plan.Rows[r];
                bool hall = r % 2 == 1;
                if (r > 0) rows.Children.Add(new Border { Height = hall ? 12 : 4, Background = hall ? Ui.B(Ui.HallFloor) : null, Margin = new Thickness(0, hall ? 4 : 0, 0, hall ? 4 : 0) });
                var g = new Grid();
                for (int i = 0; i < row.Rooms.Count; i++)
                {
                    Room room = row.Rooms[i];
                    Tone tone = Tone.Of(room.Color);
                    g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.3, room.Width), GridUnitType.Star) });
                    var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 7) };
                    top.Children.Add(new Border
                    {
                        CornerRadius = new CornerRadius(6), Background = Ui.B(tone.Accent), Padding = new Thickness(6, 2, 6, 2), VerticalAlignment = VerticalAlignment.Center,
                        Child = new TextBlock { Text = (number++).ToString(), Foreground = Brushes.White, FontSize = 10.5, FontWeight = FontWeights.Bold, FontFamily = Ui.Head }
                    });
                    top.Children.Add(new TextBlock
                    {
                        Text = room.Items.Count > 0 ? "폴더 " + room.Items.Count + "개" : "빈 방", FontSize = 11, Foreground = Ui.B(tone.Deep), VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(7, 0, 0, 0)
                    });
                    var box = new TextBox
                    {
                        Text = room.Name, MaxLength = RoomView.NameMax, FontFamily = Ui.Head, FontSize = 13.5, FontWeight = FontWeights.Bold, Foreground = Ui.B(Ui.Ink),
                        Padding = new Thickness(6, 5, 6, 5), BorderBrush = Ui.B(tone.Accent), BorderThickness = new Thickness(1.5)
                    };
                    box.GotKeyboardFocus += delegate { box.SelectAll(); };
                    Boxes.Add(box);
                    var cell = new StackPanel { Margin = new Thickness(10, 9, 10, 11) };
                    cell.Children.Add(top);
                    cell.Children.Add(box);
                    var floor = new Border { Background = Ui.B(tone.Floor), Margin = new Thickness(i == 0 ? 0 : 4, 0, 0, 0), Child = cell };
                    Grid.SetColumn(floor, i);
                    g.Children.Add(floor);
                }
                rows.Children.Add(g);
            }
            sp.Children.Add(new Border { Background = Ui.B(Ui.Wall), Padding = new Thickness(4), CornerRadius = new CornerRadius(3), Child = rows });
            sp.Children.Add(new TextBlock
            {
                Text = "방 이름은 나중에도 평면도에서 이름을 누르면 바로 바꿀 수 있어요.\n방을 늘리거나 줄이려면 오른쪽 위 … 메뉴의 ‘평면 구성 바꾸기’를 쓰세요.",
                TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Sub), FontSize = 11.5, Margin = new Thickness(0, 12, 0, 0)
            });
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var cancel = new Button { Content = first ? "추천 이름 그대로" : "취소", IsCancel = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Margin = new Thickness(0, 0, 8, 0) };
            var ok = new Button { Content = first ? "이 이름으로 시작" : "바꾸기", IsDefault = true, Style = (Style)Application.Current.FindResource("DlgBtn"), Background = Ui.B(Ui.Ink), Foreground = Brushes.White };
            ok.Click += delegate { Names = Read(); DialogResult = true; };
            btns.Children.Add(cancel);
            btns.Children.Add(ok);
            sp.Children.Add(btns);
            Content = sp;
            Loaded += delegate { if (Boxes.Count > 0) { Boxes[0].Focus(); Boxes[0].SelectAll(); } };
        }

        public string[] Read() { return Boxes.Select(x => x.Text.Trim()).ToArray(); }
    }

    // "Who are you?": one button for each character.
    class MeDialog : Window
    {
        public string Picked;

        public static string Ask(Window owner, List<string> names, string now, bool atStart)
        {
            var d = new MeDialog(owner, names, now, atStart);
            return d.ShowDialog() == true ? d.Picked : null;
        }

        public MeDialog(Window owner, List<string> names, string now, bool atStart)
        {
            Title = "내 캐릭터 고르기";
            if (owner != null && owner.IsVisible) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            else WindowStartupLocation = WindowStartupLocation.CenterScreen;
            SizeToContent = SizeToContent.Height;
            Width = 440;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Background = Ui.B(Ui.Paper);
            FontFamily = Ui.Body;
            UseLayoutRounding = true;
            var sp = new StackPanel { Margin = new Thickness(20, 16, 20, 16) };
            sp.Children.Add(new TextBlock { Text = atStart ? "누구세요?" : "내 캐릭터", FontFamily = Ui.Head, FontSize = 16, FontWeight = FontWeights.ExtraBold, Foreground = Ui.B(Ui.Ink) });
            sp.Children.Add(new TextBlock
            {
                Text = "내 이름을 고르면 그 캐릭터에만 한마디를 남길 수 있어요. 한마디는 1시간 동안 머리 위에 떠 있어요.",
                TextWrapping = TextWrapping.Wrap, Foreground = Ui.B(Ui.Sub), FontSize = 12, Margin = new Thickness(0, 5, 0, 12)
            });
            var wrap = new WrapPanel();
            var st = (Style)Application.Current.FindResource("DlgBtn");
            foreach (string name in names)
            {
                string n = name;
                bool cur = string.Equals(n, now, StringComparison.OrdinalIgnoreCase);
                var b = new Button { Content = n, Style = st, MinWidth = 90, Height = 34, FontSize = 13.5, Margin = new Thickness(0, 0, 8, 8) };
                if (cur) { b.Background = Ui.B(Ui.Ink); b.Foreground = Brushes.White; }
                b.Click += delegate { Picked = n; DialogResult = true; };
                wrap.Children.Add(b);
            }
            sp.Children.Add(wrap);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 0, 0) };
            if (!string.IsNullOrEmpty(now))
            {
                var none = new Button { Content = "고른 것 비우기", Style = st, Margin = new Thickness(0, 0, 8, 0) };
                none.Click += delegate { Picked = ""; DialogResult = true; };
                btns.Children.Add(none);
            }
            btns.Children.Add(new Button { Content = atStart ? "목록에 없어요 / 나중에" : "닫기", Style = st, IsCancel = true });
            sp.Children.Add(btns);
            Content = sp;
        }
    }

    // ------------------------------------------------------------------ native bits
    static class Native
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string cls, string name);
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        static extern IntPtr SetWindowLongPtr64(IntPtr h, int idx, IntPtr v);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        static extern int SetWindowLong32(IntPtr h, int idx, int v);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        [StructLayout(LayoutKind.Sequential)]
        public struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        static extern IntPtr GetWindowLongPtr64(IntPtr h, int idx);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        static extern int GetWindowLong32(IntPtr h, int idx);
        [DllImport("user32.dll")]
        static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")]
        static extern bool GetLayeredWindowAttributes(IntPtr h, out uint key, out byte alpha, out uint flags);

        [DllImport("user32.dll")]
        static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")]
        static extern int GetWindowRgn(IntPtr h, IntPtr rgn);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetClassName(IntPtr h, StringBuilder text, int max);
        public static int Walked;               // windows looked at by the last IsCovered (for --probe)
        public static string CoveredBy = "";    // class of the window that completed the cover (for --probe)
        [DllImport("dwmapi.dll")]
        static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [DllImport("gdi32.dll")]
        static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")]
        static extern bool SetRectRgn(IntPtr rgn, int l, int t, int r, int b);
        [DllImport("gdi32.dll")]
        static extern int CombineRgn(IntPtr dest, IntPtr a, IntPtr b, int mode);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr o);

        const int GWL_EXSTYLE = -20;
        const long WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20;

        // True when the windows in front hide this one completely, so nothing drawn in it can be seen.
        // Errs on the side of "visible": see-through, cloaked and odd-shaped windows never count as cover.
        public static bool IsCovered(IntPtr h)
        {
            RECT me;
            if (!GetWindowRect(h, out me)) return false;
            if (IsZoomed(h))
            {
                // a maximized window hangs over the screen edges; only the work area shows
                var mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfo(MonitorFromWindow(h, 2), ref mi))
                {
                    me.Left = Math.Max(me.Left, mi.rcWork.Left);
                    me.Top = Math.Max(me.Top, mi.rcWork.Top);
                    me.Right = Math.Min(me.Right, mi.rcWork.Right);
                    me.Bottom = Math.Min(me.Bottom, mi.rcWork.Bottom);
                }
            }
            if (me.Right <= me.Left || me.Bottom <= me.Top) return false;
            IntPtr left = CreateRectRgn(me.Left, me.Top, me.Right, me.Bottom), one = CreateRectRgn(0, 0, 0, 0);
            try
            {
                int guard = 0;
                Walked = 0;
                for (IntPtr w = GetWindow(h, 3); w != IntPtr.Zero && guard++ < 4000; w = GetWindow(w, 3))      // 3 = the next window towards the front
                {
                    Walked++;
                    if (!IsWindowVisible(w) || IsIconic(w)) continue;
                    if ((ExStyle(w) & (WS_EX_LAYERED | WS_EX_TRANSPARENT)) != 0) continue;
                    int cloaked;
                    if (DwmGetWindowAttribute(w, 14, out cloaked, 4) == 0 && cloaked != 0) continue;            // another virtual desktop, or a suspended app
                    if (GetWindowRgn(w, one) != 0) continue;                                                    // has a shape of its own
                    RECT r;
                    if (!GetWindowRect(w, out r) || r.Right <= r.Left || r.Bottom <= r.Top) continue;
                    SetRectRgn(one, r.Left, r.Top, r.Right, r.Bottom);
                    if (CombineRgn(left, left, one, 4) == 1)                                                    // 4 = subtract, 1 = nothing is left
                    {
                        var name = new StringBuilder(128);
                        GetClassName(w, name, 128);
                        CoveredBy = name.ToString();
                        return true;
                    }
                }
                return false;
            }
            catch { return false; }
            finally
            {
                DeleteObject(left);
                DeleteObject(one);
            }
        }

        static long ExStyle(IntPtr h) { return IntPtr.Size == 8 ? GetWindowLongPtr64(h, GWL_EXSTYLE).ToInt64() : GetWindowLong32(h, GWL_EXSTYLE); }

        // Whole-window opacity, 1 = solid. The window only becomes a layered one the first time it is made see-through.
        public static void SetOpacity(IntPtr h, double opacity)
        {
            long ex = ExStyle(h);
            bool layered = (ex & WS_EX_LAYERED) != 0;
            if (opacity >= 0.995 && !layered) return;
            if (!layered)
            {
                if (IntPtr.Size == 8) SetWindowLongPtr64(h, GWL_EXSTYLE, new IntPtr(ex | WS_EX_LAYERED));
                else SetWindowLong32(h, GWL_EXSTYLE, unchecked((int)(ex | WS_EX_LAYERED)));
            }
            SetLayeredWindowAttributes(h, 0, (byte)Math.Round(Math.Max(0.1, Math.Min(1, opacity)) * 255), 2);
        }

        public static bool IsLayered(IntPtr h) { return (ExStyle(h) & WS_EX_LAYERED) != 0; }

        public static int GetAlpha(IntPtr h)
        {
            if ((ExStyle(h) & WS_EX_LAYERED) == 0) return 255;
            uint key, flags;
            byte alpha;
            return GetLayeredWindowAttributes(h, out key, out alpha, out flags) ? alpha : -1;
        }

        public static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;
        public const int WM_WINDOWPOSCHANGING = 0x0046;

        public static void SetOwner(IntPtr h, IntPtr owner)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(h, -8, owner);
            else SetWindowLong32(h, -8, owner.ToInt32());
        }
        public static void SendToBottom(IntPtr h)
        {
            SetWindowPos(h, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
        public static void BringUp(IntPtr h)
        {
            SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);      // HWND_TOP
        }
    }

    // ------------------------------------------------------------------ main window
    class MainWindow : Window
    {
        public Plan Plan;
        public static Tile DragTile;
        public const string DragFormat = "HaemaPlan.Tile";

        const string HintText = "폴더를 방으로 끌어다 놓으면 추가돼요   ·   방 이름을 누르면 바꿀 수 있어요   ·   캐릭터를 누르면 한마디   ·   우클릭으로 편집   ·   Ctrl+F 찾기";
        const double HallH = 56, ExtWall = 6, HalfWall = 2, HallWall = 4;
        static readonly string[] DecorKeys = { "desk", "table", "sofa", "shelf", "bed", "plant", "none" };
        static readonly string[] DecorLabels = { "책상", "회의 테이블", "소파", "책장", "침대", "화분", "없음" };
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        Border root;
        Grid planGrid;
        AxisLayer axis;
        TextBlock status, searchHint;
        TextBox search, today;
        TextBlock todayHint;
        Button todayClear;
        Button pinBtn, menuBtn, maxBtn, updateYes, updateNo;
        TextBlock titleText, footerTitle, updateText;
        Border updateBar;
        Updater.Info pending;
        string skippedTag;
        bool checking, updating, layeredOk;
        DispatcherTimer updateTimer;
        CatLayer cat;
        PeopleLayer people;
        TodoPanel todo;
        Button todoBtn;
        DispatcherTimer animTimer;
        DateTime animLast;
        int animTick;
        bool covered, locked;
        System.Windows.Forms.NotifyIcon tray;
        bool trayHintShown;
        public bool Quitting;
        List<RoomView> roomViews = new List<RoomView>();
        List<Grid> rowGrids = new List<Grid>();
        List<HallView> hallViews = new List<HallView>();
        LobbyView lobbyView;
        readonly Dictionary<RoomView, Point> lobbyDoors = new Dictionary<RoomView, Point>();      // rooms whose door is in the lobby's wall: the middle of that door (cat coordinates)
        string snapshotPath, loadError;
        bool firstRun, calmStart = App.Quiet;
        WindowState shown = WindowState.Normal;     // maximized or not, remembered while the window is minimized
        DispatcherTimer statusTimer;
        bool peeking;
        IntPtr hwnd;

        public MainWindow(string snapshot)
        {
            snapshotPath = snapshot;
            LoadPlan(); Tone.Mono = Plan.Mono; Notes.Key = Plan.NoteKey; Updater.Share = Plan.UpdateShare;
            AdoptTeamSettings();

            Title = Plan.Title;
            Width = Plan.Width; Height = Plan.Height;
            MinWidth = 760; MinHeight = 480;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            FontFamily = Ui.Body;
            FontSize = 12.5;
            Foreground = Ui.B(Ui.Ink);
            Background = Ui.B(Ui.Paper);
            Icon = BitmapFrame.Create(Logo.Bitmap(64));
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 42, ResizeBorderThickness = new Thickness(6), GlassFrameThickness = new Thickness(0, 0, 0, 1),
                CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false
            });

            if (snapshot != null)
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = -30000; Top = 0; ShowInTaskbar = false; ShowActivated = false;
            }
            else if (double.IsNaN(Plan.Left) || double.IsNaN(Plan.Top)) WindowStartupLocation = WindowStartupLocation.CenterScreen;
            else
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
                double vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
                Left = Store.Clamp(Plan.Left, vl, Math.Max(vl, vr - 200));
                Top = Store.Clamp(Plan.Top, vt, Math.Max(vt, vb - 120));
            }
            if ((App.ProbePath != null || App.Quiet) && !Plan.Maximized) ShowActivated = false;
            if (App.Updated && !Plan.Maximized) ShowActivated = false;          // back after an update: not in front of whatever people are working on (Windows will not do that for a maximized window)

            root = new Border { Background = PaperBrush(), BorderBrush = Ui.B(Ui.C(0xD8CFC2)), BorderThickness = new Thickness(1) };
            var dock = new DockPanel();
            root.Child = dock;
            FrameworkElement header = BuildHeader();
            DockPanel.SetDock(header, Dock.Top);
            dock.Children.Add(header);
            FrameworkElement footer = BuildFooter();
            DockPanel.SetDock(footer, Dock.Bottom);
            dock.Children.Add(footer);
            var host = new Grid();
            axis = new AxisLayer { IsHitTestVisible = false };
            planGrid = new Grid { Margin = new Thickness(44, 34, 24, 14) };
            planGrid.SizeChanged += delegate { UpdateAxis(); };
            host.Children.Add(axis);
            host.Children.Add(planGrid);
            cat = new CatLayer(snapshot != null ? 7 : -1);
            host.Children.Add(cat);
            people = new PeopleLayer { Cat = cat };
            cat.People = people;
            cat.Gathering = t => people.MeetSpot(t);
            host.Children.Add(people);
            host.Children.Add(BuildUpdateBar());
            todo = new TodoPanel(Plan, delegate { Save(); });
            DockPanel.SetDock(todo, Dock.Right);
            dock.Children.Add(todo);
            dock.Children.Add(host);
            Content = root;

            Rebuild();
            ApplyCat();
            ApplyPeople();
            ApplyTodo();

            SourceInitialized += delegate
            {
                hwnd = new WindowInteropHelper(this).Handle;
                HwndSource.FromHwnd(hwnd).AddHook(WndProc);
                try { int round = 2; Native.DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int)); } catch { }
                if (snapshotPath == null)
                {
                    // maximizing before the window exists would always pick the primary monitor
                    if (Plan.Maximized) WindowState = WindowState.Maximized;
                    ApplyPin();
                    ApplyOpacity();
                }
            };
            Loaded += delegate
            {
                if (loadError != null) SetStatus("plan.json을 읽지 못해 기본 배치로 열었어요 (원본은 plan.json.broken으로 보관)");
                if (snapshotPath != null) Dispatcher.BeginInvoke(new Action(Snapshot), DispatcherPriority.ApplicationIdle);
                SyncWindowState();
                if (snapshotPath == null) ApplyOpacity();
                if (snapshotPath == null) StartAnimation();
                if (snapshotPath == null && App.ProbePath == null) StartUp();
                if (App.ProbePath != null)
                {
                    var pt = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(App.ProbeDelay) };
                    pt.Tick += delegate { pt.Stop(); Probe(); };
                    pt.Start();
                }
            };
            StateChanged += delegate
            {
                if (WindowState != WindowState.Minimized) shown = WindowState;
                SyncWindowState();
                Dispatcher.BeginInvoke(new Action(SyncWindowState), DispatcherPriority.Loaded);
            };
            SizeChanged += delegate { if (WindowState == WindowState.Maximized) SyncWindowState(); };
            LocationChanged += delegate { if (WindowState == WindowState.Maximized) SyncWindowState(); };
            PreviewKeyDown += OnKey;
            PreviewMouseDown += OnMouseDownAnywhere;
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
            {
                if (snapshotPath != null) return;
                if (IsLoaded)
                {
                    Rect b = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
                    if (!b.IsEmpty && !double.IsNaN(b.Left) && !double.IsNaN(b.Top)) { Plan.Left = b.Left; Plan.Top = b.Top; Plan.Width = b.Width; Plan.Height = b.Height; }
                    Plan.Maximized = (WindowState == WindowState.Minimized ? shown : WindowState) == WindowState.Maximized;
                }
                Save();
                if (tray != null && Plan.Background && !Quitting && IsVisible)
                {
                    // closing the window only puts it away: the launcher stays on in the notification area
                    e.Cancel = true;
                    Dispatcher.BeginInvoke(new Action(HideToTray));
                    return;
                }
                StopAnimation();
            };
            Closed += delegate
            {
                if (tray == null) return;
                tray.Visible = false;
                tray.Dispose();
                tray = null;
            };
        }

        // ---------------------------------------------------------- build
        static Brush PaperBrush()
        {
            var g = new DrawingGroup();
            using (var dc = g.Open())
            {
                dc.DrawRectangle(Ui.B(Tone.PaperColor), null, new Rect(0, 0, 18, 18));
                dc.DrawRectangle(Ui.B(Tone.Look(Ui.C(0xE6DDCF))), null, new Rect(0, 0, 1, 1));
            }
            var b = new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 18, 18), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
            b.Freeze();
            return b;
        }

        Button IconButton(string glyph, string tip, Action act)
        {
            var b = new Button { Content = glyph, ToolTip = tip, Style = (Style)FindResource("IconBtn") };
            b.Click += delegate { act(); };
            return b;
        }

        FrameworkElement BuildHeader()
        {
            var g = new Grid { Height = 42, Margin = new Thickness(14, 2, 8, 0) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            left.Children.Add(new Image { Source = Logo.Bitmap(48), Width = 24, Height = 24 });
            titleText = new TextBlock { Text = Plan.Title, FontFamily = Ui.Head, FontSize = 15, FontWeight = FontWeights.ExtraBold, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(titleText);
            left.Children.Add(new TextBlock { Text = "1F · 폴더 배치도", FontSize = 11, Foreground = Ui.B(Ui.Sub), Margin = new Thickness(10, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            g.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            WindowChrome.SetIsHitTestVisibleInChrome(right, true);
            Grid.SetColumn(right, 2);

            // today's word: what my character says for the next hour
            var tbox = new Border { Width = 250, Height = 28, CornerRadius = new CornerRadius(14), Background = Ui.B(Ui.C(0xFFF6CC)), BorderBrush = Ui.B(Ui.C(0xE8C65A)), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(11, 0, 10, 0), ToolTip = "내 캐릭터 머리 위에 1시간 동안 떠 있어요  ·  Enter로 남기기, 비우고 Enter면 지우기" };
            var tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition());
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.Children.Add(new TextBlock { Text = "\uE8BD", FontFamily = Ui.Icons, FontSize = 12, Foreground = Ui.B(Ui.C(0xC9962A)), VerticalAlignment = VerticalAlignment.Center });
            today = new TextBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new Thickness(5, 0, 0, 0), Foreground = Ui.B(Ui.Ink), MaxLength = Notes.MaxLength };
            todayHint = new TextBlock { Text = "오늘의 한마디", Foreground = Ui.B(Ui.C(0xA8915A)), FontSize = 12, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(today, 1);
            Grid.SetColumn(todayHint, 1);
            today.TextChanged += delegate { todayHint.Visibility = today.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
            today.PreviewKeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter) { e.Handled = true; SayToday(today.Text); Keyboard.ClearFocus(); }
                else if (e.Key == Key.Escape) { e.Handled = true; Keyboard.ClearFocus(); ShowToday(); }
            };
            today.LostKeyboardFocus += delegate { ShowToday(); };
            today.GotKeyboardFocus += delegate
            {
                if (Plan.Me.Length > 0 || Plan.People.Count == 0) return;
                Dispatcher.BeginInvoke(new Action(delegate { Keyboard.ClearFocus(); AskMe(false); }));
            };
            tg.Children.Add(todayHint);
            tg.Children.Add(today);
            // x: takes my note off
            todayClear = new Button { Content = "\uE711", Style = (Style)FindResource("IconBtn"), Width = 20, Height = 20, FontSize = 9, ToolTip = "한마디 지우기", Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
            todayClear.Click += delegate { today.Text = ""; SayToday(""); Keyboard.ClearFocus(); };
            Grid.SetColumn(todayClear, 2);
            tg.Children.Add(todayClear);
            tbox.Child = tg;
            right.Children.Add(tbox);

            var box = new Border { Width = 190, Height = 28, CornerRadius = new CornerRadius(14), Background = Brushes.White, BorderBrush = Ui.B(Ui.Line), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(11, 0, 10, 0) };
            var bg = new Grid();
            bg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            bg.ColumnDefinitions.Add(new ColumnDefinition());
            bg.Children.Add(new TextBlock { Text = "\uE721", FontFamily = Ui.Icons, FontSize = 11.5, Foreground = Ui.B(Ui.Sub), VerticalAlignment = VerticalAlignment.Center });
            search = new TextBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 12, Margin = new Thickness(5, 0, 0, 0), Foreground = Ui.B(Ui.Ink) };
            searchHint = new TextBlock { Text = "폴더 찾기", Foreground = Ui.B(Ui.Sub), FontSize = 12, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0) };
            Grid.SetColumn(search, 1);
            Grid.SetColumn(searchHint, 1);
            search.TextChanged += delegate { searchHint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; ApplySearch(true); };
            bg.Children.Add(searchHint);
            bg.Children.Add(search);
            box.Child = bg;
            right.Children.Add(box);

            right.Children.Add(IconButton("\uE710", "방 추가", delegate { AddRoomAtEnd(); }));
            todoBtn = IconButton("\uE73A", "체크리스트", delegate { ToggleTodo(); });
            right.Children.Add(todoBtn);
            pinBtn = IconButton("\uE718", "바탕화면에 붙이기", delegate { TogglePin(); });
            right.Children.Add(pinBtn);
            menuBtn = IconButton("\uE712", "메뉴", delegate { ShowMainMenu(); });
            right.Children.Add(menuBtn);
            right.Children.Add(new Border { Width = 1, Height = 16, Background = Ui.B(Ui.Line), Margin = new Thickness(6, 0, 6, 0) });
            right.Children.Add(IconButton("\uE921", "최소화", delegate { WindowState = WindowState.Minimized; }));
            maxBtn = IconButton("\uE922", "최대화", delegate { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; });
            right.Children.Add(maxBtn);
            right.Children.Add(IconButton("\uE8BB", "닫기", delegate { Close(); }));
            g.Children.Add(right);
            return g;
        }

        FrameworkElement BuildFooter()
        {
            var g = new Grid { Height = 32, Margin = new Thickness(18, 0, 14, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            status = new TextBlock { Text = HintText, FontSize = 11, Foreground = Ui.B(Ui.Sub), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            g.Children.Add(status);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(right, 1);
            right.Children.Add(new PlanMarks { Width = 122, Height = 28, Margin = new Thickness(12, 0, 10, 0) });
            var tb = new Border { BorderBrush = Ui.B(Ui.C(0xB5AB9F)), BorderThickness = new Thickness(1), Background = Ui.B(Ui.A(Colors.White, 150)), VerticalAlignment = VerticalAlignment.Center };
            var cells = new StackPanel { Orientation = Orientation.Horizontal };
            string[] texts = { "HAEMA", Plan.Title, "A-101", "S = 1 : 귀여움" };
            for (int i = 0; i < texts.Length; i++)
            {
                if (i > 0) cells.Children.Add(new Border { Width = 1, Background = Ui.B(Ui.C(0xB5AB9F)) });
                var cell = new TextBlock { Text = texts[i], FontSize = 10, FontFamily = Ui.Head, FontWeight = i == 0 ? FontWeights.ExtraBold : FontWeights.Normal, Foreground = Ui.B(Ui.C(0x7E756C)), Margin = new Thickness(9, 4, 9, 4) };
                if (i == 1) footerTitle = cell;
                cells.Children.Add(cell);
            }
            tb.Child = cells;
            right.Children.Add(tb);
            g.Children.Add(right);
            return g;
        }

        public void Rebuild()
        {
            planGrid.Children.Clear();
            planGrid.RowDefinitions.Clear();
            roomViews.Clear();
            rowGrids.Clear();
            hallViews.Clear();
            int n = Plan.Rows.Count, number = 101, gridRow = 0;
            planGrid.Margin = new Thickness(44, 34, 24, n % 2 == 1 ? 34 : 14);
            for (int r = 0; r < n; r++)
            {
                Row row = Plan.Rows[r];
                bool odd = r % 2 == 1;
                if (odd)
                {
                    planGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(HallH) });
                    var hall = new HallView();
                    Grid.SetRow(hall, gridRow++);
                    Panel.SetZIndex(hall, 0);
                    planGrid.Children.Add(hall);
                    hallViews.Add(hall);
                }
                planGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(row.Height, GridUnitType.Star), MinHeight = 96 });
                var rg = new Grid();
                Grid.SetRow(rg, gridRow++);
                Panel.SetZIndex(rg, 1);
                bool first = r == 0, last = r == n - 1;
                for (int i = 0; i < row.Rooms.Count; i++)
                {
                    Room room = row.Rooms[i];
                    rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(0.3, room.Width), GridUnitType.Star), MinWidth = 120 });
                    var ch = new RoomChrome();
                    ch.ExtT = first; ch.ExtB = last; ch.ExtL = i == 0; ch.ExtR = i == row.Rooms.Count - 1;
                    ch.DoorSide = odd ? 1 : 2;
                    ch.TT = first ? ExtWall : (odd ? HallWall : HalfWall);
                    ch.TB = last ? ExtWall : (odd ? HalfWall : HallWall);
                    ch.TL = ch.ExtL ? ExtWall : HalfWall;
                    ch.TR = ch.ExtR ? ExtWall : HalfWall;
                    var rv = new RoomView(this, row, room, number++, ch);
                    Grid.SetColumn(rv, i);
                    rg.Children.Add(rv);
                    roomViews.Add(rv);
                }
                planGrid.Children.Add(rg);
                rowGrids.Add(rg);
            }
            // the lobby, when there is a corridor: over the first row of rooms and the corridor below it
            lobbyView = null;
            lobbyDoors.Clear();
            if (n > 1)
            {
                lobbyView = new LobbyView { HallH = HallH };
                Grid.SetRow(lobbyView, 0);
                Grid.SetRowSpan(lobbyView, 2);
                Panel.SetZIndex(lobbyView, 2);
                planGrid.Children.Add(lobbyView);
            }
            ApplySearch(false);
            Dispatcher.BeginInvoke(new Action(UpdateAxis), DispatcherPriority.Loaded);
        }

        void UpdateAxis()
        {
            if (rowGrids.Count == 0 || planGrid.ActualWidth <= 0 || !axis.IsVisible) return;
            try
            {
                Point o = planGrid.TranslatePoint(new Point(0, 0), axis);
                axis.PlanRect = new Rect(o.X, o.Y, planGrid.ActualWidth, planGrid.ActualHeight);
                axis.Xs.Clear();
                axis.Ys.Clear();
                Grid firstRow = rowGrids[0];
                for (int i = 0; i < firstRow.Children.Count; i++)
                {
                    double x = ((UIElement)firstRow.Children[i]).TranslatePoint(new Point(0, 0), axis).X;
                    axis.Xs.Add(i == 0 ? x + ExtWall / 2 : x);
                }
                axis.Xs.Add(o.X + planGrid.ActualWidth - ExtWall / 2);
                for (int r = 0; r < rowGrids.Count; r++)
                {
                    double y = rowGrids[r].TranslatePoint(new Point(0, 0), axis).Y;
                    axis.Ys.Add(r == 0 ? y + ExtWall / 2 : (r % 2 == 1 ? y + HallWall / 2 : y));
                }
                axis.Ys.Add(o.Y + planGrid.ActualHeight - ExtWall / 2);
                axis.InvalidateVisual();
                UpdateCatMap(o);
            }
            catch { }
        }

        // ---------------------------------------------------------- window state
        void SyncWindowState()
        {
            bool max = WindowState == WindowState.Maximized;
            if (maxBtn != null)
            {
                maxBtn.Content = max ? "\uE923" : "\uE922";
                maxBtn.ToolTip = max ? "이전 크기로" : "최대화";
            }
            root.Margin = max ? MaximizedOverflow() : new Thickness(0);
        }

        // A maximized window hangs over the screen edges by its resize border; pad the content by exactly that much.
        Thickness MaximizedOverflow()
        {
            try
            {
                Native.RECT wr;
                var mi = new Native.MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
                PresentationSource src = PresentationSource.FromVisual(this);
                if (hwnd != IntPtr.Zero && src != null && src.CompositionTarget != null && Native.GetWindowRect(hwnd, out wr)
                    && Native.GetMonitorInfo(Native.MonitorFromWindow(hwnd, 2), ref mi))
                {
                    Matrix m = src.CompositionTarget.TransformFromDevice;
                    double l = (mi.rcWork.Left - wr.Left) * m.M11, t = (mi.rcWork.Top - wr.Top) * m.M22;
                    double r = (wr.Right - mi.rcWork.Right) * m.M11, b = (wr.Bottom - mi.rcWork.Bottom) * m.M22;
                    if (l >= 0 && t >= 0 && r >= 0 && b >= 0 && l <= 24 && t <= 24 && r <= 24 && b <= 24) return new Thickness(l, t, r, b);
                }
            }
            catch { }
            return new Thickness(8);
        }

        // --update-now: fetch the latest release and swap it in right away, and say what happened
        static void FetchUpdate(StringBuilder sb)
        {
            try
            {
                Updater.Info info = Updater.Check();
                sb.AppendLine("latest=" + (info == null ? "unreadable" : Updater.Text(info.Version) + " " + info.Tag + " " + info.Notes));
                if (info != null && info.Version > Updater.Current) { Updater.Apply(info); sb.AppendLine("applied=yes"); }
                else sb.AppendLine("applied=no");
            }
            catch (Exception ex) { sb.AppendLine("update-error=" + ex.Message); }
        }

        // --probe: report the real on-screen geometry, then quit (used to check maximize)
        void Probe()
        {
            try
            {
                Native.RECT wr;
                Native.GetWindowRect(hwnd, out wr);
                var mi = new Native.MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFO));
                Native.GetMonitorInfo(Native.MonitorFromWindow(hwnd, 2), ref mi);
                Point tl = root.PointToScreen(new Point(0, 0)), br = root.PointToScreen(new Point(root.ActualWidth, root.ActualHeight));
                var sb = new StringBuilder();
                sb.AppendLine("state=" + WindowState);
                sb.AppendLine("window=" + wr.Left + "," + wr.Top + "," + wr.Right + "," + wr.Bottom);
                sb.AppendLine("work=" + mi.rcWork.Left + "," + mi.rcWork.Top + "," + mi.rcWork.Right + "," + mi.rcWork.Bottom);
                sb.AppendLine("content=" + tl.X + "," + tl.Y + "," + br.X + "," + br.Y);
                sb.AppendLine("margin=" + root.Margin);
                sb.AppendLine("button=" + ((int)((string)maxBtn.Content)[0]).ToString("X4"));
                sb.AppendLine("cat=" + cat.ModeName + " at " + (int)cat.Pos.X + "," + (int)cat.Pos.Y + " travelled " + (int)cat.Travelled);
                sb.AppendLine("alpha=" + Native.GetAlpha(hwnd));
                sb.AppendLine("people=" + string.Join(", ", people.Sims.Select(x => x.Who.Name + ":" + x.ModeName)));
                sb.AppendLine("tray=" + (tray != null));
                var csw = Stopwatch.StartNew();
                bool cov = false;
                for (int i = 0; i < 20; i++) cov = Native.IsCovered(hwnd);
                csw.Stop();
                sb.AppendLine("covered=" + cov + (cov ? " by " + Native.CoveredBy : "") + " walked=" + Native.Walked + " check=" + (csw.Elapsed.TotalMilliseconds / 20).ToString("0.000", CultureInfo.InvariantCulture)
                    + "ms animating=" + Animating + " tier=" + (RenderCapability.Tier >> 16));
                sb.AppendLine("version=" + Updater.Text(Updater.Current));
                if (App.UpdateNow) FetchUpdate(sb);
                File.WriteAllText(App.ProbePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception ex) { try { File.WriteAllText(App.ProbePath, "FAIL " + ex, Encoding.UTF8); } catch { } }
            Close();
        }

        // ---------------------------------------------------------- cat
        void ApplyCat()
        {
            cat.Visibility = Plan.Cat ? Visibility.Visible : Visibility.Collapsed;
            cat.Active = Plan.Cat && snapshotPath == null;
        }

        void ApplyPeople()
        {
            people.CoffeeOn = Plan.Coffee;
            people.StudyOn = Plan.Study;
            people.SetLunch(Plan.Lunch, Plan.LunchRoom);
            people.Visitor = Plan.Visitor;
            people.VisitTo = Plan.VisitTo;
            people.RideName = Plan.RideHome;
            people.CatName = Plan.CatName;
            int rideAt;
            people.RideMinute = LunchSpot.ParseTime(Plan.RideAt, out rideAt) ? rideAt : -1;
            people.SetPeople(Plan.People, snapshotPath != null ? 21 : -1);
            people.Active = Plan.People.Count > 0 && snapshotPath == null;
        }

        // ---------------------------------------------------------- checklist
        void ApplyTodo()
        {
            todo.Plan = Plan;
            todo.Visibility = Plan.TodoShown ? Visibility.Visible : Visibility.Collapsed;
            todo.Refresh();
            if (todoBtn != null)
            {
                todoBtn.Foreground = Ui.B(Plan.TodoShown ? Ui.C(0xE0704A) : Ui.C(0x6F6860));
                todoBtn.ToolTip = Plan.TodoShown ? "체크리스트 숨기기" : "체크리스트 보이기";
            }
        }

        void ToggleTodo()
        {
            Plan.TodoShown = !Plan.TodoShown;
            ApplyTodo();
            Save();
        }

        // ---------------------------------------------------------- animation clock
        // The cat and the coworkers share one clock, so each frame is drawn once. It ticks 25 times a second while
        // something can be seen moving, and only looks around now and then while the window is hidden, covered or locked away.
        const int FrameMs = 40, RestMs = 600;

        void StartAnimation()
        {
            if (animTimer != null) return;
            animLast = DateTime.UtcNow;
            animTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(FrameMs) };
            animTimer.Tick += delegate { Animate(); };
            animTimer.Start();
            try { SystemEvents.SessionSwitch += OnSessionSwitch; } catch { }
        }

        void StopAnimation()
        {
            if (animTimer == null) return;
            animTimer.Stop();
            animTimer = null;
            try { SystemEvents.SessionSwitch -= OnSessionSwitch; } catch { }
        }

        void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.ConsoleDisconnect || e.Reason == SessionSwitchReason.RemoteDisconnect) locked = true;
            else if (e.Reason == SessionSwitchReason.SessionUnlock || e.Reason == SessionSwitchReason.ConsoleConnect || e.Reason == SessionSwitchReason.RemoteConnect) locked = false;
        }

        public bool Animating { get { return animTimer != null && animTimer.Interval.TotalMilliseconds < RestMs - 1; } }

        void Animate()
        {
            DateTime now = DateTime.UtcNow;
            double dt = (now - animLast).TotalSeconds;
            animLast = now;
            bool want = (cat.Active || people.Active) && IsVisible && WindowState != WindowState.Minimized && !locked;
            // while running look once a second whether other windows have covered this one; while resting, every time
            if (want && (covered || animTick % 25 == 0)) covered = hwnd != IntPtr.Zero && Native.IsCovered(hwnd);
            bool run = want && !covered;
            int ms = run ? FrameMs : RestMs;
            if ((int)animTimer.Interval.TotalMilliseconds != ms) animTimer.Interval = TimeSpan.FromMilliseconds(ms);
            if (!run) { animTick = 0; return; }
            animTick++;
            bool slow = animTick % 3 == 0;
            Point? mouse = null;
            if (IsMouseOver) mouse = Mouse.GetPosition(cat);
            cat.Tick(dt, mouse, slow);
            people.Tick(dt, slow);
        }

        // tells the cat where the rooms, doors and halls are (coordinates shared with the axis layer)
        void UpdateCatMap(Point o)
        {
            var m = new CatMap();
            m.Plan = new Rect(o.X, o.Y, planGrid.ActualWidth, planGrid.ActualHeight);
            m.OutsideX = o.X - 17;
            foreach (HallView hv in hallViews)
            {
                m.LaneY.Add(hv.TranslatePoint(new Point(0, 0), cat).Y + hv.LaneY);
                m.LaneHall.Add(true);
            }
            int n = Plan.Rows.Count, halls = hallViews.Count;
            Rect lobby = Rect.Empty;
            if (lobbyView != null && lobbyView.ActualWidth > 0)
            {
                Rect a0 = lobbyView.Area;
                double reach = 170;
                foreach (RoomView rv in roomViews)
                {
                    if (rv.Row != Plan.Rows[0]) continue;
                    double x0 = rv.TranslatePoint(new Point(0, 0), lobbyView).X;
                    if (x0 + rv.ActualWidth < a0.Left || x0 > a0.Right) continue;
                    reach = Math.Min(reach, rv.ActualHeight - rv.TilesBottom - 14);
                }
                // never over the folders of the rooms above: with too little room there is no lobby (the old way: a table in a room)
                bool fits = reach >= 64;
                reach = Store.Clamp(reach, 64, 170);
                if (Math.Abs(reach - lobbyView.Reach) > 0.5) { lobbyView.Reach = reach; lobbyView.InvalidateVisual(); }
                lobbyView.Visibility = fits ? Visibility.Visible : Visibility.Hidden;       // hidden keeps its size, so it comes back when the window grows
                var doors = new List<double>();
                Rect la = lobbyView.Area;
                foreach (RoomView rv in roomViews)
                {
                    bool move = false;
                    if (fits && rv.Row == Plan.Rows[0] && rv.Chrome.DoorSide == 2)
                    {
                        double x0 = rv.TranslatePoint(new Point(0, 0), lobbyView).X, dc0 = x0 + rv.Chrome.DoorCenter(rv.ActualWidth);
                        double left = Math.Max(la.Left, x0 + rv.Chrome.TL), right = Math.Min(la.Right, x0 + rv.ActualWidth - rv.Chrome.TR);
                        // its own door would be under the lobby or right against its wall: it opens into the lobby instead
                        if (dc0 > la.Left - RoomChrome.DoorW - 8 && dc0 < la.Right + RoomChrome.DoorW + 8 && right - left >= RoomChrome.DoorW + 24)
                        {
                            move = true;
                            double d = Math.Round(left + 12);
                            doors.Add(d);
                            lobbyDoors[rv] = lobbyView.TranslatePoint(new Point(d + RoomChrome.DoorW / 2, la.Y), cat);
                        }
                    }
                    if (!move) lobbyDoors.Remove(rv);
                    if (rv.Chrome.DoorInLobby != move) { rv.Chrome.DoorInLobby = move; rv.Chrome.InvalidateVisual(); }
                }
                if (!doors.SequenceEqual(lobbyView.Doors)) { lobbyView.Doors = doors; lobbyView.InvalidateVisual(); }
                if (fits)
                {
                    Rect a = lobbyView.Area;
                    Point lo = lobbyView.TranslatePoint(new Point(a.X, a.Y), cat);
                    lobby = new Rect(lo.X, lo.Y, a.Width, a.Height);
                }
            }
            if (n % 2 == 1)
            {
                m.LaneY.Add(m.Plan.Bottom + 17);
                m.LaneHall.Add(false);
            }
            foreach (RoomView rv in roomViews)
            {
                Point rp = rv.TranslatePoint(new Point(0, 0), cat);
                RoomChrome ch = rv.Chrome;
                double w = rv.ActualWidth, h = rv.ActualHeight;
                m.Rooms.Add(new Rect(rp.X + ch.TL + 15, rp.Y + ch.TT + 15, Math.Max(4, w - ch.TL - ch.TR - 30), Math.Max(4, h - ch.TT - ch.TB - 30)));
                m.Names.Add(rv.Room.Name);
                var desk = new Point(rp.X + ch.TL + 40, rp.Y + Math.Max(ch.TT + 30, h - ch.TB - 34));
                if (!lobby.IsEmpty && desk.X > lobby.Left - 50 && desk.X < lobby.Right + 120 && desk.Y > lobby.Top - 26 && desk.Y < lobby.Bottom)
                    desk = desk.X < lobby.Left + lobby.Width / 2 ? new Point(Math.Max(rp.X + ch.TL + 30, lobby.Left - 140), desk.Y) : new Point(lobby.Right + 30, desk.Y);       // not under the lobby
                m.Seats.Add(desk);
                m.Floor.Add(rp.Y + rv.TilesBottom);
                double dx = rp.X + ch.DoorCenter(w);
                int r = Plan.Rows.IndexOf(rv.Row);
                Point ld;
                if (ch.DoorSide == 2 && ch.DoorInLobby && lobbyDoors.TryGetValue(rv, out ld))
                {
                    m.DoorIn.Add(new Point(ld.X, ld.Y - 16));      // just inside the room, above the lobby
                    m.Lane.Add(r + 1 < n ? r / 2 : halls);
                }
                else if (ch.DoorSide == 2)
                {
                    m.DoorIn.Add(new Point(dx, rp.Y + h - ch.TB - 12));
                    m.Lane.Add(r + 1 < n ? r / 2 : halls);
                }
                else
                {
                    m.DoorIn.Add(new Point(dx, rp.Y + ch.TT + 12));
                    m.Lane.Add((r - 1) / 2);
                }
                Point? nap = ch.NapSpot(w, h);
                if (nap.HasValue)
                {
                    m.Naps.Add(new Point(rp.X + nap.Value.X, rp.Y + nap.Value.Y));
                    m.NapRoom.Add(m.Rooms.Count - 1);
                }
                foreach (double[] win in ch.Windows(w, h))
                {
                    var dir = new Vector(win[2], win[3]);
                    var at = new Point(rp.X + win[0], rp.Y + win[1]);
                    Rect floor = m.Rooms[m.Rooms.Count - 1];
                    Point spot = at + dir * 26 + new Vector(-dir.Y, dir.X) * (CatMap.SunSlant * 26);
                    spot = new Point(Store.Clamp(spot.X, floor.Left, floor.Right), Store.Clamp(spot.Y, floor.Top, floor.Bottom));
                    // under a window at the bottom the floor is bare; at the sides only below the folders;
                    // at the top it would lie on the room's name, so those are for plans that have nothing else
                    double weight = dir.Y < -0.5 ? 3 : dir.Y > 0.5 ? 0 : (spot.Y > rp.Y + rv.TilesBottom + 14 ? 2 : 0.5);
                    m.SunWin.Add(at);
                    m.SunDir.Add(dir);
                    m.SunLen.Add(win[4]);
                    m.Suns.Add(spot);
                    m.SunRoom.Add(m.Rooms.Count - 1);
                    m.SunWeight.Add(weight);
                }
            }
            if (!m.SunWeight.Any(x => x > 0)) for (int i = 0; i < m.SunWeight.Count; i++) m.SunWeight[i] = 1;
            // the lobby: open to the hall's walkway, everybody's gathering place
            if (!lobby.IsEmpty)
            {
                var floor = new Rect(lobby.X + 12, lobby.Y + 22, Math.Max(4, lobby.Width - 50), Math.Max(4, lobby.Height - 22));       // below the name, clear of the pantry counter
                m.Lobby = m.Rooms.Count;
                m.Rooms.Add(floor);
                m.Names.Add("로비");
                m.Seats.Add(new Point(floor.X + floor.Width / 2, floor.Y + floor.Height / 2));
                m.Floor.Add(floor.Top);
                m.DoorIn.Add(new Point(floor.X + floor.Width / 2, floor.Top + 2));
                m.Lane.Add(0);
            }
            cat.SetMap(m);
            people.SetMap(m);
        }

        // ---------------------------------------------------------- plan io
        void LoadPlan()
        {
            Plan p = null;
            firstRun = !File.Exists(Store.FilePath);
            try { p = Store.Load(); }
            catch (Exception ex)
            {
                loadError = ex.Message;
                try { File.Copy(Store.FilePath, Store.FilePath + ".broken", true); } catch { }
            }
            if (p == null || p.Rows.Count == 0)
            {
                Plan d = Store.Default();
                if (p != null) { d.Title = p.Title; d.Left = p.Left; d.Top = p.Top; d.Width = p.Width; d.Height = p.Height; d.Pinned = p.Pinned; d.Maximized = p.Maximized; d.Cat = p.Cat; d.Opacity = p.Opacity; d.AutoUpdate = p.AutoUpdate; d.Background = p.Background; d.AutoStart = p.AutoStart; d.People = p.People; d.Todo = p.Todo; d.TodoShown = p.TodoShown; d.Lunch = p.Lunch; d.LunchRoom = p.LunchRoom; d.Visitor = p.Visitor; d.VisitTo = p.VisitTo; d.RideHome = p.RideHome; d.RideAt = p.RideAt; d.CatName = p.CatName; d.Coffee = p.Coffee; d.Study = p.Study; d.NoteShare = p.NoteShare; d.NoteKey = p.NoteKey; d.UpdateShare = p.UpdateShare; d.Mono = p.Mono; d.Me = p.Me; d.MeAsked = p.MeAsked; }
                p = d;
            }
            Plan = p;
        }

        void Save()
        {
            if (snapshotPath != null) return;
            try { Store.Save(Plan); }
            catch (Exception ex) { SetStatus("저장하지 못했어요: " + ex.Message); }
        }

        void Commit()
        {
            Save();
            Dispatcher.BeginInvoke(new Action(Rebuild));
        }

        // ---------------------------------------------------------- room names
        // A room's name is also how people find their desks and how the lunch table finds its room, so whoever
        // pointed at a room keeps pointing at it under its new name. Returns how many rooms got a new name.
        public int RenameRooms(IList<Room> rooms, IList<string> names)
        {
            var all = new List<Room>();
            foreach (Row row in Plan.Rows) all.AddRange(row.Rooms);
            Func<string, Room> find = delegate(string text)
            {
                string want = (text ?? "").Trim();
                return want.Length == 0 ? null : all.FirstOrDefault(x => string.Equals((x.Name ?? "").Trim(), want, StringComparison.OrdinalIgnoreCase));
            };
            List<Room> desks = Plan.People.Select(w => find(w.Room)).ToList();
            Room table = find(Plan.LunchRoom);
            int changed = 0;
            for (int i = 0; i < rooms.Count && i < names.Count; i++)
            {
                string fresh = (names[i] ?? "").Trim();
                if (fresh.Length > RoomView.NameMax) fresh = fresh.Substring(0, RoomView.NameMax);
                if (fresh.Length == 0 || fresh == rooms[i].Name) continue;
                rooms[i].Name = fresh;
                changed++;
            }
            if (changed == 0) return 0;
            for (int i = 0; i < desks.Count; i++) if (desks[i] != null) Plan.People[i].Room = desks[i].Name;
            if (table != null && Plan.LunchRoom != table.Name)
            {
                Plan.LunchRoom = table.Name;
                people.SetLunch(Plan.Lunch, Plan.LunchRoom);
            }
            return changed;
        }

        // one room, renamed where it stands in the plan (or from its menu); false when the name stays as it was
        public bool NameRoom(Room room, string name)
        {
            string old = room.Name;
            if (RenameRooms(new[] { room }, new[] { name }) == 0) return false;
            SetStatus("'" + old + "' 방의 이름을 '" + room.Name + "'(으)로 바꿨어요");
            Commit();
            return true;
        }

        // Every room's name on one sheet. The first time the launcher is opened it comes up by itself: the rooms it
        // starts with are only a suggestion.
        void NameRooms(bool first)
        {
            var all = new List<Room>();
            foreach (Row row in Plan.Rows) all.AddRange(row.Rooms);
            var sheet = new NamesDialog(this, Plan, first);
            int changed = sheet.ShowDialog() == true && sheet.Names != null ? RenameRooms(all, sheet.Names) : 0;
            if (changed > 0) Commit();
            SetStatus(changed > 0 ? "방 " + changed + "개의 이름을 바꿨어요  ·  평면도에서 방 이름을 누르면 언제든 다시 바꿀 수 있어요"
                : first ? "추천 구성으로 시작해요  ·  방 이름을 누르면 언제든 바꿀 수 있어요" : "방 이름은 그대로예요");
        }

        // A click anywhere but in the box a room's name is being typed in keeps what was typed.
        void OnMouseDownAnywhere(object s, MouseButtonEventArgs e)
        {
            // a click on a character: leave them a word
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 1 && people != null && people.Active && !roomViews.Any(v => v.NameEditor != null))
            {
                PersonSim who = people.At(e.GetPosition(people));
                if (who != null)
                {
                    e.Handled = true;
                    Person w = who.Who;
                    Dispatcher.BeginInvoke(new Action(delegate { WriteNote(w); }));
                    return;
                }
            }
            var source = e.OriginalSource as DependencyObject;
            bool renamed = false;
            foreach (RoomView v in roomViews.ToArray())
                if (v.NameEditor != null && !Inside(source, v.NameEditor)) renamed |= v.EndRename(true);
            if (!renamed || e.ChangedButton != MouseButton.Left) return;
            // The plan is about to be drawn again, with the new name. A click on another room's name would be lost with
            // the old picture: take the click, and open that name once the new picture is up.
            RoomView clicked = roomViews.FirstOrDefault(x => Inside(source, x.NameLabel));
            if (clicked == null) return;
            Room next = clicked.Room;
            e.Handled = true;
            Dispatcher.BeginInvoke(new Action(delegate
            {
                RoomView view = roomViews.FirstOrDefault(y => y.Room == next);
                if (view != null) view.BeginRename();
            }), DispatcherPriority.Loaded);
        }

        static bool Inside(DependencyObject d, DependencyObject parent)
        {
            for (; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                if (d == parent) return true;
            return false;
        }

        // the black-and-white look on or off: the rooms are built again in the new colours
        void SetMono(bool on)
        {
            Plan.Mono = on;
            Tone.Mono = on;
            root.Background = PaperBrush();
            Rebuild();
            axis.InvalidateVisual();
            Save();
            SetStatus(on ? "흑백 톤으로 바꿨어요  ·  캐릭터와 고양이는 그대로 컬러예요" : "다시 알록달록한 색으로 돌아왔어요");
        }

        // Settings from the team's starting plan that everybody should have, also those who started long ago or came by an
        // update: the address where the notes are kept together.
        void AdoptTeamSettings()
        {
            if (snapshotPath != null && !App.SelfTest) return;
            if (snapshotPath == null) Store.KeepStarter();
            Plan team = Store.Starter();
            if (team == null) return;
            if (team.Visitor.Length > 0 && Plan.Visitor.Length == 0) { Plan.Visitor = team.Visitor; Plan.VisitTo = team.VisitTo; Save(); }
            if (team.RideHome.Length > 0 && Plan.RideHome.Length == 0) { Plan.RideHome = team.RideHome; Plan.RideAt = team.RideAt; Plan.CatName = team.CatName; Save(); }
            if (team.UpdateShare.Length > 0 && Plan.UpdateShare != team.UpdateShare) { Plan.UpdateShare = team.UpdateShare; Updater.Share = Plan.UpdateShare; Save(); }
            if (team.NoteShare.Length == 0) return;
            bool teamFolder = !Notes.IsWeb(team.NoteShare);
            bool adopt = Plan.NoteShare.Length == 0
                || (teamFolder && (Plan.NoteShare != team.NoteShare || (team.NoteKey.Length > 0 && Plan.NoteKey != team.NoteKey)))     // the team moved its notes to a server folder
                || (Notes.IsWeb(team.NoteShare) && !Notes.IsWeb(Plan.NoteShare) && Plan.NoteKey.Length == 0);
            if (!adopt) return;
            Plan.NoteShare = team.NoteShare;
            if (team.NoteKey.Length > 0) Plan.NoteKey = team.NoteKey;
            Notes.Key = Plan.NoteKey;
            Save();
        }

        // ---------------------------------------------------------- notes on the characters
        DispatcherTimer noteTimer;
        bool noteReading;
        string noteError;

        string NotePath { get { return Notes.PathFor(Plan.NoteShare); } }

        public bool IsMe(Person who) { return Plan.Me.Length > 0 && string.Equals((who.Name ?? "").Trim(), Plan.Me, StringComparison.OrdinalIgnoreCase); }

        void WriteNote(Person who)
        {
            if (Plan.Me.Length == 0) AskMe(false);
            if (!IsMe(who))
            {
                SetStatus(Plan.Me.Length == 0 ? "한마디는 내 캐릭터에만 남길 수 있어요  ·  … → 동료 캐릭터 → 내 캐릭터 고르기"
                    : "한마디는 내 캐릭터(" + Plan.Me + ")에만 남길 수 있어요");
                return;
            }
            string now;
            people.Notes.TryGetValue((who.Name ?? "").Trim(), out now);
            string[] res = FormDialog.Ask(this, who.Name + "에게 한마디  ·  1시간 동안 떠 있어요", new[] { "한마디 (" + Notes.MaxLength + "자까지, 비우면 지워요)" }, new[] { now ?? "" }, -1);
            if (res == null) return;
            PostNote(who, res[0]);
        }

        void PostNote(Person who, string words)
        {
            string text = Notes.Clean(words), path = NotePath, name = who.Name;
            ShowToday();
            // show it here at once; the file (perhaps on a server) is written in the background
            if (text.Length > 0) people.Notes[name.Trim()] = text; else people.Notes.Remove(name.Trim());
            people.InvalidateVisual();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string err = null;
                try { Notes.Write(path, name, text, DateTime.UtcNow); }
                catch (Exception ex) { err = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (err != null) SetStatus("한마디를 저장하지 못했어요: " + err);
                    else SetStatus(text.Length == 0 ? name + "의 한마디를 지웠어요"
                        : name + "에게 한마디를 남겼어요  ·  1시간 동안 떠 있어요" + (Plan.NoteShare.Length > 0 ? " (같이 보는 모두에게 보여요)" : ""));
                }));
            });
        }

        // reads the notes file in the background (a server can be slow or away) and shows what is in it
        void ReadNotes()
        {
            if (noteReading) return;
            noteReading = true;
            string path = NotePath;
            if (noteTimer != null)
            {
                TimeSpan every = TimeSpan.FromSeconds(Notes.IsWeb(Plan.NoteShare) ? 60 : 3);
                if (noteTimer.Interval != every) noteTimer.Interval = every;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                Dictionary<string, string> got = null;
                string err = null;
                try { got = Notes.Read(path, DateTime.UtcNow); }
                catch (Exception ex) { err = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    noteReading = false;
                    noteError = err;
                    if (got == null || path != NotePath) return;
                    CheckVisitCall(got);
                    people.Notes = got;
                    ShowToday();
                    people.InvalidateVisual();
                }));
            });
        }

        void StartNotes()
        {
            ReadNotes();
            if (noteTimer != null) return;
            noteTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            noteTimer.Tick += delegate { ReadNotes(); };
            noteTimer.Start();
        }

        // "call her now" goes to everybody: a mark kept with the notes (where everybody reads them every few seconds)
        public const string VisitMark = "@visit";
        long visitSeen = -1;          // the newest call already acted on (UTC ticks); -1 until the first reading

        void CallVisitor()
        {
            long now = DateTime.UtcNow.Ticks;
            visitSeen = now;
            people.ForceVisit();
            SetStatus(Plan.Visitor + "가 " + Plan.VisitTo + "에게 놀러 와요" + (Plan.NoteShare.Length > 0 ? "  ·  모두의 화면에 보여요" : ""));
            if (Plan.NoteShare.Length == 0) return;
            string path = NotePath;
            ThreadPool.QueueUserWorkItem(delegate { try { Notes.Write(path, VisitMark, now.ToString(CultureInfo.InvariantCulture), DateTime.UtcNow); } catch { } });
        }

        void CheckVisitCall(Dictionary<string, string> got)
        {
            string v;
            long ticks;
            bool has = got.TryGetValue(VisitMark, out v) && long.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks);
            if (!has) { if (visitSeen < 0) visitSeen = 0; return; }
            ticks = long.Parse(v, CultureInfo.InvariantCulture);
            got.Remove(VisitMark);
            if (visitSeen < 0) { visitSeen = ticks; return; }         // a call from before this launcher started: not shown again
            if (ticks <= visitSeen) return;
            visitSeen = ticks;
            if ((DateTime.UtcNow - new DateTime(ticks, DateTimeKind.Utc)).TotalMinutes < 2 && !people.Visiting) people.ForceVisit();
        }

        // the box in the header: my character's note now (unless it is being typed in)
        void ShowToday()
        {
            if (today == null || today.IsKeyboardFocusWithin) return;
            string now = null;
            if (Plan.Me.Length > 0) people.Notes.TryGetValue(Plan.Me, out now);
            today.Text = now ?? "";
            todayClear.Visibility = string.IsNullOrEmpty(now) ? Visibility.Collapsed : Visibility.Visible;
            todayHint.Text = Plan.Me.Length > 0 ? "오늘의 한마디  ·  " + Plan.Me : "오늘의 한마디  ·  누르고 내 캐릭터 고르기";
        }

        void SayToday(string words)
        {
            if (Plan.Me.Length == 0) AskMe(false);
            Person me = Plan.People.FirstOrDefault(IsMe);
            if (me == null) { SetStatus("한마디를 남기려면 먼저 내 캐릭터를 골라 주세요"); ShowToday(); return; }
            PostNote(me, words);
        }

        // "who are you?": the character that is me. At the first start (and once for those who came by an update).
        void AskMe(bool atStart)
        {
            if (Plan.People.Count == 0) return;
            string pick = MeDialog.Ask(this, Plan.People.Select(x => x.Name).ToList(), Plan.Me, atStart);
            Plan.MeAsked = true;
            if (pick != null) Plan.Me = pick;
            Save();
            ShowToday();
            if (pick != null) SetStatus(pick.Length > 0 ? "내 캐릭터는 " + pick + "  ·  캐릭터를 누르면 한마디를 남길 수 있어요" : "내 캐릭터를 비웠어요");
        }

        void EditNoteShare()
        {
            string[] res = FormDialog.Ask(this, "한마디 같이 보기", new[] { "모두가 쓰는 서버 폴더나 웹 앱 주소 (비우면 이 PC에만)" }, new[] { Plan.NoteShare }, -1);
            if (res == null) return;
            Plan.NoteShare = res[0].Trim();
            Save();
            people.Notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            people.InvalidateVisual();
            ReadNotes();
            SetStatus(Plan.NoteShare.Length == 0 ? "한마디는 이 PC에만 남아요" : Notes.IsWeb(Plan.NoteShare) ? "한마디를 웹 주소로 주고받아요" : "한마디를 이 폴더에 두고 같이 봐요: " + Plan.NoteShare);
        }

        // for the self-test: a click, and a key, the way the handlers get them
        static void Click(UIElement on)
        {
            foreach (RoutedEvent ev in new[] { UIElement.MouseLeftButtonDownEvent, UIElement.MouseLeftButtonUpEvent })
                on.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = ev });
        }

        static void Press(UIElement on, Key key)
        {
            on.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(on), Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }

        static void SavePng(FrameworkElement fe, string path)
        {
            int w = (int)fe.ActualWidth, h = (int)fe.ActualHeight;
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(fe);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
        }

        void Snapshot()
        {
            try
            {
                if (App.ShotKind != Gather.None)
                {
                    // --lunch, --coffee, --study: the picture shows everybody at the table
                    people.ShowLunch(true, App.ShotKind);
                    UpdateLayout();
                }
                SavePng(root, snapshotPath);
                if (App.ShotKind != Gather.None)
                {
                    people.ShowLunch(false);
                    UpdateLayout();
                }
                if (App.SelfTest) RunSelfTest();
                if (App.UpdateNow)
                {
                    // checks the updater without showing a window: update.txt beside the picture says what happened
                    var sb = new StringBuilder();
                    sb.AppendLine("version=" + Updater.Text(Updater.Current));
                    FetchUpdate(sb);
                    File.WriteAllText(IOPath.Combine(IOPath.GetDirectoryName(snapshotPath), "update.txt"), sb.ToString(), Encoding.UTF8);
                }
            }
            finally { Close(); }
        }

        // Exercises the code paths that a still picture cannot show (only with --selftest).
        void RunSelfTest()
        {
            string dir = IOPath.GetDirectoryName(snapshotPath);
            var log = new StringBuilder();
            Action<string, Action> step = delegate(string name, Action a)
            {
                try { a(); log.AppendLine("ok   " + name); }
                catch (Exception ex) { log.AppendLine("FAIL " + name + ": " + ex); }
            };
            step("room menu", delegate { ShowRoomMenu(roomViews[0]); int c = lastMenu.Items.Count; lastMenu.IsOpen = false; if (c < 10) throw new Exception("items " + c); });
            step("item menu", delegate { ShowItemMenu(roomViews[0], roomViews[0].TileList[0]); lastMenu.IsOpen = false; });
            step("main menu", delegate { ShowMainMenu(); lastMenu.IsOpen = false; });
            step("dialog", delegate
            {
                FormDialog d = FormDialog.Create(this, "폴더 추가", new[] { "이름 (비워 두면 폴더 이름)", "경로" }, new[] { "", "\\\\192.168.0.10\\공유폴더" }, 1);
                d.Show();
                d.UpdateLayout();
                SavePng((FrameworkElement)VisualTreeHelper.GetChild(d, 0), IOPath.Combine(dir, "dialog.png"));
                d.Close();
            });
            step("rename", delegate
            {
                UpdateLayout();
                RoomView rv = roomViews[0];
                Room room = rv.Room;
                string old = room.Name, lunchWas = Plan.LunchRoom;
                var sitter = new Person { Name = "자리", Room = old };
                Plan.People.Add(sitter);
                Plan.LunchRoom = old;
                try
                {
                    // the name is what the mouse finds where it is drawn, and a click on it opens a box to type in
                    Point at = rv.NameLabel.TranslatePoint(new Point(10, rv.NameLabel.ActualHeight / 2), root);
                    DependencyObject hit = root.InputHitTest(at) as DependencyObject;
                    while (hit != null && hit != rv.NameLabel) hit = hit is Visual ? VisualTreeHelper.GetParent(hit) : LogicalTreeHelper.GetParent(hit);
                    if (hit == null) throw new Exception("a click at " + at + " does not land on the room's name");
                    Click(rv.NameLabel);
                    if (rv.NameEditor == null || rv.NameEditor.Text != old || rv.NameLabel.IsVisible) throw new Exception("the click did not open a box with the name in it");
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "rename.png"));
                    rv.NameEditor.Text = "  새 이름  ";
                    Press(rv.NameEditor, Key.Enter);
                    if (rv.NameEditor != null || room.Name != "새 이름" || !rv.NameLabel.IsVisible) throw new Exception("Enter did not take the name: '" + room.Name + "'");
                    if (sitter.Room != "새 이름" || Plan.LunchRoom != "새 이름") throw new Exception("whoever sat there did not follow: '" + sitter.Room + "', lunch in '" + Plan.LunchRoom + "'");
                    Rebuild();
                    UpdateLayout();
                    rv = roomViews[0];
                    if (rv.Room != room) throw new Exception("the room moved");
                    // Esc leaves the name alone, and so does an empty box
                    Click(rv.NameLabel);
                    rv.NameEditor.Text = "다른 이름";
                    Press(rv.NameEditor, Key.Escape);
                    if (rv.NameEditor != null || room.Name != "새 이름") throw new Exception("Esc changed the name to '" + room.Name + "'");
                    Click(rv.NameLabel);
                    rv.NameEditor.Text = "   ";
                    Press(rv.NameEditor, Key.Enter);
                    if (rv.NameEditor != null || room.Name != "새 이름") throw new Exception("an empty name was taken");
                    // a click anywhere else keeps what was typed; a click in the box itself is only a click in the box
                    Click(rv.NameLabel);
                    rv.NameEditor.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
                    if (rv.NameEditor == null) throw new Exception("a click in the box closed it");
                    rv.NameEditor.Text = "딴 데 누름";
                    roomViews[1].RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
                    if (rv.NameEditor != null || room.Name != "딴 데 누름" || sitter.Room != "딴 데 누름") throw new Exception("a click somewhere else did not keep the name: '" + room.Name + "'");
                    Rebuild();
                    UpdateLayout();
                    rv = roomViews[0];
                    // a click on another room's name keeps this one and opens that one
                    Room second = roomViews[1].Room;
                    Click(rv.NameLabel);
                    rv.NameEditor.Text = "옆 방 이름 누름";
                    var onName = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent };
                    roomViews[1].NameLabel.RaiseEvent(onName);
                    if (rv.NameEditor != null || room.Name != "옆 방 이름 누름" || !onName.Handled) throw new Exception("a click on the next room's name did not keep this one: '" + room.Name + "'");
                    Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ContextIdle);      // the plan is drawn again, then the other name opens
                    RoomView other = roomViews.FirstOrDefault(x => x.Room == second);
                    if (other == null || other.NameEditor == null || other.NameEditor.Text != second.Name || roomViews.Count(x => x.NameEditor != null) != 1)
                        throw new Exception("the next room's name did not open");
                    Press(other.NameEditor, Key.Escape);
                    Rebuild();
                    UpdateLayout();
                    rv = roomViews[0];
                    // the box takes the keyboard as it opens, and the keyboard going elsewhere keeps what was typed, too
                    Click(rv.NameLabel);
                    bool typing = rv.NameEditor.IsKeyboardFocused;
                    log.AppendLine("     the box a name is typed in has the keyboard: " + typing + ", with '" + rv.NameEditor.SelectedText + "' selected");
                    if (typing)
                    {
                        rv.NameEditor.Text = "딴 데로 감";
                        Keyboard.ClearFocus();
                        if (rv.NameEditor != null || room.Name != "딴 데로 감") throw new Exception("the keyboard going elsewhere did not keep the name: '" + room.Name + "'");
                        Rebuild();
                        UpdateLayout();
                        rv = roomViews[0];
                    }
                    else Press(rv.NameEditor, Key.Escape);
                    if (!NameRoom(room, old) || NameRoom(room, old) || room.Name != old || sitter.Room != old || Plan.LunchRoom != old) throw new Exception("could not change it back");
                }
                finally
                {
                    Plan.People.Remove(sitter);
                    Plan.LunchRoom = lunchWas;
                    people.SetLunch(Plan.Lunch, Plan.LunchRoom);
                    Rebuild();
                    UpdateLayout();
                }
            });
            step("names", delegate
            {
                var all = new List<Room>();
                foreach (Row row in Plan.Rows) all.AddRange(row.Rooms);
                if (all.Count < 2 || all[0].Name == all[1].Name) throw new Exception("needs two rooms with different names");
                foreach (bool first in new[] { true, false })
                {
                    var sheet = new NamesDialog(this, Plan, first);
                    sheet.Show();
                    sheet.UpdateLayout();
                    SavePng((FrameworkElement)VisualTreeHelper.GetChild(sheet, 0), IOPath.Combine(dir, first ? "welcome.png" : "names.png"));
                    string[] shown = sheet.Read();
                    sheet.Close();
                    if (shown.Length != all.Count) throw new Exception(shown.Length + " boxes for " + all.Count + " rooms");
                    for (int i = 0; i < shown.Length; i++) if (shown[i] != all[i].Name.Trim()) throw new Exception("box " + i + " says '" + shown[i] + "'");
                }
                // two rooms swap names: whoever sat in one stays in that room, and the lunch table stays where it was
                string nameA = all[0].Name, nameB = all[1].Name, lunchWas = Plan.LunchRoom;
                var sitter = new Person { Name = "자리", Room = nameA };
                Plan.People.Add(sitter);
                Plan.LunchRoom = nameB;
                try
                {
                    string[] names = all.Select(x => x.Name).ToArray();
                    names[0] = nameB;
                    names[1] = " " + nameA + " ";
                    if (RenameRooms(all, names) != 2 || all[0].Name != nameB || all[1].Name != nameA) throw new Exception("swap: '" + all[0].Name + "' / '" + all[1].Name + "'");
                    if (sitter.Room != nameB || Plan.LunchRoom != nameA) throw new Exception("after the swap: sits in '" + sitter.Room + "', lunch in '" + Plan.LunchRoom + "'");
                    names[0] = nameA;
                    names[1] = nameB;
                    if (RenameRooms(all, names) != 2 || sitter.Room != nameA || Plan.LunchRoom != nameB) throw new Exception("swapping back");
                    names[0] = "";
                    if (RenameRooms(all, names) != 0 || all[0].Name != nameA) throw new Exception("an empty name must leave the room alone");
                }
                finally
                {
                    Plan.People.Remove(sitter);
                    Plan.LunchRoom = lunchWas;
                    people.SetLunch(Plan.Lunch, Plan.LunchRoom);
                }
            });
            step("add path", delegate
            {
                Room r = Plan.Rows[0].Rooms[0];
                int before = r.Items.Count;
                if (!AddPath(r, "\\\\server\\share\\테스트 \"폴더\" 끝", 1)) throw new Exception("not added");
                if (AddPath(r, "\\\\SERVER\\share\\테스트 \"폴더\" 끝", -1)) throw new Exception("duplicate added");
                if (r.Items.Count != before + 1 || r.Items[1].Name != "테스트 \"폴더\" 끝") throw new Exception("wrong place/name: " + r.Items[1].Name);
            });
            step("save/load round trip", delegate
            {
                string keep = Store.FilePath;
                try
                {
                    Store.FilePath = IOPath.Combine(dir, "roundtrip.json");
                    Store.Save(Plan);
                    Store.Save(Plan);
                    Plan q = Store.Load();
                    if (q.Rows.Count != Plan.Rows.Count || q.Title != Plan.Title) throw new Exception("rows/title differ");
                    for (int r = 0; r < q.Rows.Count; r++)
                        for (int m = 0; m < q.Rows[r].Rooms.Count; m++)
                        {
                            Room a = Plan.Rows[r].Rooms[m], b = q.Rows[r].Rooms[m];
                            if (a.Name != b.Name || a.Color != b.Color || a.Decor != b.Decor || a.Items.Count != b.Items.Count) throw new Exception("room differs: " + a.Name);
                            for (int i = 0; i < a.Items.Count; i++)
                                if (a.Items[i].Name != b.Items[i].Name || a.Items[i].Path != b.Items[i].Path) throw new Exception("item differs: " + a.Items[i].Path + " vs " + b.Items[i].Path);
                        }
                }
                finally { Store.FilePath = keep; }
            });
            step("room ops", delegate
            {
                int views = roomViews.Count;
                Row row = Plan.Rows[1];
                Room room = row.Rooms[row.Rooms.Count - 1];
                MoveRoomToRow(row, room, 0);
                if (Plan.Rows[0].Rooms[Plan.Rows[0].Rooms.Count - 1] != room) throw new Exception("move failed");
                var nr = new Row();
                nr.Rooms.Add(new Room { Name = "창고", Color = "sage", Decor = "plant" });
                Plan.Rows.Add(nr);
                Rebuild();
                UpdateLayout();
                if (roomViews.Count != views + 1) throw new Exception("room views " + roomViews.Count);
            });
            step("split/merge", delegate
            {
                Row row = Plan.Rows[0];
                Room room = row.Rooms[0];
                int rooms = row.Rooms.Count, items = room.Items.Count;
                string name = room.Name;
                List<string> names = SplitDialog.ParseNames(" 1팀 / 2팀,3팀 / 2팀 ");
                if (names.Count != 3 || names[1] != "2팀") throw new Exception("names " + string.Join("|", names));
                var sd = new SplitDialog(this, room);
                sd.Show();
                sd.UpdateLayout();
                SavePng((FrameworkElement)VisualTreeHelper.GetChild(sd, 0), IOPath.Combine(dir, "split.png"));
                sd.Close();
                var assign = new int[items];
                for (int i = 0; i < items; i++) assign[i] = i % 3;
                List<Room> parts = SplitRoom(row, room, names, assign);
                if (row.Rooms.Count != rooms + 2 || parts.Sum(p => p.Items.Count) != items || parts[1].Items.Count != (items + 1) / 3) throw new Exception("split counts");
                if (parts[0].Color == parts[1].Color || parts[1].Name != "2팀") throw new Exception("split look");
                MergeInto(row, parts[0], parts[1]);
                MergeInto(row, parts[0], parts[2]);
                if (row.Rooms.Count != rooms || parts[0].Items.Count != items) throw new Exception("merge counts");
                parts[0].Name = name;
                Rebuild();
                UpdateLayout();
            });
            step("checklist", delegate
            {
                int before = Plan.Todo.Count;
                bool shown = Plan.TodoShown;
                Plan.TodoShown = true;
                ApplyTodo();
                todo.Add("  도면 검토  ");
                todo.Add("회의록 정리");
                todo.Add("   ");
                if (Plan.Todo.Count != before + 2 || Plan.Todo[before].Text != "도면 검토") throw new Exception("add");
                todo.Toggle(Plan.Todo[before]);
                if (!Plan.Todo[before].Done) throw new Exception("toggle");
                string keep = Store.FilePath;
                try
                {
                    Store.FilePath = IOPath.Combine(dir, "todo.json");
                    Store.Save(Plan);
                    Plan q = Store.Load();
                    if (q.Todo.Count != Plan.Todo.Count || !q.Todo[before].Done || q.Todo[before + 1].Text != "회의록 정리" || q.Todo[before + 1].Done || !q.TodoShown) throw new Exception("round trip");
                }
                finally { Store.FilePath = keep; }
                UpdateLayout();
                UpdateAxis();
                SavePng(root, IOPath.Combine(dir, "checklist.png"));
                todo.Remove(Plan.Todo[before + 1]);
                todo.Remove(Plan.Todo[before]);
                if (Plan.Todo.Count != before) throw new Exception("remove");
                Plan.TodoShown = shown;
                ApplyTodo();
                UpdateLayout();
            });
            step("layout", delegate
            {
                for (int n = LayoutDialog.MinRooms; n <= LayoutDialog.MaxRooms; n++)
                {
                    List<int[]> shapes = LayoutDialog.Shapes(n);
                    if (shapes.Count == 0 || shapes.Any(x => x.Sum() != n || x.Length > 3 || x.Any(k => k < 1 || k > 5))) throw new Exception("shapes for " + n);
                }
                string keep = Store.FilePath;
                Store.FilePath = IOPath.Combine(dir, "layout.json");
                Store.Save(Plan);
                try
                {
                    var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    int items = 0, rooms = RoomCount;
                    foreach (Row r in Plan.Rows) foreach (Room x in r.Rooms) foreach (Item it in x.Items) { paths.Add(it.Path); items++; }
                    Room first = Plan.Rows[0].Rooms[0];

                    int diff = ApplyLayout(new[] { 2, 1 });
                    int left = Plan.Rows.Sum(r => r.Rooms.Sum(x => x.Items.Count));
                    if (diff != 3 - rooms || Plan.Rows.Count != 2 || Plan.Rows[0].Rooms.Count != 2 || Plan.Rows[1].Rooms.Count != 1 || Plan.Rows[0].Rooms[0] != first) throw new Exception("shrink");
                    if (left > items || left < paths.Count) throw new Exception("folders lost: " + items + " -> " + left + " (" + paths.Count + " different)");

                    diff = ApplyLayout(new[] { 4, 3, 3 });
                    var all = new List<Room>();
                    foreach (Row r in Plan.Rows) all.AddRange(r.Rooms);
                    if (diff != 7 || Plan.Rows.Count != 3 || all.Count != 10 || all.Select(x => x.Name).Distinct().Count() != 10 || all[0] != first) throw new Exception("grow");
                    if (Plan.Rows.Sum(r => r.Rooms.Sum(x => x.Items.Count)) != left) throw new Exception("grow moved folders");
                    Rebuild();
                    UpdateLayout();
                    if (roomViews.Count != 10) throw new Exception("views " + roomViews.Count);
                    if (CanAddRooms(1) || !CanRemoveRoom()) throw new Exception("limits");
                    var ld = new LayoutDialog(this, all, new[] { 4, 3, 3 });
                    ld.Show();
                    ld.UpdateLayout();
                    SavePng((FrameworkElement)VisualTreeHelper.GetChild(ld, 0), IOPath.Combine(dir, "layout.png"));
                    ld.Close();
                    UpdateAxis();
                    SavePng(root, IOPath.Combine(dir, "layout-10.png"));
                }
                finally
                {
                    Plan = Store.Load();
                    Store.FilePath = keep;
                    Rebuild();
                    ApplyPeople();
                    ApplyTodo();
                    UpdateLayout();
                    SetStatus(null);
                }
            });
            step("opacity", delegate
            {
                SetWindowAlpha(0.8);
                int a80 = Native.GetAlpha(hwnd);
                SetWindowAlpha(1);
                int a100 = Native.GetAlpha(hwnd);
                if (a80 != 204 || a100 != 255) throw new Exception("alpha " + a80 + " / " + a100);
            });
            step("updater", delegate
            {
                Updater.Info u = Updater.Parse("\uFEFF1.0.12\r\nABCDEF\r\n고양이 추가\r\n");
                if (u == null || u.Version != new Version(1, 0, 12, 0) || u.Tag != "v1.0.12" || u.Sha256 != "abcdef" || u.Notes != "고양이 추가") throw new Exception("parse");
                if (Updater.Parse("<html>") != null || Updater.Parse("1.0.x") != null || Updater.Parse("") != null) throw new Exception("junk accepted");
                string exe = IOPath.Combine(dir, "swap-test.exe"), fresh = exe + ".new";
                File.WriteAllBytes(exe, new byte[30000]);
                var data = new byte[40000];
                data[0] = 0x4D; data[1] = 0x5A; data[77] = 9;
                File.WriteAllBytes(fresh, data);
                bool refused = false;
                try { Updater.Swap(exe, fresh, "00"); } catch { refused = true; }
                if (!refused || File.Exists(fresh) || new FileInfo(exe).Length != 30000) throw new Exception("bad hash accepted");
                File.WriteAllBytes(fresh, data);
                Updater.Swap(exe, fresh, Updater.Hash(fresh).ToUpperInvariant());
                if (new FileInfo(exe).Length != 40000 || !File.Exists(exe + ".old") || File.Exists(fresh)) throw new Exception("swap");
                File.Delete(exe);
                File.Delete(exe + ".old");
                log.AppendLine("     version " + Updater.Text(Updater.Current) + (Updater.IsDev ? " (dev build)" : ""));
                ShowUpdate(new Updater.Info { Version = new Version(9, 9, 9, 0), Tag = "v9.9.9", Notes = "화면 확인용 안내" });
            });
            step("people", delegate
            {
                UpdateLayout();
                UpdateAxis();
                CatMap map = cat.Map;
                if (map == null || !map.Valid || map.Seats.Count != map.Rooms.Count || map.Names.Count != map.Rooms.Count) throw new Exception("no map");
                var smoker = new Person { Name = "테스트", Outfit = "vest", Glasses = true, Break = "smoke", BreakEvery = 60, BreakFor = 5 };
                var roamer = new Person { Name = "산책", Outfit = "padding", Hair = "long", Item = "lunchbag", Habit = "wander", Break = "none" };
                var petter = new Person { Name = "단발", Hair = "bob", Break = "cat,coffee", BreakEvery = 60, BreakFor = 3 };
                var a = new PersonSim(smoker, 0, 5);
                var b = new PersonSim(roamer, 1, 6);
                var c3 = new PersonSim(petter, 2, 8);
                var kitty = new CatLayer(12);
                kitty.SetMap(map);
                kitty.Active = true;
                DateTime now = new DateTime(2026, 1, 5, 9, 0, 0);
                double outA = 0, outB = 0, walkA = 0, walkB = 0, pet = 0, sip = 0;
                var seen = new HashSet<string>();
                Rect world = new Rect(map.OutsideX - 30, map.Plan.Top - 40, map.Plan.Width + 80, map.Plan.Height + 90);
                for (int i = 0; i < 3 * 3600 * 20; i++)
                {
                    kitty.Step(0.05, null);
                    a.Step(0.05, now, map, kitty, false);
                    b.Step(0.05, now, map, kitty, false);
                    c3.Step(0.05, now, map, kitty, false);
                    now = now.AddSeconds(0.05);
                    if (c3.ModeName == "Pet") pet += 0.05;
                    if (c3.ModeName == "Sip") sip += 0.05;
                    if (double.IsNaN(c3.Pos.X) || !world.Contains(c3.Pos) || !map.Walkable(kitty.Pos)) throw new Exception("lost at step " + i + ": " + c3.Pos + " / cat " + kitty.Pos);
                    seen.Add(a.ModeName);
                    if (a.ModeName == "Out") outA += 0.05;
                    if (b.ModeName == "Out") outB += 0.05;
                    if (a.ModeName == "Walk") walkA += 0.05;
                    if (b.ModeName == "Walk") walkB += 0.05;
                    if (double.IsNaN(a.Pos.X) || double.IsNaN(b.Pos.Y) || !world.Contains(a.Pos) || !world.Contains(b.Pos)) throw new Exception("lost at step " + i + ": " + a.Pos + " / " + b.Pos);
                }
                log.AppendLine("     3 h: smoker outside " + (int)outA + " s, walking " + (int)walkA + " s; roamer outside " + (int)outB + " s, walking " + (int)walkB + " s; third one with the cat " + (int)pet + " s, coffee " + (int)sip + " s");
                if (outA < 3 * 170 || outA > 3 * 300 + 2) throw new Exception("smoke breaks took " + outA + " s");
                if (outB != 0 || walkB < walkA * 1.2) throw new Exception("roamer");
                if (walkA < 60 || walkA > 3 * 3600 * 0.25) throw new Exception("the one with a desk walks " + walkA + " s in three hours");
                if (sip < 200 || sip > 2 * 180 + 4 || pet < 30 || pet > 180 + 4) throw new Exception("cat " + pet + " s, coffee " + sip + " s");
                if (PersonSim.KindAt(petter, new DateTime(2026, 1, 5, 10, 51, 0)) != "cat" || PersonSim.KindAt(petter, new DateTime(2026, 1, 5, 11, 51, 0)) != "coffee" || PersonSim.KindAt(smoker, now) != "smoke") throw new Exception("turns");
                if (!seen.Contains("Desk") || !seen.Contains("Walk") || !seen.Contains("Visit")) throw new Exception("modes " + string.Join(",", seen));
                // every hour one break of BreakFor minutes, in one piece; the roamer never goes
                for (int hr = 9; hr < 18; hr++)
                {
                    int inside = 0, starts = 0;
                    bool was = false;
                    for (int sec = 0; sec < 3600; sec += 15)
                    {
                        DateTime at = new DateTime(2026, 1, 5, hr, 0, 0).AddSeconds(sec);
                        bool on = PersonSim.InBreak(smoker, at);
                        if (on) inside++;
                        if (on && !was) starts++;
                        was = on;
                        if (PersonSim.InBreak(roamer, at)) throw new Exception("the roamer took a break");
                    }
                    if (starts != 1 || inside != 20) throw new Exception("break clock at " + hr + ": " + starts + " breaks, " + inside / 4.0 + " min");
                }

                string keep = Store.FilePath;
                try
                {
                    Store.FilePath = IOPath.Combine(dir, "people.json");
                    Plan.People.Add(roamer);
                    Store.Save(Plan);
                    Plan q = Store.Load();
                    Person r = q.People[q.People.Count - 1];
                    if (q.People.Count != Plan.People.Count || r.Name != "산책" || r.Outfit != "padding" || r.Hair != "long" || r.Item != "lunchbag" || r.Habit != "wander" || r.Break != "none") throw new Exception("people round trip");
                    if (PersonSim.Kinds(new Person { Break = "Cat, coffee/cat" }).Count != 2 || PersonSim.Kinds(r).Count != 0) throw new Exception("kinds");
                }
                finally
                {
                    Plan.People.Remove(roamer);
                    Store.FilePath = keep;
                }
                var pd = new PersonDialog(this, petter, map.Names, false);
                pd.Show();
                pd.UpdateLayout();
                SavePng((FrameworkElement)VisualTreeHelper.GetChild(pd, 0), IOPath.Combine(dir, "person-dialog.png"));
                pd.Close();
                PersonArt.SaveSheet(IOPath.Combine(dir, "people.png"));
                PersonArt.SavePair(IOPath.Combine(dir, "smoke-together.png"));
            });
            step("lunch", delegate
            {
                int f, u;
                if (!LunchSpot.ParseSpan("11:30-12:00", out f, out u) || f != 690 || u != 720) throw new Exception("span");
                if (!LunchSpot.ParseSpan(" 12시 ~ 13시 30분 ", out f, out u) || f != 720 || u != 810) throw new Exception("span in words " + f + " " + u);
                if (!LunchSpot.ParseSpan("1130-1200", out f, out u) || f != 690 || u != 720) throw new Exception("span without colons");
                if (LunchSpot.ParseSpan("", out f, out u) || LunchSpot.ParseSpan("25:00-26:00", out f, out u) || LunchSpot.ParseSpan("12:00-12:00", out f, out u) || LunchSpot.ParseSpan("점심", out f, out u)) throw new Exception("bad span taken");
                if (LunchSpot.TimeText(690) != "11:30" || LunchSpot.TimeText(545) != "9:05") throw new Exception("time text");
                if (!LunchSpot.On(690, 720, new DateTime(2026, 1, 5, 11, 30, 0)) || LunchSpot.On(690, 720, new DateTime(2026, 1, 5, 12, 0, 0)) || !LunchSpot.On(1380, 60, new DateTime(2026, 1, 5, 0, 30, 0))) throw new Exception("clock");

                UpdateLayout();
                UpdateAxis();
                CatMap map = cat.Map;
                if (map == null || !map.Valid || map.Floor.Count != map.Rooms.Count) throw new Exception("no map");
                Person[] folk =
                {
                    new Person { Name = "조끼", Outfit = "vest", Glasses = true, Break = "smoke", BreakEvery = 60, BreakFor = 5 },
                    new Person { Name = "도시락", Outfit = "padding", Hair = "long", Item = "lunchbag", Habit = "wander", Break = "none" },
                    new Person { Name = "단발", Hair = "bob", Break = "cat,coffee", BreakEvery = 60, BreakFor = 3 },
                    new Person { Name = "파마", Outfit = "vest", Hair = "perm", Color = "카키", Break = "smoke", BreakEvery = 60, BreakFor = 5 },
                    new Person { Name = "막내", Outfit = "hoodie", Break = "walk", BreakEvery = 30, BreakFor = 4 },
                };
                var sims = new List<PersonSim>();
                for (int i = 0; i < folk.Length; i++) sims.Add(new PersonSim(folk[i], i, 40 + i));
                sims[3].OutRank = 1;
                sims[4].OutRank = 2;
                foreach (PersonSim x in sims) x.OutMates = 3;
                LunchSpot spot = LunchSpot.Make(map, sims, "");
                if (spot == null || spot.Seats.Count != sims.Count || spot.Room < 0 || spot.Room >= map.Rooms.Count || !spot.Boxed[1] || spot.Boxed[0]) throw new Exception("no table");
                for (int i = 0; i < sims.Count; i++)
                    for (int k = i + 1; k < sims.Count; k++)
                        if ((spot.Seats[i] - spot.Seats[k]).Length < 40) throw new Exception("seats " + i + " and " + k + " too close");
                string named = map.Names[map.Rooms.Count - 1];
                if (LunchSpot.Make(map, sims, " " + named.ToUpperInvariant() + " ").Room != map.Names.FindIndex(x => string.Equals(x.Trim(), named.Trim(), StringComparison.OrdinalIgnoreCase))) throw new Exception("room by name");
                foreach (PersonSim x in sims) x.Lunch = spot;

                var kitty = new CatLayer(14);
                kitty.SetMap(map);
                kitty.Active = true;
                DateTime now = new DateTime(2026, 1, 5, 11, 20, 0);
                var ate = new double[sims.Count];
                double seated = -1, cleared = -1;
                Rect world = new Rect(map.OutsideX - 30, map.Plan.Top - 40, map.Plan.Width + 80, map.Plan.Height + 90);
                for (int i = 0; i < 55 * 60 * 20; i++)       // 11:20 to 12:15
                {
                    bool on = LunchSpot.On(690, 720, now);
                    kitty.Step(0.05, null);
                    int at = 0, busy = 0;
                    for (int k = 0; k < sims.Count; k++)
                    {
                        PersonSim x = sims[k];
                        x.Step(0.05, now, map, kitty, on);
                        if (double.IsNaN(x.Pos.X) || double.IsNaN(x.Pos.Y) || !world.Contains(x.Pos)) throw new Exception(x.Who.Name + " lost at step " + i + ": " + x.Pos);
                        if (x.ModeName == "Lunch")
                        {
                            at++;
                            ate[k] += 0.05;
                            if ((x.Pos - spot.Seats[k]).Length > 0.5) throw new Exception(x.Who.Name + " is not on the seat");
                        }
                        if (x.AtLunch) busy++;
                        if (!on && now.Hour == 11 && x.AtLunch) throw new Exception(x.Who.Name + " went early");
                    }
                    now = now.AddSeconds(0.05);
                    double sinceStart = (now - new DateTime(2026, 1, 5, 11, 30, 0)).TotalSeconds, sinceEnd = (now - new DateTime(2026, 1, 5, 12, 0, 0)).TotalSeconds;
                    if (seated < 0 && at == sims.Count) seated = sinceStart;
                    if (cleared < 0 && sinceEnd > 0 && busy == 0) cleared = sinceEnd;
                }
                log.AppendLine("     table for " + sims.Count + " in '" + map.Names[spot.Room] + "': all seated after " + (int)seated + " s, all up " + (int)cleared + " s after the end, eating "
                    + (int)ate.Min() + " to " + (int)ate.Max() + " s");
                if (seated < 0 || seated > 240) throw new Exception("not everybody sat down: " + seated);
                if (cleared < 0 || cleared > 10) throw new Exception("still at the table " + cleared + " s after lunch");
                if (ate.Min() < 1800 - 240 || ate.Max() > 1800 + 4) throw new Exception("eating " + ate.Min() + " to " + ate.Max() + " s");
                if (sims.Any(x => x.AtLunch || x.ModeName == "Lunch")) throw new Exception("somebody stayed");

                // the picture: the people of this plan at their table
                if (people.Sims.Count > 0)
                {
                    people.ShowLunch(true);
                    if (people.Lunch == null || people.Sims.Any(x => x.ModeName != "Lunch")) throw new Exception("still picture");
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "lunch.png"));
                    people.ShowLunch(false);
                    UpdateLayout();
                    if (people.Sims.Any(x => x.ModeName == "Lunch")) throw new Exception("did not get up");
                }
                string keep = Store.FilePath;
                string lunchWas = Plan.Lunch, roomWas = Plan.LunchRoom;
                try
                {
                    Store.FilePath = IOPath.Combine(dir, "lunch.json");
                    Plan.Lunch = "11:30-12:00";
                    Plan.LunchRoom = named;
                    Store.Save(Plan);
                    Plan q = Store.Load();
                    if (q.Lunch != "11:30-12:00" || q.LunchRoom != named.Trim()) throw new Exception("round trip");
                }
                finally
                {
                    Plan.Lunch = lunchWas;
                    Plan.LunchRoom = roomWas;
                    Store.FilePath = keep;
                }
            });
            step("cat on every screen", delegate
            {
                CatMap map = cat.Map;
                DateTime t1 = new DateTime(2026, 12, 14, 10, 0, 0), t2 = t1.AddMinutes(7);
                var c1 = new CatLayer(1) { Active = true }; var c2 = new CatLayer(2) { Active = true };
                c1.Clock = () => t1; c2.Clock = () => t2;
                c1.SetMap(map); c2.SetMap(map);
                for (int i = 0; i < 7 * 60 * 20; i++) { c1.Step(0.05, null); t1 = t1.AddSeconds(0.05); }
                double same = 0, all = 0;
                for (int i = 0; i < 60 * 60 * 20; i++)
                {
                    c1.Step(0.05, null); c2.Step(0.05, null);
                    t1 = t1.AddSeconds(0.05); t2 = t2.AddSeconds(0.05);
                    if (i % 20 == 0) { all++; if (c1.RoomAt() == c2.RoomAt()) same++; }
                }
                log.AppendLine("     two cats started 7 min apart: same room " + Math.Round(100 * same / all) + "% of the hour, " + c1.SlotsSynced + " slots");
                if (same / all < 0.6) throw new Exception("the cats do not agree: " + same / all);
            });
            step("same on every screen", delegate
            {
                var folkA = new List<Person> { new Person { Name = "가" }, new Person { Name = "나", Habit = "wander" }, new Person { Name = "다" } };
                var one = new PeopleLayer { Active = true, CoffeeOn = false, TreeOn = false };
                var two = new PeopleLayer { Active = true, CoffeeOn = false, TreeOn = false };
                one.SetPeople(folkA, 61); two.SetPeople(folkA, 61);
                one.SetMap(cat.Map); two.SetMap(cat.Map);
                one.SetLunch("", ""); two.SetLunch("", "");
                DateTime start = new DateTime(2026, 12, 14, 10, 0, 0), c1 = start, c2 = start.AddMinutes(7);
                // the second one starts seven minutes later; then both run side by side for an hour
                for (int i = 0; i < 7 * 60 * 20; i++) { one.Tick(0.05, false, c1); c1 = c1.AddSeconds(0.05); }
                double same = 0, all = 0;
                for (int i = 0; i < 60 * 60 * 20; i++)
                {
                    one.Tick(0.05, false, c1); two.Tick(0.05, false, c2);
                    c1 = c1.AddSeconds(0.05); c2 = c2.AddSeconds(0.05);
                    if (i > 120 * 20)
                    {
                        for (int k = 0; k < folkA.Count; k++)
                        {
                            all++;
                            if (one.Sims[k].RoomNow == two.Sims[k].RoomNow && one.Sims[k].ModeName == two.Sims[k].ModeName) same++;
                        }
                    }
                }
                log.AppendLine("     two screens started 7 min apart: same room and doing for " + Math.Round(100 * same / all, 1) + "% of the hour");
                if (same / all < 0.97) throw new Exception("the screens do not agree: " + same / all);
            });
            step("bubbles", delegate
            {
                var many = new List<PersonArt.Bubble>();
                for (int i = 0; i < 4; i++) many.Add(new PersonArt.Bubble { At = new Point(300 + 20 * i, 300 + 6 * i), Text = "한마디 " + i + " 오늘 저녁 뭐 먹지", RoomRight = 900 });
                List<Rect> boxes = PersonArt.Layout(many, 1200);
                for (int i = 0; i < boxes.Count; i++)
                    for (int k = i + 1; k < boxes.Count; k++)
                        if (boxes[i].IsEmpty || boxes[k].IsEmpty || boxes[i].IntersectsWith(boxes[k])) throw new Exception("bubbles " + i + " and " + k + " overlap");
            });
            step("ride home", delegate
            {
                var folkR = new List<Person> { new Person { Name = "가" }, new Person { Name = "퇴근러", Hair = "bob" } };
                var kitty = new CatLayer(5) { Active = true };
                DateTime clock = new DateTime(2026, 12, 14, 17, 58, 0);
                kitty.Clock = () => clock;
                kitty.SetMap(cat.Map);
                var lay = new PeopleLayer { Active = true, CoffeeOn = false, TreeOn = false, Cat = kitty, RideName = "퇴근러", CatName = "고야롱", RideMinute = 18 * 60 };
                lay.SetPeople(folkR, 61);
                lay.SetMap(cat.Map);
                lay.SetLunch("", "");
                double startAt = -1, onAt = -1, outAt = -1;
                for (int i = 0; i < 8 * 60 * 20; i++)
                {
                    kitty.Step(0.05, null);
                    lay.Tick(0.05, false, clock);
                    double sec = i * 0.05;
                    if (startAt < 0 && lay.RidePhase == 1) startAt = sec;
                    if (onAt < 0 && lay.RidePhase == 3) onAt = sec;
                    if (onAt >= 0 && outAt < 0 && lay.RidePhase == 0) { outAt = sec; break; }
                    clock = clock.AddSeconds(0.05);
                }
                PersonSim rider = lay.Sims[1];
                log.AppendLine("     ride home: cat called at " + (int)startAt + " s, on its back " + (int)(onAt - startAt) + " s later, out of the door " + (int)(outAt - onAt) + " s after that");
                if (startAt < 0 || onAt < 0 || outAt < 0) throw new Exception("no ride: " + startAt + " / " + onAt + " / " + outAt);
                if (!rider.Gone || kitty.Away) throw new Exception("after the ride: gone " + rider.Gone + ", cat away " + kitty.Away);
                // and a few minutes later the cat carries them back in, to the desk
                double backAt = -1, deskAt = -1;
                for (int i = 0; i < 6 * 60 * 20; i++)
                {
                    kitty.Step(0.05, null);
                    lay.Tick(0.05, false, clock);
                    double sec = i * 0.05;
                    if (backAt < 0 && lay.RidePhase == 3) backAt = sec;
                    if (backAt >= 0 && lay.RidePhase == 0) { deskAt = sec; break; }
                    clock = clock.AddSeconds(0.05);
                }
                log.AppendLine("     back again: in on the cat " + (int)(backAt + outAt - startAt) + " s after leaving, at the desk " + (int)(deskAt - backAt) + " s later");
                if (backAt < 0 || deskAt < 0 || rider.Gone || kitty.Away || (rider.Pos - rider.Desk(cat.Map)).Length > 3) throw new Exception("not back at the desk: " + backAt + " / " + deskAt + " / gone " + rider.Gone);
                // a launcher started later that evening: already gone, and the next morning back
                var late = new PeopleLayer { Active = true, CoffeeOn = false, TreeOn = false, Cat = kitty, RideName = "퇴근러", RideMinute = 18 * 60 };
                late.SetPeople(folkR, 61); late.SetMap(cat.Map); late.SetLunch("", "");
                late.Tick(0.05, false, new DateTime(2026, 12, 14, 19, 0, 0));
                if (late.Sims[1].Gone) throw new Exception("not to be seen in the evening");
                late.Tick(0.05, false, new DateTime(2026, 12, 15, 9, 0, 0));
                if (late.Sims[1].Gone) throw new Exception("not back the next morning");
                // a picture, half way out
                if (people.Sims.Count > 0)
                {
                    string keepR = people.RideName;
                    people.RideName = people.Sims[0].Who.Name; people.CatName = "고야롱";
                    people.Active = true; cat.Active = true;
                    people.ForceRide();
                    DateTime c2 = DateTime.Today.AddHours(3);
                    for (int i = 0; i < 3 * 60 * 20 && people.RidePhase != 3; i++) { cat.Step(0.05, null); people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    for (int i = 0; i < 30; i++) { people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    Visibility barWas = updateBar.Visibility;
                    updateBar.Visibility = Visibility.Collapsed;
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "ride.png"));
                    updateBar.Visibility = barWas;
                    people.RideName = keepR;
                    people.Active = false; cat.Active = false; cat.Back();
                    ApplyPeople();
                }
            });
            step("office lap", delegate
            {
                var folkT = new List<Person> { new Person { Name = "가" }, new Person { Name = "라이더", Hair = "bob" } };
                var kitty = new CatLayer(7) { Active = true };
                var lay = new PeopleLayer { Active = true, CoffeeOn = false, TreeOn = false, Cat = kitty, RideName = "라이더", CatName = "고야롱", RideMinute = 18 * 60 };
                lay.SetPeople(folkT, 71);
                lay.SetMap(cat.Map);
                lay.SetLunch("", "");
                DateTime day = new DateTime(2026, 12, 15);
                int tm = lay.TourMinute(day);
                if (tm < 10 * 60 || tm >= 17 * 60 + 30) throw new Exception("lap at " + LunchSpot.TimeText(tm));
                if (lay.TourMinute(day) != tm) throw new Exception("lap time not fixed by the date");
                DateTime clock = day.AddMinutes(tm - 1);
                kitty.Clock = () => clock;
                kitty.SetMap(cat.Map);
                double startAt = -1, onAt = -1, offAt = -1, doneAt = -1;
                var seen = new HashSet<int>();
                for (int i = 0; i < 12 * 60 * 20; i++)
                {
                    kitty.Step(0.05, null);
                    lay.Tick(0.05, false, clock);
                    double sec = i * 0.05;
                    if (startAt < 0 && lay.RidePhase == 1) startAt = sec;
                    if (onAt < 0 && lay.RidePhase == 3) onAt = sec;
                    if (offAt < 0 && lay.RidePhase == 4) offAt = sec;
                    if (offAt >= 0 && doneAt < 0 && lay.RidePhase == 0) doneAt = sec;
                    if (doneAt >= 0 && lay.RidePhase != 0) throw new Exception("a second lap the same day");
                    clock = clock.AddSeconds(0.05);
                }
                PersonSim rider = lay.Sims[1];
                log.AppendLine("     office lap (" + LunchSpot.TimeText(tm) + "): cat called at " + (int)startAt + " s, on its back " + (int)(onAt - startAt) + " s later, round the office in " + (int)(offAt - onAt) + " s");
                if (startAt < 0 || onAt < 0 || offAt < 0 || doneAt < 0) throw new Exception("no lap: " + startAt + " / " + onAt + " / " + offAt + " / " + doneAt);
                if (offAt - onAt < 8) throw new Exception("lap too short");
                if (rider.Gone || kitty.Away) throw new Exception("after the lap: gone " + rider.Gone + ", cat away " + kitty.Away);
                // a picture, half way round
                if (people.Sims.Count > 0)
                {
                    string keepR = people.RideName;
                    people.RideName = people.Sims[0].Who.Name; people.CatName = "고야롱";
                    people.Active = true; cat.Active = true;
                    DateTime c2 = DateTime.Today.AddHours(3);
                    for (int i = 0; i < 3 * 60 * 20 && people.RidePhase != 0; i++) { cat.Step(0.05, null); people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }     // the ride home of the last picture
                    people.ForceTour();
                    for (int i = 0; i < 3 * 60 * 20 && people.RidePhase != 3; i++) { cat.Step(0.05, null); people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    for (int i = 0; i < 9 * 20; i++) { people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    Visibility barWas = updateBar.Visibility;
                    updateBar.Visibility = Visibility.Collapsed;
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "tour.png"));
                    updateBar.Visibility = barWas;
                    for (int i = 0; i < 3 * 60 * 20 && people.RidePhase != 0; i++) { people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    people.RideName = keepR;
                    people.Active = false; cat.Active = false; cat.Back();
                    ApplyPeople();
                }
            });
            step("igloo", delegate
            {
                int lf = 11 * 60 + 30, lt = 12 * 60;
                Func<int, int, int, int> at = (d, h, mi) => Gather.At(new DateTime(2026, 12, d, h, mi, 0), lf, lt, true, true, true);
                if (at(23, 10, 5) != Gather.Igloo || at(31, 15, 59) != Gather.Igloo || at(23, 11, 40) != Gather.Meal || at(23, 16, 1) == Gather.Igloo || at(22, 11, 0) == Gather.Igloo
                    || Gather.At(new DateTime(2027, 1, 2, 11, 0, 0), lf, lt, true, true, true) == Gather.Igloo || Gather.At(new DateTime(2026, 12, 24, 11, 0, 0), lf, lt, true, true, false) == Gather.Igloo)
                    throw new Exception("igloo hours");
                if (Gather.IglooDone(new DateTime(2026, 12, 23, 10, 0, 0)) > 0.1 || Gather.IglooDone(new DateTime(2026, 12, 23, 13, 0, 0)) <= Gather.IglooDone(new DateTime(2026, 12, 23, 11, 0, 0))
                    || Gather.IglooDone(new DateTime(2026, 12, 23, 15, 45, 0)) < 0.99) throw new Exception("the igloo does not grow");
                // at ten everybody goes there, the little one comes in and the cat sits beside it; at four they all go
                var folkI = new List<Person> { new Person { Name = "가" }, new Person { Name = "아빠" }, new Person { Name = "다" } };
                var kitty = new CatLayer(9) { Active = true };
                DateTime clock = new DateTime(2026, 12, 23, 9, 59, 0);
                kitty.Clock = () => clock;
                var lay = new PeopleLayer { Active = true, CoffeeOn = false, Cat = kitty, Visitor = "꼬마", VisitTo = "아빠", CatName = "야롱" };
                kitty.People = lay;
                kitty.Gathering = t => lay.MeetSpot(t);
                lay.SetPeople(folkI, 91);
                lay.SetMap(cat.Map);
                kitty.SetMap(cat.Map);
                lay.SetLunch("11:30-12:00", "");
                double seated = -1, kidThere = -1, catThere = -1;
                for (int i = 0; i < 7 * 60 * 20; i++)
                {
                    kitty.Step(0.05, null);
                    lay.Tick(0.05, false, clock);
                    double sec = i * 0.05;
                    if (seated < 0 && lay.Sims.All(x => x.AtTable)) seated = sec;
                    if (kidThere < 0 && lay.KidPhase == 2) kidThere = sec;
                    Point? meet = lay.MeetSpot(clock);
                    if (catThere < 0 && meet.HasValue && (kitty.Pos - meet.Value).Length < 8) catThere = sec;
                    clock = clock.AddSeconds(0.05);
                }
                log.AppendLine("     igloo at 10:00: everybody there after " + (int)(seated - 60) + " s, the little one " + (int)(kidThere - 60) + " s, the cat " + (int)(catThere - 60) + " s");
                if (seated < 0 || kidThere < 0 || catThere < 0) throw new Exception("not all at the igloo: " + seated + " / " + kidThere + " / " + catThere);
                Point? still = lay.MeetSpot(clock);
                if (!still.HasValue || (kitty.Pos - still.Value).Length > 10) throw new Exception("the cat wandered off the igloo");
                clock = new DateTime(2026, 12, 23, 15, 59, 0);
                for (int i = 0; i < 5 * 60 * 20; i++) { kitty.Step(0.05, null); lay.Tick(0.05, false, clock); clock = clock.AddSeconds(0.05); }
                if (lay.KidPhase != 0 || lay.MeetSpot(clock).HasValue || lay.Sims.Any(x => x.AtLunch)) throw new Exception("still at the igloo after four: " + lay.KidPhase);
                // a picture, half built
                if (people.Sims.Count > 0)
                {
                    string keepV = people.Visitor, keepT = people.VisitTo;
                    people.Visitor = "다솜"; people.VisitTo = people.Sims[Math.Min(1, people.Sims.Count - 1)].Who.Name;
                    people.Active = true; cat.Active = true;
                    people.Force(Gather.Igloo, 5);
                    DateTime c2 = DateTime.Now;
                    for (int i = 0; i < 100 * 20; i++) { cat.Step(0.05, null); people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    Visibility barWas = updateBar.Visibility;
                    updateBar.Visibility = Visibility.Collapsed;
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "igloo.png"));
                    updateBar.Visibility = barWas;
                    people.Force(Gather.Igloo, 0);
                    for (int i = 0; i < 3 * 60 * 20 && (people.KidPhase != 0 || people.Sims.Any(x => x.AtLunch)); i++) { cat.Step(0.05, null); people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    people.Visitor = keepV; people.VisitTo = keepT;
                    people.Active = false; cat.Active = false;
                    ApplyPeople();
                }
            });
            step("visitor", delegate
            {
                {
                    long keepSeen = visitSeen;
                    var got = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    visitSeen = -1;
                    got[VisitMark] = DateTime.UtcNow.AddMinutes(-1).Ticks.ToString(CultureInfo.InvariantCulture);
                    CheckVisitCall(new Dictionary<string, string>(got));          // first reading: an old call is only remembered
                    if (people.Visiting) throw new Exception("an old call made her come");
                    long fresh = DateTime.UtcNow.Ticks;
                    got[VisitMark] = fresh.ToString(CultureInfo.InvariantCulture);
                    var copy = new Dictionary<string, string>(got);
                    CheckVisitCall(copy);
                    if (visitSeen != fresh || copy.ContainsKey(VisitMark)) throw new Exception("a new call was not taken");
                    visitSeen = keepSeen;
                }
                var folkV = new List<Person> { new Person { Name = "가" }, new Person { Name = "아빠", Room = cat.Map.Names[cat.Map.RealRooms - 1] } };
                var lay = new PeopleLayer { Active = true, CoffeeOn = false, TreeOn = false, Visitor = "꼬마", VisitTo = "아빠" };
                lay.SetPeople(folkV, 61);
                lay.SetMap(cat.Map);
                lay.SetLunch("", "");
                DateTime day = new DateTime(2026, 12, 14);
                int vm = lay.VisitMinute(day);
                if (vm < 600 || vm >= 17 * 60 + 30) throw new Exception("visit at " + vm);
                DateTime clock = day.AddMinutes(vm - 1);
                double kissAt = -1, goneAt = -1, start = -1;
                for (int i = 0; i < 6 * 60 * 20; i++)
                {
                    lay.Tick(0.05, false, clock);
                    double sec = i * 0.05;
                    if (start < 0 && lay.Visiting) start = sec;
                    if (kissAt < 0 && lay.VisitPhase == 2) kissAt = sec;
                    if (kissAt >= 0 && goneAt < 0 && !lay.Visiting) { goneAt = sec; break; }
                    clock = clock.AddSeconds(0.05);
                }
                log.AppendLine("     visitor: in at " + (int)start + " s, kiss after " + (int)(kissAt - start) + " s, gone " + (int)(goneAt - kissAt) + " s later");
                if (start < 0 || kissAt < 0 || goneAt < 0) throw new Exception("the visit did not happen: " + start + " / " + kissAt + " / " + goneAt);
                // and only once that day
                for (int i = 0; i < 10 * 60 * 20; i++) { lay.Tick(0.05, false, clock); clock = clock.AddSeconds(0.05); if (lay.Visiting) throw new Exception("came twice"); }
                // a picture of the kiss
                if (people.Sims.Count > 0)
                {
                    string keepV = people.Visitor, keepT = people.VisitTo;
                    people.Visitor = "다솜"; people.VisitTo = people.Sims[0].Who.Name;
                    people.Active = true;
                    people.ForceVisit();
                    DateTime c2 = DateTime.Today.AddHours(3);
                    for (int i = 0; i < 4 * 60 * 20 && people.VisitPhase != 2; i++) { people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    for (int i = 0; i < 20; i++) { people.Tick(0.05, false, c2); c2 = c2.AddSeconds(0.05); }
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "visit.png"));
                    people.Visitor = keepV; people.VisitTo = keepT;
                    people.Active = false;
                    ApplyPeople();
                }
            });
            step("tree", delegate
            {
                // every day of it: exactly 30 minutes, all of them between 16:00 and 18:00
                for (int day = 1; day <= 31; day++)
                {
                    int minutes = 0;
                    for (int m = 0; m < 24 * 60; m++)
                    {
                        DateTime at = new DateTime(2026, 12, day).AddMinutes(m);
                        if (Gather.At(at, -1, -1, false, true) != Gather.Tree) continue;
                        minutes++;
                        if (m < Gather.TreeFrom || m >= Gather.TreeTo) throw new Exception("tree outside 16-18 on the " + day + "th");
                    }
                    bool season = day >= Gather.TreeFirstDay && day <= Gather.TreeLastDay;
                    if (minutes != (season ? 30 : 0)) throw new Exception("tree on the " + day + "th: " + minutes + " minutes");
                }
                log.AppendLine("     tree today " + Gather.TreeText(DateTime.Today) + ", on the 24th " + Gather.TreeText(new DateTime(2026, 12, 24)));
                if (Gather.TreeDone(new DateTime(2026, 12, 11, 16, 0, 0)) >= Gather.TreeDone(new DateTime(2026, 12, 20, 17, 0, 0)) || Gather.TreeDone(new DateTime(2026, 12, 25, 18, 0, 0)) < 0.99) throw new Exception("the tree does not grow");
                if (people.Sims.Count == 0 || people.Lunch == null) return;
                {
                    var spot = people.Lunch;
                    spot.UseTree(true);
                    Point c = spot.TreeCenter;
                    if (spot.InHall)
                        for (int i = 0; i < spot.Seats.Count; i++)
                        {
                            int h = PersonSim.HomeRoom(people.Sims[i].Who, people.Sims[i].Index, cat.Map);
                            if ((cat.Map.DoorIn[h].X < c.X) != (spot.Seats[i].X < c.X)) throw new Exception("place " + i + " is across the tree from their door");
                        }
                    for (int i = 0; i < spot.Seats.Count && !spot.InHall; i++)
                        foreach (Point from in new[] { new Point(c.X, c.Y - 200), new Point(c.X + 200, c.Y + 30), new Point(c.X - 160, c.Y + 120), new Point(c.X, c.Y + 220) })
                        {
                            List<Point> way = spot.Approach(from, i);
                            Point prev = from;
                            foreach (Point q in way)
                            {
                                // the closest the step comes to the middle of the tree
                                Vector d = q - prev, w = c - prev;
                                double t = d.LengthSquared < 1e-6 ? 0 : Store.Clamp((w.X * d.X + w.Y * d.Y) / d.LengthSquared, 0, 1);
                                double near = (prev + d * t - c).Length;
                                if (near < spot.TreeRadius + 4) throw new Exception("walks across the tree to place " + i);
                                prev = q;
                            }
                        }
                    spot.UseTree(false);
                }
                foreach (double day in new[] { 12.5, 25.9 })
                {
                    LunchSpot.TreeDone = Gather.TreeDone(new DateTime(2026, 12, (int)day, 16, 0, 0).AddHours((day % 1) * 2));
                    people.ShowLunch(true, Gather.Tree);
                    if (people.Sims.Any(x => x.Pose != 9)) throw new Exception("not decorating");
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, day < 20 ? "tree-first.png" : "tree-done.png"));
                }
                people.ShowLunch(false);
            });
            step("coffee and study", delegate
            {
                // coffee breaks follow from the date: two a day, four on Wednesdays and Thursdays, within office hours and well apart
                DateTime mon = new DateTime(2026, 1, 5), wed = new DateTime(2026, 1, 7), thu = new DateTime(2026, 1, 8);
                List<int[]> few = Gather.CoffeeSlots(mon), many = Gather.CoffeeSlots(wed);
                for (int day = 0; day < 400; day++)
                {
                    DateTime date = mon.AddDays(day);
                    List<int[]> got = Gather.CoffeeSlots(date);
                    bool often = date.DayOfWeek == DayOfWeek.Wednesday || date.DayOfWeek == DayOfWeek.Thursday;
                    if (got.Count != (often ? 4 : 2)) throw new Exception(got.Count + " coffee breaks on " + date.ToString("yyyy-MM-dd ddd", CultureInfo.InvariantCulture));
                    for (int i = 0; i < got.Count; i++)
                    {
                        int len = got[i][1] - got[i][0];
                        if (got[i][0] < 9 * 60 + 30 || got[i][1] > 17 * 60 || len < 8 || len > 12 || (i > 0 && got[i][0] < got[i - 1][1] + 10))
                            throw new Exception("coffee break " + i + " on " + date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ": " + got[i][0] + " to " + got[i][1]);
                    }
                }
                List<int[]> again = Gather.CoffeeSlots(wed);
                for (int i = 0; i < 4; i++) if (again[i][0] != many[i][0] || again[i][1] != many[i][1]) throw new Exception("the coffee breaks of one day differ from one look to the next");
                log.AppendLine("     coffee on Mon 2026-01-05 at " + Gather.CoffeeText(mon, 690, 720) + "; on Wed at " + Gather.CoffeeText(wed, 690, 720) + "; on Thu at " + Gather.CoffeeText(thu, 690, 720));
                DateTime first = wed.AddMinutes(many[0][0]);
                if (Gather.At(first.AddMinutes(1), 690, 720, true, true) != Gather.Coffee || Gather.At(first.AddMinutes(-1), 690, 720, true, true) != Gather.None
                    || Gather.At(first.AddMinutes(1), 690, 720, false, true) != Gather.None) throw new Exception("coffee clock");
                // lunch comes first, and a break that would run into it is left out
                if (Gather.At(first.AddMinutes(6), many[0][0] + 5, many[0][0] + 35, true, true) != Gather.Meal
                    || Gather.At(first.AddMinutes(1), many[0][1] + 5, many[0][1] + 40, true, true) != Gather.None) throw new Exception("coffee next to lunch");
                // Thursday's lunch hour is the study group
                if (Gather.At(thu.AddMinutes(700), 690, 720, true, true) != Gather.Study || Gather.At(thu.AddMinutes(700), 690, 720, true, false) != Gather.Meal
                    || Gather.At(wed.AddMinutes(700), 690, 720, true, true) != Gather.Meal || Gather.At(thu.AddMinutes(700), -1, -1, true, true) != Gather.None) throw new Exception("study clock");

                // the whole thing with four people: to the table, the right things in their hands, talk one at a time, and back to work
                UpdateLayout();
                UpdateAxis();
                CatMap map = cat.Map;
                if (map == null || !map.Valid) throw new Exception("no map");
                var folk = new List<Person>
                {
                    new Person { Name = "조끼", Outfit = "vest", Glasses = true, Break = "smoke", BreakEvery = 60, BreakFor = 5 },
                    new Person { Name = "도시락", Outfit = "padding", Hair = "long", Item = "lunchbag", Habit = "wander", Break = "none" },
                    new Person { Name = "단발", Hair = "bob", Break = "cat,coffee", BreakEvery = 60, BreakFor = 3 },
                    new Person { Name = "파마", Outfit = "vest", Hair = "perm", Color = "카키", Break = "smoke", BreakEvery = 60, BreakFor = 5 },
                };
                var layer = new PeopleLayer { Active = true };
                layer.SetPeople(folk, 60);
                layer.SetMap(map);
                layer.SetLunch("11:30-12:00", "");
                if (layer.Lunch == null) throw new Exception("no table");
                Rect world = new Rect(map.OutsideX - 30, map.Plan.Top - 40, map.Plan.Width + 80, map.Plan.Height + 90);
                var rounds = new[]
                {
                    new { Name = "coffee", Day = wed, From = many[0][0], To = many[0][1], Kind = Gather.Coffee, Pose = 7 },
                    new { Name = "study", Day = thu, From = 690, To = 720, Kind = Gather.Study, Pose = 8 },
                    new { Name = "lunch", Day = wed, From = 690, To = 720, Kind = Gather.Meal, Pose = 6 },
                };
                foreach (var round in rounds)
                {
                    DateTime now = round.Day.AddMinutes(round.From - 4), begin = round.Day.AddMinutes(round.From), end = round.Day.AddMinutes(round.To);
                    double seated = -1, cleared = -1;
                    int said = 0, atOnce = 0;
                    var talkers = new HashSet<int>();
                    var before = new double[layer.Sims.Count];
                    for (int i = 0; i < (round.To - round.From + 8) * 60 * 20; i++)
                    {
                        layer.Tick(0.05, false, now);
                        int kind = layer.GatherNow(now), at = 0, busy = 0, speaking = 0;
                        if ((now >= begin && now < end) != (kind == round.Kind) || (kind != round.Kind && kind != Gather.None))
                            throw new Exception(round.Name + ": the clock says " + kind + " at " + now.ToString("HH:mm:ss", CultureInfo.InvariantCulture));
                        for (int k = 0; k < layer.Sims.Count; k++)
                        {
                            PersonSim x = layer.Sims[k];
                            if (double.IsNaN(x.Pos.X) || double.IsNaN(x.Pos.Y) || !world.Contains(x.Pos)) throw new Exception(x.Who.Name + " lost at step " + i + ": " + x.Pos);
                            if (x.AtTable)
                            {
                                at++;
                                if (x.Pose != round.Pose) throw new Exception(round.Name + ": " + x.Who.Name + " sits there in pose " + x.Pose);
                                if (x.SayT > 0) speaking++;
                                if (seated >= 0 && x.SayT > before[k] + 1) { said++; talkers.Add(k); }
                            }
                            if (x.AtLunch) busy++;
                            before[k] = x.SayT;
                        }
                        if (seated >= 0 && speaking > 1) atOnce++;
                        now = now.AddSeconds(0.05);
                        if (seated < 0 && at == layer.Sims.Count) seated = (now - begin).TotalSeconds;
                        if (cleared < 0 && now > end && busy == 0) cleared = (now - end).TotalSeconds;
                    }
                    log.AppendLine("     " + round.Name + ": all four seated after " + (int)seated + " s, all up " + (int)cleared + " s after the end, " + said + " things said by " + talkers.Count
                        + " of them, two talking at once for " + (atOnce / 20) + " s");
                    if (seated < 0 || seated > 240) throw new Exception(round.Name + ": not everybody sat down: " + seated);
                    if (cleared < 0 || cleared > 10) throw new Exception(round.Name + ": still at the table " + cleared + " s after the end");
                    if (round.Kind != Gather.Meal && (said < 8 || talkers.Count < layer.Sims.Count)) throw new Exception(round.Name + ": hardly any talk: " + said + " by " + talkers.Count);
                    if (layer.Sims.Any(x => x.AtLunch || x.AtTable)) throw new Exception(round.Name + ": somebody stayed");
                }

                // the pictures: the people of this plan over coffee, and at the study group
                if (people.Sims.Count > 0)
                {
                    people.ShowLunch(true, Gather.Coffee);
                    if (people.Lunch == null || people.Sims.Any(x => x.Pose != 7)) throw new Exception("coffee picture");
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "coffee.png"));
                    people.ShowLunch(true, Gather.Study);
                    if (people.Sims.Any(x => x.Pose != 8)) throw new Exception("study picture");
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "study.png"));
                    people.ShowLunch(false);
                    UpdateLayout();
                    if (people.Sims.Any(x => x.AtTable)) throw new Exception("did not get up");
                }
                // the menu: both can be switched off and on there, and looked at right away
                ShowMainMenu();
                ContextMenu menu = lastMenu;
                menu.IsOpen = false;
                Func<ItemCollection, string, MenuItem> find = null;
                find = delegate(ItemCollection items, string begins)
                {
                    foreach (object o in items)
                    {
                        MenuItem mi = o as MenuItem;
                        if (mi == null) continue;
                        if ((mi.Header as string ?? "").StartsWith(begins)) return mi;
                        MenuItem inner = find(mi.Items, begins);
                        if (inner != null) return inner;
                    }
                    return null;
                };
                string[] entries = { "방 이름 한꺼번에", "목요일 점심시간에는", "지금 스터디해 보기", "가끔 모여서 커피타임", "지금 커피타임 갖기" };
                foreach (string begins in entries) if (find(menu.Items, begins) == null) throw new Exception("the menu has no entry that begins with '" + begins + "'");
                bool coffee0 = Plan.Coffee, study0 = Plan.Study;
                for (int turn = 0; turn < 2; turn++)
                {
                    find(menu.Items, "가끔 모여서 커피타임").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    find(menu.Items, "목요일 점심시간에는").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    bool flipped = turn == 0;
                    if (Plan.Coffee != (coffee0 ^ flipped) || Plan.Study != (study0 ^ flipped) || people.CoffeeOn != Plan.Coffee || people.StudyOn != Plan.Study)
                        throw new Exception("the menu did not switch them (turn " + turn + "): coffee " + Plan.Coffee + ", study " + Plan.Study);
                }
                if (people.Sims.Count > 0 && people.Lunch != null)
                {
                    find(menu.Items, "지금 커피타임 갖기").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    if (people.GatherNow(DateTime.Now) != Gather.Coffee) throw new Exception("'coffee now' from the menu");
                    find(menu.Items, "지금 스터디해 보기").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    if (people.GatherNow(DateTime.Now) != Gather.Study) throw new Exception("'study now' from the menu");
                    people.Force(Gather.Meal, -1);
                    if (people.ForcedNow) throw new Exception("could not end a forced gathering");
                }
                {
                    var folk2 = new List<Person> { new Person { Name = "가" }, new Person { Name = "나", Hair = "bob" }, new Person { Name = "다", Hair = "long" } };
                    var lay = new PeopleLayer { Active = true, CoffeeOn = false, TreeOn = false };      // (a real coffee break or the tree right after would keep them there)
                    lay.SetPeople(folk2, 61);
                    lay.SetMap(cat.Map);
                    lay.SetLunch("", "");
                    lay.Force(Gather.Study, 5);
                    DateTime t0 = DateTime.Now, clock = t0;
                    double seatedAt = -1, upAt = -1;
                    for (int i = 0; i < 15 * 60 * 20; i++)
                    {
                        lay.Tick(0.05, false, clock);
                        bool all = lay.Sims.All(x => x.AtTable), any = lay.Sims.Any(x => x.AtLunch);
                        double sec = (clock - t0).TotalSeconds;
                        if (seatedAt < 0 && all) seatedAt = sec;
                        if (seatedAt >= 0 && upAt < 0 && !all) upAt = sec;
                        if (upAt >= 0 && !any) break;
                        clock = clock.AddSeconds(0.05);
                    }
                    log.AppendLine("     study now: all seated after " + (int)seatedAt + " s, first one up " + (int)(upAt - seatedAt) + " s later");
                    if (seatedAt < 0 || upAt < 0 || upAt - seatedAt < 5 * 60 - 2 || upAt - seatedAt > 5 * 60 + 5) throw new Exception("'study now' should keep them seated 5 minutes: " + seatedAt + " / " + upAt);
                    // two smokers on the same hourly break go out together now and then, not every time
                    var one = new Person { Name = "조끼", Break = "coffee", BreakEvery = 60, BreakFor = 5 };
                    var two = new Person { Name = "파마", Break = "coffee", BreakEvery = 60, BreakFor = 5 };
                    var s1 = new Person { Name = "가", Break = "smoke", BreakEvery = 60, BreakFor = 5 };
                    var s2 = new Person { Name = "나", Break = "smoke", BreakEvery = 60, BreakFor = 5 };
                    for (int k = 0; k < 24 * 60; k += 1)
                    {
                        DateTime at = new DateTime(2026, 12, 3).AddMinutes(k);
                        if (PersonSim.InBreak(s1, at) != PersonSim.InBreak(s2, at)) throw new Exception("the smokers did not go out together at " + at.ToString("HH:mm", CultureInfo.InvariantCulture));
                    }
                    int hours = 0, both = 0, oneOut = 0, twoOut = 0;
                    for (int day = 0; day < 20; day++)
                        for (int hour = 9; hour < 18; hour++)
                        {
                            DateTime h0 = new DateTime(2026, 12, 1).AddDays(day).AddHours(hour);
                            bool a1 = false, a2 = false, same = false;
                            for (int sec = 0; sec < 3600; sec += 10)
                            {
                                bool x1 = PersonSim.InBreak(one, h0.AddSeconds(sec)), x2 = PersonSim.InBreak(two, h0.AddSeconds(sec));
                                a1 |= x1; a2 |= x2; same |= x1 && x2;
                            }
                            hours++;
                            if (a1) oneOut++;
                            if (a2) twoOut++;
                            if (same) both++;
                        }
                    log.AppendLine("     two on coffee breaks: at the same time in " + both + " of " + hours + " hours; each went out in " + oneOut + " and " + twoOut);
                    if (oneOut != hours || twoOut != hours) throw new Exception("a smoker missed a break");
                    if (both < hours / 6 || both > hours / 2) throw new Exception("out together " + both + " of " + hours);
                }
                string keep = Store.FilePath;
                bool coffeeWas = Plan.Coffee, studyWas = Plan.Study;
                try
                {
                    Store.FilePath = IOPath.Combine(dir, "gather.json");
                    Plan.Coffee = false;
                    Plan.Study = false;
                    Store.Save(Plan);
                    Plan q = Store.Load();
                    if (q.Coffee || q.Study) throw new Exception("round trip (off)");
                    Plan.Coffee = true;
                    Store.Save(Plan);
                    q = Store.Load();
                    if (!q.Coffee || q.Study) throw new Exception("round trip (coffee on)");
                    if (!Store.Parse("{ }").Coffee || !Store.Parse("{ }").Study) throw new Exception("both are on unless the file says otherwise");
                }
                finally
                {
                    Plan.Coffee = coffeeWas;
                    Plan.Study = studyWas;
                    Store.FilePath = keep;
                }
            });
            step("me", delegate
            {
                if (Plan.People.Count < 2) throw new Exception("needs two people");
                string meWas = Plan.Me;
                try
                {
                    Plan.Me = " " + Plan.People[0].Name.ToUpperInvariant() + " ";
                    Plan.Me = Plan.Me.Trim();
                    if (!IsMe(Plan.People[0]) || IsMe(Plan.People[1])) throw new Exception("who is me");
                    Plan.Me = "";
                    if (IsMe(Plan.People[0])) throw new Exception("nobody is me");
                    var d = new MeDialog(this, Plan.People.Select(x => x.Name).ToList(), Plan.People[1].Name, true);
                    d.Show();
                    d.UpdateLayout();
                    SavePng((FrameworkElement)VisualTreeHelper.GetChild(d, 0), IOPath.Combine(dir, "me.png"));
                    d.Close();
                    string keep = Store.FilePath;
                    try
                    {
                        Store.FilePath = IOPath.Combine(dir, "me.json");
                        Plan.Me = Plan.People[1].Name;
                        Plan.MeAsked = true;
                        Store.Save(Plan);
                        Plan q = Store.Load();
                        if (q.Me != Plan.People[1].Name || !q.MeAsked) throw new Exception("me round trip");
                    }
                    finally { Store.FilePath = keep; }
                    // the box in the header shows my character's note
                    Plan.Me = Plan.People[0].Name;
                    people.Notes[Plan.Me] = "오늘은 금요일!";
                    ShowToday();
                    if (today.Text != "오늘은 금요일!" || !todayHint.Text.Contains(Plan.Me) || todayClear.Visibility != Visibility.Visible) throw new Exception("today's box: '" + today.Text + "'");
                    people.InvalidateVisual();
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "today.png"));
                    people.Notes.Clear();
                    ShowToday();
                    if (today.Text.Length != 0 || todayClear.Visibility == Visibility.Visible) throw new Exception("today's box not cleared");
                    // the team's starting plan, from inside an exe that is not running (as after an update)
                    if (Store.StarterIn(IOPath.Combine(dir, "nothing-here.exe")) != null) throw new Exception("starter from nowhere");
                    log.AppendLine("     starter inside this exe: " + (Store.StarterIn(Updater.ExePath) != null));
                }
                finally { Plan.Me = meWas; Plan.MeAsked = false; }
            });
            step("update share", delegate
            {
                string keep = Updater.Share;
                try
                {
                    Updater.Share = IOPath.Combine(dir, "업데이트 폴더");
                    Directory.CreateDirectory(Updater.Share);
                    foreach (string old in Directory.GetFiles(Updater.Share)) File.Delete(old);
                    if (Updater.FromShare() != null) throw new Exception("empty folder offered an update");
                    Version newer = new Version(Updater.Current.Major, Updater.Current.Minor, Updater.Current.Build + 1, 0);
                    File.WriteAllText(IOPath.Combine(Updater.Share, "version.txt"), Updater.Text(newer) + "\nabc\n폴더에서\n");
                    File.WriteAllBytes(IOPath.Combine(Updater.Share, "HaemaPlan.exe"), new byte[100]);
                    Updater.Info f = Updater.FromShare();
                    if (f == null || !f.FromShare || f.Version != newer || f.Notes != "폴더에서") throw new Exception("reading the folder");
                    if (Updater.Seed("x")) throw new Exception("put an older version over a newer one");
                    File.WriteAllText(IOPath.Combine(Updater.Share, "version.txt"), "0.0.1\nabc\n\n");
                    bool seeded = Updater.IsDev ? false : Updater.Seed("새 버전");
                    if (!Updater.IsDev && (!seeded || Updater.FromShare().Version != Updater.Current || Updater.Hash(IOPath.Combine(Updater.Share, "HaemaPlan.exe")) != Updater.FromShare().Sha256)) throw new Exception("seeding the folder");
                    log.AppendLine("     update folder: read " + Updater.Text(newer) + ", seeded " + seeded);
                }
                finally { Updater.Share = keep; }
            });
            step("mono", delegate
            {
                Color before = roomViews[0].Chrome.Tone.Floor;
                SetMono(true);
                UpdateLayout();
                Tone t = roomViews[0].Chrome.Tone;
                if (t.Floor.R != t.Floor.G || t.Floor.G != t.Floor.B || t.Accent.R != t.Accent.B) throw new Exception("not grey: " + t.Floor + " / " + t.Accent);
                if (before.R == before.B) throw new Exception("the colour look was grey to begin with");
                SavePng(root, IOPath.Combine(dir, "mono.png"));
                string keep = Store.FilePath;
                try
                {
                    Store.FilePath = IOPath.Combine(dir, "mono.json");
                    Store.Save(Plan);
                    if (!Store.Load().Mono) throw new Exception("mono round trip");
                }
                finally { Store.FilePath = keep; }
                SetMono(false);
                UpdateLayout();
                if (roomViews[0].Chrome.Tone.Floor != before) throw new Exception("colours did not come back");
            });
            step("notes", delegate
            {
                if (Plan.People.Count == 0 || people.Sims.Count == 0) throw new Exception("needs people");
                string keyAtStart = Notes.Key;
                Notes.Key = "";         // first a folder without a key in plan.json: it makes its own key file
                string share = IOPath.Combine(dir, "공유 폴더"), path = Notes.PathFor(share);
                DateTime t0 = DateTime.UtcNow;
                string a = Plan.People[0].Name, b = Plan.People[Math.Min(1, Plan.People.Count - 1)].Name;
                Notes.Write(path, a, "  오늘 야근해요\t ", t0);
                Notes.Write(path, b, "점심 같이 먹어요", t0);
                Notes.Write(path, a, "오늘 일찍 퇴근!", t0);        // a second note replaces the first
                Dictionary<string, string> got = Notes.Read(path, t0.AddMinutes(30));
                if (got.Count != (a == b ? 1 : 2) || got[a] != "오늘 일찍 퇴근!") throw new Exception("read back: " + string.Join(" | ", got.Select(x => x.Key + "=" + x.Value)));
                if (Notes.Read(path, t0.AddMinutes(61)).Count != 0) throw new Exception("still showing after an hour");
                if (Notes.Clean(new string('가', 60)).Length != Notes.MaxLength) throw new Exception("not cut to length");
                Notes.Write(path, b, "", t0);
                if (Notes.Read(path, t0.AddMinutes(1)).ContainsKey(b) && a != b) throw new Exception("empty did not take it off");
                // a click on a character is found, a click beside it is not
                UpdateLayout();
                PersonSim first = people.Sims[0];
                if (people.At(first.Pos) != first || people.At(new Point(first.Pos.X + 40 * PeopleLayer.Scale, first.Pos.Y)) == first) throw new Exception("finding who was clicked");
                // the picture: the note over the head
                people.Notes = Notes.Read(path, t0);
                people.InvalidateVisual();
                UpdateLayout();
                SavePng(root, IOPath.Combine(dir, "note.png"));
                people.Notes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                // the shared folder is kept in plan.json
                string keep = Store.FilePath, shareWas = Plan.NoteShare;
                try
                {
                    Store.FilePath = IOPath.Combine(dir, "notes-plan.json");
                    Plan.NoteShare = "\\\\server\\공유\\평면도";
                    Store.Save(Plan);
                    if (Store.Load().NoteShare != Plan.NoteShare) throw new Exception("noteShare round trip");
                }
                finally { Store.FilePath = keep; Plan.NoteShare = shareWas; }
                if (!File.Exists(IOPath.Combine(share, Notes.KeyName)) || !path.EndsWith(".dat")) throw new Exception("a server folder without its key file, or unencrypted: " + path);
                if (Encoding.UTF8.GetString(File.ReadAllBytes(path)).Contains("퇴근")) throw new Exception("readable in the folder's file");
                share = IOPath.Combine(dir, "공유 폴더 2");
                // with a key: one encrypted file a day, nothing readable in it, the day before swept away
                string keyWas = Notes.Key;
                try
                {
                    Notes.Key = "시험용 열쇠 123";
                    DateTime today = new DateTime(2026, 12, 11, 23, 59, 0), tomorrow = today.AddMinutes(2);
                    string sp = Notes.PathFor(share, today);
                    if (!sp.EndsWith("haemaplan-notes-20261211.dat")) throw new Exception("day file " + sp);
                    Notes.Write(sp, a, "비밀 이야기", t0);
                    Notes.Write(sp, b, "점심 뭐 먹지", t0);
                    byte[] raw = File.ReadAllBytes(sp);
                    if (Encoding.UTF8.GetString(raw).Contains("비밀") || Encoding.UTF8.GetString(raw).Contains(a)) throw new Exception("readable in the file");
                    Dictionary<string, string> sg = Notes.Read(sp, t0.AddMinutes(10));
                    if (sg[a] != "비밀 이야기" || (a != b && sg[b] != "점심 뭐 먹지")) throw new Exception("sealed read back");
                    string keyRight = Notes.Key;
                    Notes.Key = "다른 열쇠";
                    bool refusedKey = false;
                    try { Notes.Read(sp, t0); } catch { refusedKey = true; }
                    Notes.Key = keyRight;
                    if (!refusedKey) throw new Exception("opened with another key");
                    string np = Notes.PathFor(share, tomorrow);
                    if (Notes.Read(np, t0).Count != 0) throw new Exception("yesterday's notes after midnight");
                    Notes.Write(np, a, "새 날", t0);
                    if (File.Exists(sp) || !File.Exists(np)) throw new Exception("the day before was not deleted");
                    // two launchers writing at the same moment: both notes stay
                    var tasks = Enumerable.Range(0, 6).Select(i => System.Threading.Tasks.Task.Factory.StartNew(() => Notes.Write(np, "사람" + i, "동시에 " + i, t0))).ToArray();
                    System.Threading.Tasks.Task.WaitAll(tasks);
                    if (Notes.Read(np, t0).Count != 7) throw new Exception("writes at once lost some: " + Notes.Read(np, t0).Count);
                }
                finally { Notes.Key = keyWas; }
                // a web app's answer
                Dictionary<string, string> web = Notes.ParseWeb("{\"" + a + "\": \"안녕하세요\", \"빈칸\": \"\"}");
                if (web.Count != 1 || web[a] != "안녕하세요") throw new Exception("web answer");
                bool refused = false;
                try { Notes.ParseWeb("<!DOCTYPE html><html>오류</html>"); } catch { refused = true; }
                if (!refused || !Notes.IsWeb(" https://script.google.com/macros/s/x/exec") || Notes.IsWeb("\\\\server\\share")) throw new Exception("web address");
                log.AppendLine("     notes in " + path);
                Notes.Key = keyAtStart;
            });
            step("smoking spot", delegate
            {
                // two smokers walk out to the spot above the top wall, stand there together, and come back
                List<Person> keepPeople = Plan.People;
                try
                {
                    Plan.People = new List<Person>
                    {
                        new Person { Name = "조끼", Outfit = "vest", Glasses = true, Break = "smoke", BreakEvery = 60, BreakFor = 5 },
                        new Person { Name = "파마", Outfit = "vest", Hair = "perm", Color = "카키", Break = "smoke", BreakEvery = 60, BreakFor = 5 },
                    };
                    ApplyPeople();
                    people.Active = true;       // (off for still pictures)
                    UpdateLayout();
                    CatMap map = cat.Map;
                    DateTime clock = new DateTime(2026, 12, 3, 13, 40, 0);
                    bool shot = false;
                    double both = 0;
                    for (int i = 0; i < 25 * 60 * 20; i++)
                    {
                        people.Tick(0.05, false, clock);
                        if (people.Sims.All(x => x.ModeName == "Out"))
                        {
                            both += 0.05;
                            foreach (PersonSim x in people.Sims)
                                if (x.Pos.Y > map.Plan.Top || Math.Abs(x.Pos.X - map.SmokeSpot.X) > 60) throw new Exception(x.Who.Name + " smokes at " + x.Pos);
                            if (!shot && both > 20) { UpdateLayout(); SavePng(root, IOPath.Combine(dir, "smoke-spot.png")); shot = true; }
                        }
                        clock = clock.AddSeconds(0.05);
                    }
                    log.AppendLine("     smoking spot: both out there together for " + (int)both + " s");
                    if (both < 120) throw new Exception("not out together long enough: " + both);
                    if (people.Sims.Any(x => x.ModeName == "Out")) throw new Exception("still outside");
                }
                finally
                {
                    Plan.People = keepPeople;
                    ApplyPeople();
                }
            });
            step("starter", delegate
            {
                Plan g = Store.Generic();
                if (g.People.Count < 3 || g.Lunch.Length == 0 || !g.TodoShown || g.Rows.Count != 2) throw new Exception("first-run plan: " + g.People.Count + " people, lunch '" + g.Lunch + "'");
                if (g.Rows.Sum(x => x.Rooms.Count) != 4 || g.Rows.Any(x => x.Rooms.Count != 2)) throw new Exception("the first-run plan has four rooms, two and two");
                foreach (Person w in g.People) if (!g.Rows.Any(x => x.Rooms.Any(y => y.Name == w.Room))) throw new Exception(w.Name + " sits in a room that is not there: " + w.Room);
                if (!g.Coffee || !g.Study) throw new Exception("coffee and the study group are on to begin with");
                Plan st = Store.FromStarter("{ \"title\": \"팀\", \"lunch\": \"11:30-12:00\", \"todoShown\": true, \"window\": { \"left\": 50, \"top\": 60, \"hidden\": true }, \"people\": [ { \"name\": \"가\" } ], "
                    + "\"rows\": [ { \"rooms\": [ { \"name\": \"공용\", \"items\": [ { \"name\": \"자료\", \"path\": \"\\\\\\\\10.0.0.1\\\\share\" }, { \"name\": \"문서\", \"path\": \"{documents}\" } ] } ] } ] }");
                if (st == null || st.Title != "팀" || st.Lunch != "11:30-12:00" || !st.TodoShown || st.People.Count != 1 || !double.IsNaN(st.Left) || st.Hidden) throw new Exception("the starting plan was not taken over");
                List<Item> got = st.Rows[0].Rooms[0].Items;
                if (got.Count < 1 || got[0].Path != "\\\\10.0.0.1\\share") throw new Exception("a folder of the starting plan was lost");
                if (got.Any(x => x.Path.Contains("{"))) throw new Exception("{documents} was not filled in");
                if (Store.FromStarter("{ \"title\": \"빈 것\" }") != null) throw new Exception("a starting plan without rooms must be ignored");
            });
            step("cat", delegate
            {
                UpdateLayout();
                UpdateAxis();
                CatMap map = cat.Map;
                if (map == null || !map.Valid) throw new Exception("no map");
                foreach (PersonSim s in people.Sims) s.Settle(map);
                var c = new CatLayer(11);
                c.People = people;
                c.SunAlways = true;
                c.SetMap(map);
                var seen = new HashSet<string>();
                int inWall = 0;
                for (int i = 0; i < 90000; i++)
                {
                    Point? mouse = null;
                    if (i % 900 < 220) mouse = new Point(map.Rooms[0].X + (i % 37) * 4, map.Rooms[0].Y + 20 + (i % 11) * 3);
                    if (i == 30000) c.Ask(true);
                    if (i == 60000) c.Ask(false);
                    c.Step(0.033, mouse);
                    seen.Add(c.ModeName);
                    if (double.IsNaN(c.Pos.X) || double.IsNaN(c.Pos.Y)) throw new Exception("NaN at step " + i);
                    if (!map.Walkable(c.Pos)) { inWall++; if (inWall == 1) log.AppendLine("     first off-path point " + c.Pos + " at step " + i + " (" + c.ModeName + ")"); }
                }
                log.AppendLine("     cat modes: " + string.Join(",", seen) + "  travelled " + (int)c.Travelled + "px  rooms " + map.Rooms.Count + "  lanes " + map.LaneY.Count + "  naps " + map.Naps.Count
                    + "  windows " + map.Suns.Count + "  people at desks " + people.Sims.Count(x => x.Seated && x.RoomNow >= 0));
                if (seen.Count < 6) throw new Exception("only saw " + string.Join(",", seen));
                if (people.Sims.Any(x => x.Seated && x.RoomNow >= 0) && !seen.Contains("Belly")) throw new Exception("never went to make a fuss of anybody");
                if (map.Suns.Count > 0 && !seen.Contains("Bask")) throw new Exception("never lay in the sun");
                if (c.Travelled < 5000) throw new Exception("barely moved: " + c.Travelled);
                if (inWall > 0) throw new Exception("stepped through a wall " + inWall + " times");
                CatArt.SaveSheet(IOPath.Combine(dir, "cat.png"));

                // the pictures: this plan's own cat under a window, and at somebody's feet
                if (Plan.Cat)
                {
                    foreach (PersonSim s in people.Sims) s.SayT = 0;
                    cat.Step(0.033, null);          // back from a ride it first takes up the shared timetable again; ask after that
                    cat.Ask(true);
                    for (int i = 0; i < 30000 && cat.ModeName != "Bask"; i++) cat.Step(0.033, null);
                    if (map.Suns.Count > 0 && cat.ModeName != "Bask") throw new Exception("asked to lie in the sun, but it is " + cat.ModeName);
                    for (int i = 0; i < 90; i++) cat.Step(0.033, null);
                    cat.InvalidateVisual();
                    UpdateLayout();
                    SavePng(root, IOPath.Combine(dir, "sun.png"));
                    if (people.Sims.Any(x => x.Seated && x.RoomNow >= 0))
                    {
                        cat.Ask(false);
                        for (int i = 0; i < 30000 && cat.ModeName != "Belly"; i++) cat.Step(0.033, null);
                        if (cat.ModeName != "Belly") throw new Exception("asked to go to somebody, but it is " + cat.ModeName);
                        for (int i = 0; i < 20; i++) cat.Step(0.033, null);
                        cat.InvalidateVisual();
                        people.InvalidateVisual();
                        UpdateLayout();
                        SavePng(root, IOPath.Combine(dir, "fuss.png"));
                    }
                }
            });
            step("search", delegate
            {
                string q = roomViews[0].TileList[0].Item.Name.ToLowerInvariant();
                search.Text = q;
                int n = Matches(q).Count;
                if (n < 1) throw new Exception("matches " + n);
            });
            step("hints", delegate
            {
                string a = PathInfo.Hint("\\\\192.168.0.10\\설계팀\\1팀\\A"), b = PathInfo.Hint("R:\\02. X"), c = PathInfo.Hint("\\\\192.168.0.20");
                if (a != "192.168.0.10 › 설계팀 › 1팀" || b != "R: 드라이브" || c != "192.168.0.20") throw new Exception(a + " | " + b + " | " + c);
                if (PathInfo.Kind("\\\\h\\s") != 1 || PathInfo.Kind("\\\\h\\s\\d") != 0 || PathInfo.Kind("R:\\") != 1 || PathInfo.Kind("https://a.b/c") != 2) throw new Exception("kind");
            });
            UpdateLayout();
            UpdateAxis();
            Dispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
            try { SavePng(root, IOPath.Combine(dir, "after.png")); log.AppendLine("ok   second snapshot"); }
            catch (Exception ex) { log.AppendLine("FAIL second snapshot: " + ex); }
            File.WriteAllText(IOPath.Combine(dir, "selftest.txt"), log.ToString(), Encoding.UTF8);
        }

        // ---------------------------------------------------------- status / search / keys
        public void SetStatus(string msg)
        {
            status.Text = msg;
            status.Foreground = Ui.B(Ui.Ink);
            if (statusTimer == null)
            {
                statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
                statusTimer.Tick += delegate { statusTimer.Stop(); status.Text = HintText; status.Foreground = Ui.B(Ui.Sub); };
            }
            statusTimer.Stop();
            statusTimer.Start();
        }

        List<Tile> Matches(string q)
        {
            var list = new List<Tile>();
            foreach (RoomView rv in roomViews)
                foreach (Tile t in rv.TileList)
                    if (t.Item.Name.ToLowerInvariant().Contains(q) || t.Item.Path.ToLowerInvariant().Contains(q)) list.Add(t);
            return list;
        }

        void ApplySearch(bool announce)
        {
            string q = search == null ? "" : search.Text.Trim().ToLowerInvariant();
            if (q.Length == 0)
            {
                foreach (RoomView rv in roomViews) foreach (Tile t in rv.TileList) t.Opacity = 1;
                return;
            }
            List<Tile> hit = Matches(q);
            foreach (RoomView rv in roomViews) foreach (Tile t in rv.TileList) t.Opacity = hit.Contains(t) ? 1 : 0.2;
            if (announce) SetStatus(hit.Count == 0 ? "찾는 폴더가 없어요" : hit.Count + "개 찾음  ·  Enter로 첫 번째 폴더 열기");
        }

        void OnKey(object s, KeyEventArgs e)
        {
            if (roomViews.Any(v => v.NameEditor != null && v.NameEditor.IsKeyboardFocusWithin)) return;       // a room's name is being typed: the keys are for that box
            if (today != null && today.IsKeyboardFocusWithin) return;
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { search.Focus(); search.SelectAll(); e.Handled = true; }
            else if (e.Key == Key.Escape && search.Text.Length > 0) { search.Clear(); e.Handled = true; }
            else if (e.Key == Key.Enter && search.IsKeyboardFocused && search.Text.Trim().Length > 0)
            {
                List<Tile> hit = Matches(search.Text.Trim().ToLowerInvariant());
                if (hit.Count > 0) Open(hit[0].Item);
                e.Handled = true;
            }
        }

        // ---------------------------------------------------------- open / add / drop
        public void Open(Item it)
        {
            string p = it.Path;
            if (string.IsNullOrWhiteSpace(p)) return;
            string label = it.Name;
            SetStatus("여는 중…  " + label);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Process.Start(new ProcessStartInfo(p) { UseShellExecute = true }); }
                catch (Exception ex)
                {
                    string m = ex.Message;
                    Dispatcher.BeginInvoke(new Action(delegate { SetStatus("열 수 없어요: " + label + "  —  " + m); }));
                }
            });
        }

        public static Tile FindTile(object source)
        {
            var d = source as DependencyObject;
            while (d != null && !(d is Tile) && !(d is RoomView))
                d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            return d as Tile;
        }

        bool AddPath(Room room, string path, int index)
        {
            path = (path ?? "").Trim().Trim('"');
            if (path.Length == 0) return false;
            foreach (Item e in room.Items) if (string.Equals(e.Path, path, StringComparison.OrdinalIgnoreCase)) return false;
            var it = new Item { Name = PathInfo.DefaultName(path), Path = path };
            if (index < 0 || index > room.Items.Count) room.Items.Add(it); else room.Items.Insert(index, it);
            return true;
        }

        public void HandleDrop(RoomView rv, DragEventArgs e)
        {
            Tile target = FindTile(e.OriginalSource);
            if (DragTile != null && e.Data.GetDataPresent(DragFormat))
            {
                Tile src = DragTile;
                if (target == src) return;
                src.Room.Items.Remove(src.Item);
                int at = target != null ? rv.Room.Items.IndexOf(target.Item) : -1;
                if (at < 0) rv.Room.Items.Add(src.Item); else rv.Room.Items.Insert(at, src.Item);
                e.Effects = DragDropEffects.Move;
                Commit();
                return;
            }
            var paths = new List<string>();
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var arr = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (arr != null) paths.AddRange(arr);
            }
            else if (e.Data.GetDataPresent(DataFormats.UnicodeText))
            {
                string text = e.Data.GetData(DataFormats.UnicodeText) as string;
                if (text != null)
                    foreach (string line in text.Split('\n'))
                    {
                        string v = line.Trim().Trim('"');
                        if (PathInfo.LooksLikePath(v)) paths.Add(v);
                    }
            }
            int index = target != null ? rv.Room.Items.IndexOf(target.Item) : -1, added = 0;
            foreach (string p in paths)
                if (AddPath(rv.Room, p, index < 0 ? -1 : index + added)) added++;
            // never report Move for things dragged in from Explorer
            e.Effects = added == 0 ? DragDropEffects.None : ((e.AllowedEffects & DragDropEffects.Link) != 0 ? DragDropEffects.Link : DragDropEffects.Copy);
            if (added > 0) { SetStatus(rv.Room.Name + "에 " + added + "개 넣었어요"); Commit(); }
            else SetStatus(paths.Count > 0 ? "이미 이 방에 있는 폴더예요" : "폴더 경로가 있는 항목만 넣을 수 있어요");
        }

        static List<string> ClipboardPaths()
        {
            var list = new List<string>();
            try
            {
                if (Clipboard.ContainsFileDropList()) foreach (string s in Clipboard.GetFileDropList()) list.Add(s);
                else if (Clipboard.ContainsText())
                    foreach (string line in Clipboard.GetText().Split('\n'))
                    {
                        string v = line.Trim().Trim('"');
                        if (PathInfo.LooksLikePath(v)) list.Add(v);
                    }
            }
            catch { }
            return list;
        }

        public void AddItemDialog(Room room)
        {
            string[] res = FormDialog.Ask(this, room.Name + "에 폴더 추가", new[] { "이름 (비워 두면 폴더 이름)", "경로  ·  예) \\\\192.168.0.10\\공유폴더  또는  R:\\프로젝트" }, new[] { "", "" }, 1);
            if (res == null) return;
            string path = res[1].Trim().Trim('"');
            if (path.Length == 0) return;
            var it = new Item { Name = res[0].Length > 0 ? res[0] : PathInfo.DefaultName(path), Path = path };
            room.Items.Add(it);
            Commit();
        }

        // ---------------------------------------------------------- menus
        static string Esc(string s) { return (s ?? "").Replace("_", "__"); }

        static MenuItem MI(string header, Action act)
        {
            var m = new MenuItem { Header = header };
            if (act != null) m.Click += delegate { act(); };
            return m;
        }

        ContextMenu lastMenu;

        void Popup(ContextMenu m, UIElement target, PlacementMode mode)
        {
            lastMenu = m;
            m.FontFamily = Ui.Body;
            m.FontSize = 12.5;
            m.PlacementTarget = target;
            m.Placement = mode;
            m.IsOpen = true;
        }

        public void ShowItemMenu(RoomView rv, Tile tile)
        {
            Item it = tile.Item;
            Room room = rv.Room;
            var m = new ContextMenu();
            m.Items.Add(MI("열기", delegate { Open(it); }));
            m.Items.Add(MI("경로 복사", delegate { try { Clipboard.SetText(it.Path); SetStatus("경로를 복사했어요"); } catch { } }));
            m.Items.Add(MI("이름·경로 수정…", delegate
            {
                string[] res = FormDialog.Ask(this, "폴더 수정", new[] { "이름", "경로" }, new[] { it.Name, it.Path }, 1);
                if (res == null || res[1].Length == 0) return;
                it.Path = res[1].Trim().Trim('"');
                it.Name = res[0].Length > 0 ? res[0] : PathInfo.DefaultName(it.Path);
                Commit();
            }));
            var move = new MenuItem { Header = "다른 방으로 옮기기" };
            foreach (Row row in Plan.Rows)
                foreach (Room other in row.Rooms)
                {
                    if (other == room) continue;
                    Room dest = other;
                    move.Items.Add(MI(Esc(other.Name), delegate { room.Items.Remove(it); dest.Items.Add(it); Commit(); }));
                }
            move.IsEnabled = move.Items.Count > 0;
            m.Items.Add(move);
            m.Items.Add(new Separator());
            m.Items.Add(MI("방에서 빼기", delegate { room.Items.Remove(it); SetStatus(it.Name + " — 방에서 뺐어요 (실제 폴더는 그대로예요)"); Commit(); }));
            Popup(m, tile, PlacementMode.MousePoint);
        }

        public void ShowRoomMenu(RoomView rv)
        {
            Room room = rv.Room;
            Row row = rv.Row;
            int ri = Plan.Rows.IndexOf(row), ci = row.Rooms.IndexOf(room);
            var m = new ContextMenu();
            m.Items.Add(MI("폴더 추가…", delegate { AddItemDialog(room); }));
            List<string> clip = ClipboardPaths();
            MenuItem paste = MI("복사한 폴더 붙여넣기", delegate
            {
                int added = 0;
                foreach (string p in clip) if (AddPath(room, p, -1)) added++;
                if (added > 0) { SetStatus(room.Name + "에 " + added + "개 넣었어요"); Commit(); }
            });
            paste.IsEnabled = clip.Count > 0;
            m.Items.Add(paste);
            m.Items.Add(new Separator());
            m.Items.Add(MI("방 이름 바꾸기…", delegate
            {
                string[] res = FormDialog.Ask(this, "방 이름 바꾸기", new[] { "방 이름" }, new[] { room.Name }, -1);
                if (res != null) NameRoom(room, res[0]);
            }));
            var color = new MenuItem { Header = "바닥 색" };
            foreach (Tone t in Tone.All)
            {
                Tone tt = t;
                MenuItem mi = MI(t.Label, delegate { room.Color = tt.Key; Commit(); });
                mi.Icon = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(4), Background = Ui.B(t.Floor), BorderBrush = Ui.B(t.Accent), BorderThickness = new Thickness(1.5) };
                color.Items.Add(mi);
            }
            m.Items.Add(color);
            var decor = new MenuItem { Header = "가구" };
            for (int i = 0; i < DecorKeys.Length; i++)
            {
                string key = DecorKeys[i];
                MenuItem mi = MI(DecorLabels[i], delegate { room.Decor = key; Commit(); });
                mi.IsChecked = room.Decor == key;
                decor.Items.Add(mi);
            }
            m.Items.Add(decor);
            var size = new MenuItem { Header = "크기" };
            size.Items.Add(MI("방 넓히기", delegate { room.Width = Store.Clamp(room.Width * 1.25, 0.4, 4); Commit(); }));
            size.Items.Add(MI("방 좁히기", delegate { room.Width = Store.Clamp(room.Width * 0.8, 0.4, 4); Commit(); }));
            size.Items.Add(new Separator());
            size.Items.Add(MI("이 줄 높이기", delegate { row.Height = Store.Clamp(row.Height * 1.2, 0.4, 4); Commit(); }));
            size.Items.Add(MI("이 줄 낮추기", delegate { row.Height = Store.Clamp(row.Height / 1.2, 0.4, 4); Commit(); }));
            m.Items.Add(size);
            var move = new MenuItem { Header = "방 옮기기" };
            MenuItem ml = MI("왼쪽으로", delegate { row.Rooms.RemoveAt(ci); row.Rooms.Insert(ci - 1, room); Commit(); });
            ml.IsEnabled = ci > 0;
            MenuItem mr = MI("오른쪽으로", delegate { row.Rooms.RemoveAt(ci); row.Rooms.Insert(ci + 1, room); Commit(); });
            mr.IsEnabled = ci < row.Rooms.Count - 1;
            MenuItem mu = MI("윗줄로", delegate { MoveRoomToRow(row, room, ri - 1); });
            mu.IsEnabled = ri > 0;
            MenuItem md = MI("아랫줄로", delegate { MoveRoomToRow(row, room, ri + 1); });
            md.IsEnabled = ri < Plan.Rows.Count - 1;
            move.Items.Add(ml); move.Items.Add(mr); move.Items.Add(mu); move.Items.Add(md);
            m.Items.Add(move);
            m.Items.Add(new Separator());
            m.Items.Add(MI("방 나누기…", delegate { SplitRoomDialog(row, room); }));
            var merge = new MenuItem { Header = "옆방과 합치기" };
            if (ci > 0)
            {
                Room leftRoom = row.Rooms[ci - 1];
                merge.Items.Add(MI("왼쪽 방  ·  " + Esc(leftRoom.Name), delegate { MergeRooms(row, room, leftRoom); }));
            }
            if (ci < row.Rooms.Count - 1)
            {
                Room rightRoom = row.Rooms[ci + 1];
                merge.Items.Add(MI("오른쪽 방  ·  " + Esc(rightRoom.Name), delegate { MergeRooms(row, room, rightRoom); }));
            }
            merge.IsEnabled = merge.Items.Count > 0;
            m.Items.Add(merge);
            m.Items.Add(MI("오른쪽에 방 추가…", delegate { AddRoom(row, ci + 1); }));
            m.Items.Add(MI("아래에 새 줄 추가…", delegate { var nr = new Row(); Plan.Rows.Insert(ri + 1, nr); AddRoom(nr, 0); }));
            m.Items.Add(new Separator());
            m.Items.Add(MI("방 없애기", delegate { DeleteRoom(row, room); }));
            Popup(m, rv, PlacementMode.MousePoint);
        }

        void ShowMainMenu()
        {
            var m = new ContextMenu();
            m.Items.Add(MI("방 추가…", delegate { AddRoomAtEnd(); }));
            m.Items.Add(MI("평면 구성 바꾸기…  ·  방 " + LayoutDialog.MinRooms + "~" + LayoutDialog.MaxRooms + "개", delegate { ChangeLayout(); }));
            m.Items.Add(MI("방 이름 한꺼번에 바꾸기…", delegate { NameRooms(false); }));
            m.Items.Add(MI("즐겨찾기 폴더 가져오기 (새 방)", delegate { ImportQuickAccess(); }));
            m.Items.Add(MI("평면도 이름 바꾸기…", delegate { RenamePlan(); }));
            m.Items.Add(new Separator());
            MenuItem pin = MI("바탕화면에 붙이기 (다른 창 뒤에 깔림)", delegate { TogglePin(); });
            pin.IsChecked = Plan.Pinned;
            m.Items.Add(pin);
            bool auto = AutoStart;
            MenuItem au = MI("윈도우 시작할 때 자동 실행", delegate { SetAutoStart(!auto); Plan.AutoStart = !auto; Save(); SetStatus(!auto ? "이제 윈도우를 켜면 자동으로 켜져요" : "자동 실행을 껐어요"); });
            au.IsChecked = auto;
            m.Items.Add(au);
            MenuItem bgm = MI("창을 닫아도 계속 켜 두기 (알림 영역 아이콘)", delegate
            {
                Plan.Background = !Plan.Background;
                Save();
                SetStatus(Plan.Background ? "창을 닫아도 알림 영역에서 계속 켜져 있어요" : "이제 창을 닫으면 완전히 꺼져요");
            });
            bgm.IsChecked = Plan.Background;
            m.Items.Add(bgm);
            var cm = new MenuItem { Header = "고양이" };
            MenuItem loose = MI("풀어놓기", delegate { Plan.Cat = !Plan.Cat; ApplyCat(); Save(); });
            loose.IsChecked = Plan.Cat;
            cm.Items.Add(loose);
            cm.Items.Add(new Separator());
            MenuItem sweet = MI("지금 사람 곁에 가서 애교 부리기", delegate { cat.Ask(false); SetStatus("고양이가 자리에 앉아 있는 사람을 찾아가요"); });
            sweet.IsEnabled = Plan.Cat && Plan.People.Count > 0;
            cm.Items.Add(sweet);
            MenuItem bask = MI("지금 창가에서 햇볕 쬐기", delegate { cat.Ask(true); SetStatus("고양이가 창가로 가요  ·  평소에는 낮(7~18시)에만 가요"); });
            bask.IsEnabled = Plan.Cat;
            cm.Items.Add(bask);
            m.Items.Add(cm);
            MenuItem tdm = MI("체크리스트 보이기 (오른쪽)", delegate { ToggleTodo(); });
            tdm.IsChecked = Plan.TodoShown;
            m.Items.Add(tdm);
            var ppl = new MenuItem { Header = "동료 캐릭터" };
            for (int i = 0; i < Plan.People.Count; i++)
            {
                Person who = Plan.People[i];
                int idx = i;
                var pm = new MenuItem { Header = Esc(who.Name) };
                MenuItem send = MI("지금 쉬러 보내기", delegate { people.ForceBreak(idx); SetStatus(who.Name + " — " + Math.Round(who.BreakFor, 1) + "분 쉬고 와요"); });
                send.IsEnabled = PersonSim.Kinds(who).Count > 0;
                pm.Items.Add(send);
                MenuItem say = MI("한마디 남기기… (1시간)", delegate { WriteNote(who); });
                say.IsEnabled = Plan.Me.Length == 0 || IsMe(who);
                pm.Items.Add(say);
                pm.Items.Add(MI("수정…", delegate { EditPerson(who); }));
                pm.Items.Add(MI("삭제", delegate { Plan.People.Remove(who); ApplyPeople(); Save(); }));
                ppl.Items.Add(pm);
            }
            if (Plan.People.Count > 0) ppl.Items.Add(new Separator());
            ppl.Items.Add(MI("내 캐릭터 고르기…  ·  " + (Plan.Me.Length > 0 ? Esc(Plan.Me) : "아직 안 고름"), delegate { AskMe(false); }));
            ppl.Items.Add(MI("한마디 같이 보기…  ·  " + (Plan.NoteShare.Length == 0 ? "이 PC에만" : Notes.IsWeb(Plan.NoteShare) ? "웹 주소" : Esc(Plan.NoteShare)) + (noteError != null ? "  (지금 읽을 수 없음)" : ""), delegate { EditNoteShare(); }));
            int lunchA, lunchB;
            bool hasLunch = LunchSpot.ParseSpan(Plan.Lunch, out lunchA, out lunchB);
            ppl.Items.Add(MI("같이 점심 먹는 시간…  ·  " + (hasLunch ? LunchSpot.TimeText(lunchA) + "~" + LunchSpot.TimeText(lunchB) : "없음"), delegate { EditLunch(); }));
            MenuItem eatNow = MI("지금 모여서 먹어 보기 (5분)", delegate { people.ForceLunch(5); SetStatus("다 같이 식탁으로 모여요  ·  다 앉고 5분 뒤에 자리로 돌아가요"); });
            eatNow.IsEnabled = Plan.People.Count > 0;
            ppl.Items.Add(eatNow);
            MenuItem study = MI("목요일 점심시간에는 밥 대신 스터디", delegate
            {
                Plan.Study = !Plan.Study;
                people.StudyOn = Plan.Study;
                Save();
                SetStatus(!Plan.Study ? "목요일에도 점심을 먹어요"
                    : hasLunch ? "목요일 " + LunchSpot.TimeText(lunchA) + "~" + LunchSpot.TimeText(lunchB) + " 에는 다 같이 모여서 스터디를 해요" : "점심 먹는 시간을 정해 두면 목요일 그 시간에 스터디를 해요");
            });
            study.IsChecked = Plan.Study;
            ppl.Items.Add(study);
            MenuItem studyNow = MI("지금 스터디해 보기 (5분)", delegate { people.Force(Gather.Study, 5); SetStatus("다 같이 책을 들고 모여요  ·  다 앉고 5분 뒤에 자리로 돌아가요"); });
            studyNow.IsEnabled = Plan.People.Count > 0;
            ppl.Items.Add(studyNow);
            MenuItem treeNow = MI("지금 트리 꾸미기 (5분)  ·  12/25까지 매일 16~18시 중 30분" + (Gather.TreeTime(DateTime.Today.AddHours(17)) || (DateTime.Today.Month == 12 && DateTime.Today.Day >= Gather.TreeFirstDay && DateTime.Today.Day <= Gather.TreeLastDay) ? "  ·  오늘 " + Gather.TreeText(DateTime.Today) : ""), delegate { people.Force(Gather.Tree, 5); SetStatus("다 같이 모여서 크리스마스 트리를 꾸며요"); });
            treeNow.IsEnabled = Plan.People.Count > 0;
            ppl.Items.Add(treeNow);
            MenuItem iglooNow = MI("지금 이글루 만들기 (5분)  ·  12/31까지 매일 10~16시 (점심은 그대로)", delegate { people.Force(Gather.Igloo, 5); SetStatus("다 같이 모여서 이글루를 만들어요" + (Plan.Visitor.Length > 0 ? "  ·  " + Plan.Visitor + "도 와요" : "")); });
            iglooNow.IsEnabled = Plan.People.Count > 0;
            ppl.Items.Add(iglooNow);
            if (Plan.RideHome.Length > 0)
            {
                MenuItem rideNow = MI("지금 " + Esc(Plan.RideHome) + " " + (Plan.CatName.Length > 0 ? Esc(Plan.CatName) : "고양이") + " 타고 퇴근해 보기  ·  매일 " + (Plan.RideAt.Length > 0 ? Esc(Plan.RideAt) : "-"),
                    delegate { people.ForceRide(); SetStatus(Plan.RideHome + "이(가) " + (Plan.CatName.Length > 0 ? Plan.CatName : "고양이") + " 등에 타고 퇴근해요  ·  2분 뒤 자리로 돌아와요"); });
                rideNow.IsEnabled = Plan.Cat && Plan.People.Any(x => string.Equals((x.Name ?? "").Trim(), Plan.RideHome, StringComparison.OrdinalIgnoreCase));
                string catCalled = Plan.CatName.Length > 0 ? Plan.CatName : "고양이";
                MenuItem tourNow = MI("지금 " + Esc(Plan.RideHome) + " " + Esc(catCalled) + " 타고 사무실 한 바퀴  ·  하루 한 번 (오늘 " + LunchSpot.TimeText(people.TourMinute(DateTime.Today)) + ")",
                    delegate { people.ForceTour(); SetStatus(Plan.RideHome + "이(가) " + catCalled + " 타고 사무실을 한 바퀴 돌아요  ·  자리에 앉아 있을 때 출발해요"); });
                tourNow.IsEnabled = rideNow.IsEnabled;
                ppl.Items.Add(rideNow);
                ppl.Items.Add(tourNow);
            }
            if (Plan.Visitor.Length > 0 && Plan.VisitTo.Length > 0)
            {
                int vm = people.VisitMinute(DateTime.Today);
                MenuItem visitNow = MI("지금 " + Esc(Plan.Visitor) + " 부르기  ·  하루 한 번 (오늘 " + LunchSpot.TimeText(vm) + ")", delegate { CallVisitor(); });
                visitNow.IsEnabled = Plan.People.Any(x => string.Equals((x.Name ?? "").Trim(), Plan.VisitTo, StringComparison.OrdinalIgnoreCase));
                ppl.Items.Add(visitNow);
            }
            string coffeeToday = Gather.CoffeeText(DateTime.Now, hasLunch ? lunchA : -1, hasLunch ? lunchB : -1);
            MenuItem coffee = MI("가끔 모여서 커피타임 (수·목에는 더 자주)" + (Plan.Coffee && coffeeToday.Length > 0 ? "  ·  오늘 " + coffeeToday : ""), delegate
            {
                Plan.Coffee = !Plan.Coffee;
                people.CoffeeOn = Plan.Coffee;
                Save();
                SetStatus(Plan.Coffee ? "하루에 두 번쯤, 수·목요일에는 네 번쯤 모여서 커피를 마시며 얘기해요" : "이제 커피타임에 모이지 않아요");
            });
            coffee.IsChecked = Plan.Coffee;
            ppl.Items.Add(coffee);
            MenuItem coffeeNow = MI("지금 커피타임 갖기 (5분)", delegate { people.Force(Gather.Coffee, 5); SetStatus("다 같이 모여서 커피를 마시며 얘기해요  ·  다 앉고 5분 뒤에 자리로 돌아가요"); });
            coffeeNow.IsEnabled = Plan.People.Count > 0;
            ppl.Items.Add(coffeeNow);
            ppl.Items.Add(new Separator());
            MenuItem addPerson = MI("새 동료 추가…", delegate { EditPerson(null); });
            addPerson.IsEnabled = Plan.People.Count < 6;
            ppl.Items.Add(addPerson);
            m.Items.Add(ppl);
            MenuItem mono = MI("흑백 톤 (캐릭터·고양이는 컬러)", delegate { SetMono(!Plan.Mono); });
            mono.IsChecked = Plan.Mono;
            m.Items.Add(mono);
            double opacityBefore = Plan.Opacity;
            var op = new MenuItem { Header = "투명도" };
            var opText = new TextBlock { Width = 84, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Text = "불투명도 " + (int)Math.Round(Plan.Opacity * 100) + "%" };
            var slider = new Slider { Minimum = 30, Maximum = 100, Value = Math.Round(Plan.Opacity * 100), Width = 150, SmallChange = 5, LargeChange = 10, TickFrequency = 5, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Focusable = false };
            slider.ValueChanged += delegate
            {
                Plan.Opacity = slider.Value / 100;
                opText.Text = "불투명도 " + (int)slider.Value + "%";
                ApplyOpacity();
            };
            var opRow = new StackPanel { Orientation = Orientation.Horizontal };
            opRow.Children.Add(slider);
            opRow.Children.Add(opText);
            op.Items.Add(new MenuItem { Header = opRow, StaysOpenOnClick = true });
            op.Items.Add(new Separator());
            foreach (int pct in new[] { 100, 90, 80, 70, 60, 50, 40 })
            {
                int v = pct;
                MenuItem oi = MI(v == 100 ? "또렷하게 (100%)" : v + "%", delegate { SetOpacity(v / 100.0); });
                oi.IsChecked = Math.Abs(Plan.Opacity * 100 - v) < 0.5;
                op.Items.Add(oi);
            }
            m.Items.Add(op);
            m.Closed += delegate { if (Plan.Opacity != opacityBefore) Save(); };
            m.Items.Add(new Separator());
            m.Items.Add(MI("설정 파일 열기 (plan.json)", delegate { Save(); try { Process.Start("notepad.exe", "\"" + Store.FilePath + "\""); } catch { } }));
            m.Items.Add(MI("설정 파일 다시 읽기", delegate { loadError = null; LoadPlan(); Tone.Mono = Plan.Mono; Notes.Key = Plan.NoteKey; root.Background = PaperBrush(); Rebuild(); ApplyCat(); ApplyPeople(); ApplyTodo(); ApplyOpacity(); SetStatus(loadError == null ? "다시 읽었어요" : "plan.json을 읽지 못했어요: " + loadError); }));
            m.Items.Add(new Separator());
            m.Items.Add(MI("업데이트 확인  ·  지금 " + Updater.Text(Updater.Current) + (Updater.IsDev ? " (개발판)" : ""), delegate { CheckUpdate(true); }));
            MenuItem ua = MI("새 버전이 올라오면 자동으로 업데이트 (10분마다 확인)", delegate { Plan.AutoUpdate = !Plan.AutoUpdate; Save(); });
            ua.IsChecked = Plan.AutoUpdate;
            m.Items.Add(ua);
            m.Items.Add(MI("GitHub 페이지 열기", delegate { try { Process.Start(Updater.Site); } catch { } }));
            m.Items.Add(new Separator());
            m.Items.Add(MI("끝내기", delegate { Quit(); }));
            Popup(m, menuBtn, PlacementMode.Bottom);
        }

        // ---------------------------------------------------------- whole-plan layout
        int RoomCount { get { return Plan.Rows.Sum(r => r.Rooms.Count); } }

        bool CanAddRooms(int more)
        {
            if (RoomCount + more <= LayoutDialog.MaxRooms) return true;
            SetStatus("방은 " + LayoutDialog.MaxRooms + "개까지 둘 수 있어요 (지금 " + RoomCount + "개)");
            return false;
        }

        bool CanRemoveRoom()
        {
            if (RoomCount > LayoutDialog.MinRooms) return true;
            SetStatus("방은 " + LayoutDialog.MinRooms + "개 이상 있어야 해요");
            return false;
        }

        static string NewRoomName(IEnumerable<Room> rooms)
        {
            var names = new HashSet<string>(rooms.Select(x => x.Name));
            if (!names.Contains("새 방")) return "새 방";
            for (int i = 2; ; i++) if (!names.Contains("새 방 " + i)) return "새 방 " + i;
        }

        // Puts the rooms into rows of the given sizes. The rooms keep their order; if there are too many, the last ones
        // are folded into the last room that stays; if there are too few, empty rooms are added. Returns how many were added
        // (negative: how many went).
        int ApplyLayout(int[] shape)
        {
            var all = new List<Room>();
            foreach (Row r in Plan.Rows) all.AddRange(r.Rooms);
            int n = shape.Sum(), before = all.Count;
            if (n < 1 || shape.Any(k => k < 1)) return 0;
            if (all.Count > n)
            {
                Room keep = all[n - 1];
                for (int i = n; i < all.Count; i++)
                    foreach (Item it in all[i].Items)
                        if (!keep.Items.Any(x => string.Equals(x.Path, it.Path, StringComparison.OrdinalIgnoreCase))) keep.Items.Add(it);
                all.RemoveRange(n, all.Count - n);
            }
            var used = new HashSet<string>();
            foreach (Room r in all) used.Add(r.Color);
            while (all.Count < n)
            {
                Tone tone = Tone.Unused(used, all.Count);
                used.Add(tone.Key);
                all.Add(new Room { Name = NewRoomName(all), Color = tone.Key, Decor = DecorKeys[all.Count % (DecorKeys.Length - 1)] });
            }
            List<double> heights = Plan.Rows.Select(r => r.Height).ToList();
            Plan.Rows.Clear();
            int at = 0;
            for (int i = 0; i < shape.Length; i++)
            {
                var row = new Row { Height = i < heights.Count ? heights[i] : 1.0 };
                for (int k = 0; k < shape[i]; k++) row.Rooms.Add(all[at++]);
                Plan.Rows.Add(row);
            }
            return n - before;
        }

        void ChangeLayout()
        {
            var all = new List<Room>();
            foreach (Row r in Plan.Rows) all.AddRange(r.Rooms);
            var d = new LayoutDialog(this, all, Plan.Rows.Select(r => r.Rooms.Count).ToArray());
            if (d.ShowDialog() != true || d.Result == null) return;
            int before = all.Count, diff = ApplyLayout(d.Result);
            string shape = string.Join(" + ", d.Result);
            SetStatus(diff > 0 ? "빈 방 " + diff + "개를 더해 " + shape + " 모양으로 바꿨어요  ·  방 이름을 누르면 바꿀 수 있어요"
                : diff < 0 ? "방을 " + (before + diff) + "개(" + shape + ")로 줄였어요  ·  없어진 방의 바로가기는 마지막 방으로 옮겼어요"
                : "방 배치를 " + shape + " 모양으로 바꿨어요");
            Commit();
        }

        // ---------------------------------------------------------- room operations
        void AddRoomAtEnd()
        {
            if (!CanAddRooms(1)) return;
            Row row = Plan.Rows.Count > 0 ? Plan.Rows[Plan.Rows.Count - 1] : null;
            if (row == null || row.Rooms.Count >= 4) { row = new Row(); Plan.Rows.Add(row); }
            AddRoom(row, row.Rooms.Count);
        }

        void AddRoom(Row row, int index)
        {
            string[] res = CanAddRooms(1) ? FormDialog.Ask(this, "방 추가", new[] { "방 이름" }, new[] { "새 방" }, -1) : null;
            if (res == null || res[0].Length == 0)
            {
                if (row.Rooms.Count == 0) Plan.Rows.Remove(row);
                return;
            }
            var used = new HashSet<string>();
            int count = 0;
            foreach (Row r in Plan.Rows) foreach (Room x in r.Rooms) { used.Add(x.Color); count++; }
            Tone tone = Tone.All.FirstOrDefault(t => !used.Contains(t.Key)) ?? Tone.All[count % Tone.All.Length];
            var room = new Room { Name = res[0], Color = tone.Key, Decor = DecorKeys[count % (DecorKeys.Length - 1)] };
            row.Rooms.Insert(Math.Min(index, row.Rooms.Count), room);
            Commit();
        }

        void MoveRoomToRow(Row from, Room room, int toIndex)
        {
            Row to = Plan.Rows[toIndex];
            from.Rooms.Remove(room);
            to.Rooms.Add(room);
            if (from.Rooms.Count == 0) Plan.Rows.Remove(from);
            Commit();
        }

        void DeleteRoom(Row row, Room room)
        {
            if (!CanRemoveRoom()) return;
            if (room.Items.Count > 0)
            {
                var r = MessageBox.Show(this, "'" + room.Name + "' 방과 안에 있는 바로가기 " + room.Items.Count + "개를 없앨까요?\n(실제 폴더는 지워지지 않아요)", "방 없애기", MessageBoxButton.OKCancel, MessageBoxImage.Question);
                if (r != MessageBoxResult.OK) return;
            }
            row.Rooms.Remove(room);
            if (row.Rooms.Count == 0) Plan.Rows.Remove(row);
            if (Plan.Rows.Count == 0) { var nr = new Row(); nr.Rooms.Add(new Room()); Plan.Rows.Add(nr); }
            Commit();
        }

        void ImportQuickAccess()
        {
            if (!CanAddRooms(1)) return;
            var room = new Room { Name = "즐겨찾기", Color = "sand", Decor = "shelf" };
            try
            {
                Type t = Type.GetTypeFromProgID("Shell.Application");
                dynamic shell = Activator.CreateInstance(t);
                dynamic ns = shell.NameSpace("shell:::{679f85cb-0220-4080-b29b-5540cc05aab6}");
                foreach (dynamic it in ns.Items())
                {
                    bool folder = it.IsFolder;
                    string path = it.Path, name = it.Name;
                    if (!folder || string.IsNullOrEmpty(path) || !PathInfo.LooksLikePath(path)) continue;
                    room.Items.Add(new Item { Name = name, Path = path });
                }
            }
            catch (Exception ex) { SetStatus("즐겨찾기를 읽지 못했어요: " + ex.Message); return; }
            if (room.Items.Count == 0) { SetStatus("가져올 즐겨찾기 폴더가 없어요"); return; }
            var row = new Row();
            row.Rooms.Add(room);
            Plan.Rows.Add(row);
            SetStatus("즐겨찾기 " + room.Items.Count + "개를 새 방으로 가져왔어요 — 끌어서 다른 방으로 옮기세요");
            Commit();
        }

        // ---------------------------------------------------------- split / merge rooms
        // Replaces room with one room per name; assign[i] says which of them gets item i.
        List<Room> SplitRoom(Row row, Room room, IList<string> names, int[] assign)
        {
            int at = row.Rooms.IndexOf(room), count = 0;
            var used = new HashSet<string>();
            foreach (Row r in Plan.Rows) foreach (Room x in r.Rooms) { used.Add(x.Color); count++; }
            var parts = new List<Room>();
            double w = Store.Clamp(room.Width / names.Count, 0.4, 4);
            int decor = Array.IndexOf(DecorKeys, room.Decor);
            for (int i = 0; i < names.Count; i++)
            {
                var part = new Room { Name = names[i], Width = w, Color = room.Color, Decor = room.Decor };
                if (i > 0)
                {
                    Tone tone = Tone.All.FirstOrDefault(t => !used.Contains(t.Key)) ?? Tone.All[(count + i) % Tone.All.Length];
                    used.Add(tone.Key);
                    part.Color = tone.Key;
                    part.Decor = DecorKeys[(decor + i + DecorKeys.Length) % (DecorKeys.Length - 1)];
                }
                parts.Add(part);
            }
            for (int i = 0; i < room.Items.Count; i++)
            {
                int to = assign != null && i < assign.Length ? assign[i] : 0;
                parts[to < 0 || to >= parts.Count ? 0 : to].Items.Add(room.Items[i]);
            }
            row.Rooms.RemoveAt(at);
            row.Rooms.InsertRange(at, parts);
            return parts;
        }

        void SplitRoomDialog(Row row, Room room)
        {
            var d = new SplitDialog(this, room);
            if (d.ShowDialog() != true || d.Names.Count < 2) return;
            if (!CanAddRooms(d.Names.Count - 1)) return;
            SplitRoom(row, room, d.Names, d.Assign);
            SetStatus("'" + room.Name + "' 방을 " + d.Names.Count + "칸으로 나눴어요  ·  폴더는 끌어서 다른 칸으로 옮길 수 있어요");
            Commit();
        }

        // other disappears; its folders move into keep
        static void MergeInto(Row row, Room keep, Room other)
        {
            foreach (Item it in other.Items)
                if (!keep.Items.Any(x => string.Equals(x.Path, it.Path, StringComparison.OrdinalIgnoreCase))) keep.Items.Add(it);
            keep.Width = Store.Clamp(keep.Width + other.Width, 0.4, 4);
            row.Rooms.Remove(other);
        }

        void MergeRooms(Row row, Room keep, Room other)
        {
            if (!CanRemoveRoom()) return;
            MergeInto(row, keep, other);
            SetStatus("'" + other.Name + "' 방을 '" + keep.Name + "' 방에 합쳤어요");
            Commit();
        }

        // ---------------------------------------------------------- opacity / title
        void ApplyOpacity()
        {
            if (hwnd == IntPtr.Zero) return;
            try { SetWindowAlpha(Plan.Opacity); } catch { }
        }

        // WPF takes the layered style off any window it did not make layered itself (see WndProc), so say when it is wanted.
        void SetWindowAlpha(double v)
        {
            if (v < 0.995) layeredOk = true;
            Native.SetOpacity(hwnd, v);
        }

        void SetOpacity(double v)
        {
            Plan.Opacity = Store.Clamp(v, 0.3, 1);
            ApplyOpacity();
            Save();
        }

        void RenamePlan()
        {
            string[] res = FormDialog.Ask(this, "평면도 이름 바꾸기", new[] { "평면도 이름" }, new[] { Plan.Title }, -1);
            if (res == null || res[0].Length == 0) return;
            Plan.Title = res[0];
            Title = Plan.Title;
            titleText.Text = Plan.Title;
            if (footerTitle != null) footerTitle.Text = Plan.Title;
            Save();
        }

        // ---------------------------------------------------------- updates
        FrameworkElement BuildUpdateBar()
        {
            var st = (Style)FindResource("DlgBtn");
            updateText = new TextBlock { FontSize = 14, Foreground = Ui.B(Ui.Ink), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, MaxWidth = 380, Margin = new Thickness(0, 10, 0, 0) };
            updateYes = new Button { Content = "지금 업데이트", Style = st, Height = 36, MinWidth = 130, FontSize = 13.5, Background = Ui.B(Ui.Ink), Foreground = Brushes.White };
            updateNo = new Button { Content = "나중에", Style = st, Height = 36, MinWidth = 90, FontSize = 13.5, Margin = new Thickness(8, 0, 0, 0) };
            updateYes.Click += delegate { DoUpdate(); };
            updateNo.Click += delegate
            {
                StopAutoUpdate();
                if (pending != null) skippedTag = pending.Tag;
                pending = null;
                updateBar.Visibility = Visibility.Collapsed;
            };
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new Border
            {
                Width = 52, Height = 52, CornerRadius = new CornerRadius(26), Background = Ui.B(Ui.C(0xFDE7DD)), HorizontalAlignment = HorizontalAlignment.Center,
                Child = new TextBlock { Text = "\uE896", FontFamily = Ui.Icons, FontSize = 24, Foreground = Ui.B(Ui.C(0xE0704A)), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            });
            sp.Children.Add(new TextBlock { Text = "새 버전이 나왔어요", FontFamily = Ui.Head, FontSize = 19, FontWeight = FontWeights.ExtraBold, Foreground = Ui.B(Ui.Ink), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) });
            sp.Children.Add(updateText);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0) };
            btns.Children.Add(updateYes);
            btns.Children.Add(updateNo);
            sp.Children.Add(btns);
            var card = new Border
            {
                Child = sp, Background = Brushes.White, BorderBrush = Ui.B(Ui.C(0xE0704A)), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(18),
                Padding = new Thickness(36, 26, 36, 24), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MinWidth = 380,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 30, ShadowDepth = 6, Opacity = 0.28 }
            };
            // over the whole plan, dimmed, so it cannot be missed
            updateBar = new Border { Child = card, Background = Ui.B(Color.FromArgb(110, 40, 32, 26)), Visibility = Visibility.Collapsed };
            return updateBar;
        }

        // once the window is up (normal runs only)
        void StartUp()
        {
            if (App.Updated) SetStatus("새 버전(" + Updater.Text(Updater.Current) + ")으로 업데이트했어요");
            if (!App.Quiet || App.Updated)
                ThreadPool.QueueUserWorkItem(delegate { try { Updater.Seed("새 버전"); } catch { } });
            if (Plan.Hidden) Plan.Hidden = false;
            // keep what a first run starts with (a team's starting plan above all), even if nothing is changed in it
            bool welcome = firstRun && !App.Quiet;
            if (firstRun) { firstRun = false; Save(); }
            if (Plan.Pinned && !App.Quiet) Dispatcher.BeginInvoke(new Action(BringToFront), DispatcherPriority.ApplicationIdle);
            Dispatcher.BeginInvoke(new Action(delegate { calmStart = false; }), DispatcherPriority.ApplicationIdle);
            // the rooms a first run starts with are only a suggestion: ask what they should be called
            // then "who are you?" once (one after the other: each is a window that waits for an answer)
            bool askMe = !App.Quiet && !Plan.MeAsked && Plan.Me.Length == 0 && Plan.People.Count > 0;
            if (welcome || askMe)
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    if (welcome) NameRooms(true);
                    if (askMe) AskMe(true);
                }), DispatcherPriority.ApplicationIdle);
        }

        // ---------------------------------------------------------- staying on in the background
        // Called once for a normal run, whether or not the window is shown yet: tray icon, autostart, update checks.
        public void StartBackground()
        {
            Updater.CleanOld();
            if (Plan.AutoStart && !AutoStart) SetAutoStart(true);
            BuildTray();
            var first = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            first.Tick += delegate
            {
                first.Stop();
                if (Plan.AutoUpdate && !Updater.IsDev) CheckUpdate(false);
            };
            first.Start();
            updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(10) };
            updateTimer.Tick += delegate { if (Plan.AutoUpdate && !Updater.IsDev && pending == null) CheckUpdate(false); };
            updateTimer.Start();
            StartNotes();
        }

        public bool HasTray { get { return tray != null; } }

        void BuildTray()
        {
            try
            {
                tray = new System.Windows.Forms.NotifyIcon();
                using (var ms = new MemoryStream())
                {
                    Logo.WriteIco(ms);
                    ms.Position = 0;
                    tray.Icon = new System.Drawing.Icon(ms, System.Windows.Forms.SystemInformation.SmallIconSize);
                }
                tray.Text = Plan.Title.Length > 60 ? Plan.Title.Substring(0, 60) : Plan.Title;
                var menu = new System.Windows.Forms.ContextMenuStrip();
                menu.Items.Add("열기", null, delegate { BringToFront(); });
                menu.Items.Add("새 버전 확인", null, delegate { BringToFront(); CheckUpdate(true); });
                menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
                menu.Items.Add("끝내기", null, delegate { Quit(); });
                tray.ContextMenuStrip = menu;
                tray.MouseClick += delegate(object s, System.Windows.Forms.MouseEventArgs e) { if (e.Button == System.Windows.Forms.MouseButtons.Left) BringToFront(); };
                tray.BalloonTipClicked += delegate { BringToFront(); };
                tray.Visible = true;
            }
            catch
            {
                if (tray != null) { try { tray.Dispose(); } catch { } }
                tray = null;
            }
        }

        void HideToTray()
        {
            Hide();
            if (!Plan.Hidden) { Plan.Hidden = true; Save(); }      // a quiet start with Windows then keeps it put away
            if (tray == null || trayHintShown) return;
            trayHintShown = true;
            try { tray.ShowBalloonTip(4000, Plan.Title, "창은 닫았지만 계속 켜져 있어요. 이 아이콘을 누르면 다시 열려요.", System.Windows.Forms.ToolTipIcon.None); } catch { }
        }

        // really quit (closing the window normally only hides it)
        public void Quit()
        {
            Quitting = true;
            Close();
        }

        // ---------------------------------------------------------- coworkers
        // when everybody eats together, and where
        void EditLunch()
        {
            int a, b;
            bool has = LunchSpot.ParseSpan(Plan.Lunch, out a, out b);
            string[] res = FormDialog.Ask(this, "같이 점심 먹는 시간", new[] { "시작  (예: 11:30 · 비우면 모이지 않음)", "끝  (예: 12:00)", "모이는 방 이름  (비우면 알아서 고름)" },
                new[] { has ? LunchSpot.TimeText(a) : "", has ? LunchSpot.TimeText(b) : "", Plan.LunchRoom }, -1);
            if (res == null) return;
            string room = res[2], msg;
            if (res[0].Length == 0)
            {
                Plan.Lunch = "";
                msg = "이제 점심시간에 모이지 않아요";
            }
            else
            {
                if (!LunchSpot.ParseTime(res[0], out a) || !LunchSpot.ParseTime(res[1], out b) || a == b)
                {
                    SetStatus("시간은 11:30 처럼 적어 주세요");
                    return;
                }
                Plan.Lunch = LunchSpot.TimeText(a) + "-" + LunchSpot.TimeText(b);
                msg = LunchSpot.TimeText(a) + "~" + LunchSpot.TimeText(b) + " 에 다 같이 모여서 점심을 먹어요" + (Plan.Study ? " (목요일에는 스터디)" : "");
            }
            if (room.Length > 0 && !Plan.Rows.Any(r => r.Rooms.Any(x => string.Equals(x.Name.Trim(), room, StringComparison.OrdinalIgnoreCase))))
            {
                msg += "  ·  '" + room + "' 방이 없어서 방은 알아서 골라요";
                room = "";
            }
            Plan.LunchRoom = room;
            people.SetLunch(Plan.Lunch, Plan.LunchRoom);
            Save();
            SetStatus(msg);
        }

        void EditPerson(Person who)
        {
            bool isNew = who == null;
            Person p = who ?? new Person();
            var rooms = new List<string>();
            foreach (Row r in Plan.Rows) foreach (Room x in r.Rooms) if (!rooms.Contains(x.Name)) rooms.Add(x.Name);
            var d = new PersonDialog(this, p, rooms, isNew);
            if (d.ShowDialog() != true) return;
            if (isNew) Plan.People.Add(p);
            ApplyPeople();
            Save();
        }

        void CheckUpdate(bool manual)
        {
            if (checking || updating) return;
            checking = true;
            if (manual) SetStatus("새 버전이 있는지 확인하는 중…");
            ThreadPool.QueueUserWorkItem(delegate
            {
                Updater.Info info = null;
                string error = null;
                try { info = Updater.Check(); }
                catch (Exception ex) { error = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    checking = false;
                    if (error != null || info == null)
                    {
                        if (manual) SetStatus("새 버전을 확인하지 못했어요" + (error != null ? ": " + error : ""));
                        return;
                    }
                    if (info.Version <= Updater.Current)
                    {
                        if (manual) SetStatus("지금 쓰는 " + Updater.Text(Updater.Current) + " 버전이 최신이에요");
                        return;
                    }
                    if (!manual && info.Tag == skippedTag) return;
                    ShowUpdate(info);
                    if (!manual && Plan.AutoUpdate) StartAutoUpdate();
                }));
            });
        }

        void ShowUpdate(Updater.Info info)
        {
            pending = info;
            updateText.Text = "지금 " + Updater.Text(Updater.Current) + "  →  새 버전 " + Updater.Text(info.Version) + (info.Notes.Length > 0 ? "\n\n" + info.Notes : "");
            updateYes.IsEnabled = updateNo.IsEnabled = true;
            updateBar.Visibility = Visibility.Visible;
            if (tray != null && !IsActive)
                try { tray.ShowBalloonTip(6000, Plan.Title, "새 버전(" + Updater.Text(info.Version) + ")이 올라왔어요. 눌러서 열면 바로 업데이트할 수 있어요.", System.Windows.Forms.ToolTipIcon.None); } catch { }
        }

        // a new version found by itself: it goes in after a short countdown (unless "later" is pressed), and waits while
        // something is being typed
        DispatcherTimer autoTimer;
        int autoLeft;
        void StartAutoUpdate()
        {
            if (autoTimer != null) return;
            autoLeft = 20;
            autoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            autoTimer.Tick += delegate
            {
                if (pending == null || updateBar.Visibility != Visibility.Visible) { StopAutoUpdate(); return; }
                bool typing = (today != null && today.IsKeyboardFocusWithin) || (search != null && search.IsKeyboardFocusWithin) || roomViews.Any(v => v.NameEditor != null)
                    || OwnedWindows.Count > 0;
                if (typing) return;
                autoLeft--;
                updateYes.Content = autoLeft > 0 ? "지금 업데이트 (" + autoLeft + ")" : "업데이트 중…";
                if (autoLeft <= 0) { StopAutoUpdate(); DoUpdate(); }
            };
            autoTimer.Start();
            updateYes.Content = "지금 업데이트 (" + autoLeft + ")";
        }
        void StopAutoUpdate()
        {
            if (autoTimer != null) { autoTimer.Stop(); autoTimer = null; }
            updateYes.Content = "지금 업데이트";
        }

        void DoUpdate()
        {
            if (pending == null || updating) return;
            Updater.Info info = pending;
            updating = true;
            updateYes.IsEnabled = updateNo.IsEnabled = false;
            updateText.Text = "새 버전을 내려받는 중…";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                try { Updater.Apply(info); }
                catch (Exception ex) { error = ex.Message; }
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    updating = false;
                    if (error != null)
                    {
                        updateYes.IsEnabled = updateNo.IsEnabled = true;
                        updateText.Text = "업데이트하지 못했어요: " + error;
                        return;
                    }
                    Restart();
                }));
            });
        }

        // start the freshly swapped-in exe; it waits for this process to end before it takes over
        void Restart()
        {
            try
            {
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string args = "--updated --wait " + Process.GetCurrentProcess().Id;
                if (App.PlanArg != null) args += " --plan \"" + App.PlanArg + "\"";
                Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, WorkingDirectory = IOPath.GetDirectoryName(exe) });
            }
            catch (Exception ex)
            {
                updateBar.Visibility = Visibility.Collapsed;
                SetStatus("새 버전을 받아 뒀어요. 다시 실행하면 적용돼요 (" + ex.Message + ")");
                return;
            }
            Quit();
        }

        // ---------------------------------------------------------- desktop pin / autostart
        void TogglePin()
        {
            Plan.Pinned = !Plan.Pinned;
            ApplyPin();
            Save();
            SetStatus(Plan.Pinned ? "바탕화면에 붙였어요 — 다른 창 뒤에 깔려 있고, 작업 표시줄 단추를 누르면 앞으로 나와요" : "일반 창으로 돌아왔어요");
        }

        void ApplyPin()
        {
            if (hwnd == IntPtr.Zero) return;
            if (Plan.Pinned)
            {
                // it keeps its taskbar button: that is how it is called up from under the other windows
                IntPtr desk = Native.FindWindow("Progman", null);
                if (desk != IntPtr.Zero) Native.SetOwner(hwnd, desk);
                Native.SendToBottom(hwnd);
            }
            else
            {
                Native.SetOwner(hwnd, IntPtr.Zero);
                ShowInTaskbar = true;
            }
            pinBtn.Content = Plan.Pinned ? "\uE840" : "\uE718";
            pinBtn.Foreground = Ui.B(Plan.Pinned ? Ui.C(0xE0704A) : Ui.C(0x6F6860));
            pinBtn.ToolTip = Plan.Pinned ? "바탕화면에서 떼기" : "바탕화면에 붙이기";
        }

        IntPtr WndProc(IntPtr h, int msg, IntPtr wp, IntPtr lp, ref bool handled)
        {
            if (msg == Native.WM_WINDOWPOSCHANGING && Plan.Pinned && !peeking && snapshotPath == null)
            {
                var pos = (Native.WINDOWPOS)Marshal.PtrToStructure(lp, typeof(Native.WINDOWPOS));
                pos.hwndInsertAfter = Native.HWND_BOTTOM;
                pos.flags &= ~Native.SWP_NOZORDER;
                Marshal.StructureToPtr(pos, lp, false);
            }
            // WM_ACTIVATE through the taskbar or Alt+Tab (not by a click on the window itself): a pinned plan comes up
            // from under the other windows, and goes back down when something else is used
            if (msg == 0x0006 && ((int)wp.ToInt64() & 0xFFFF) == 1 && Plan.Pinned && !peeking && snapshotPath == null)
            {
                if (calmStart) calmStart = false;      // Windows showing the window at a quiet start: stay down
                else Dispatcher.BeginInvoke(new Action(Peek));
            }
            // WM_STYLECHANGING for the extended style: stop here, or WPF's own handler strips WS_EX_LAYERED again
            if (msg == 0x007C && layeredOk && (int)wp.ToInt64() == -20) handled = true;
            // WM_STYLECHANGED: something else (WPF, when it rewrites its window styles) dropped the layered bit; put it back
            if (msg == 0x007D && layeredOk && (int)wp.ToInt64() == -20 && Plan.Opacity < 0.995 && snapshotPath == null && !Native.IsLayered(h))
                Dispatcher.BeginInvoke(new Action(ApplyOpacity));
            return IntPtr.Zero;
        }

        void Peek()
        {
            if (!Plan.Pinned || peeking || !IsActive || hwnd == IntPtr.Zero) return;
            peeking = true;
            Native.BringUp(hwnd);
        }

        public void BringToFront()
        {
            if (WindowState == WindowState.Minimized) WindowState = shown;      // back the way it was, maximized or not
            if (Plan.Hidden) { Plan.Hidden = false; Save(); }
            peeking = true;
            ShowActivated = true;       // asked for: it may come to the front
            Show();
            Activate();
            Topmost = true;
            Topmost = false;
        }

        protected override void OnDeactivated(EventArgs e)
        {
            base.OnDeactivated(e);
            if (!peeking) return;
            peeking = false;
            if (Plan.Pinned && hwnd != IntPtr.Zero) Native.SendToBottom(hwnd);
        }

        static bool AutoStart
        {
            get
            {
                try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("HaemaPlan") != null; }
                catch { return false; }
            }
        }

        static void SetAutoStart(bool on)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue("HaemaPlan", "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\" --quiet");
                    else k.DeleteValue("HaemaPlan", false);
                }
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ entry point
    class App : Application
    {
        const string ResXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style TargetType='ScrollBar'>
    <Setter Property='Width' Value='8'/>
    <Setter Property='MinWidth' Value='8'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border CornerRadius='3' Background='#40000000' Margin='2,1,0,1'/>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='IconBtn' TargetType='Button'>
    <Setter Property='Width' Value='30'/>
    <Setter Property='Height' Value='30'/>
    <Setter Property='FontFamily' Value='Segoe Fluent Icons, Segoe MDL2 Assets'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Foreground' Value='#6F6860'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Focusable' Value='False'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' CornerRadius='8' Background='{TemplateBinding Background}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#16000000'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Background' Value='#28000000'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style x:Key='DlgBtn' TargetType='Button'>
    <Setter Property='MinWidth' Value='78'/>
    <Setter Property='Height' Value='30'/>
    <Setter Property='Foreground' Value='#3A3531'/>
    <Setter Property='Background' Value='#FFFFFF'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Button'>
          <Border x:Name='b' CornerRadius='8' Background='{TemplateBinding Background}' BorderBrush='#D8CFC2' BorderThickness='1' Padding='12,0'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#8E857B'/></Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
  <Style TargetType='ToolTip'>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToolTip'>
          <Border Background='#F23A3531' CornerRadius='7' Padding='9,6'>
            <ContentPresenter TextElement.Foreground='#FFFFFF' TextElement.FontSize='11.5'/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";

        public static bool SelfTest;
        public static int ShotKind = Gather.None;
        public static string ProbePath, PlanArg;
        public static bool Quiet, Updated, UpdateNow;
        public static int ProbeDelay = 900;

        [STAThread]
        static void Main(string[] args)
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            Store.FilePath = IOPath.Combine(dir, "plan.json");
            string snap = null, icon = null;
            int waitPid = 0;
            bool quit = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--snapshot" && i + 1 < args.Length) snap = args[++i];
                else if (args[i] == "--icon" && i + 1 < args.Length) icon = args[++i];
                else if (args[i] == "--selftest") SelfTest = true;
                else if (args[i] == "--lunch") ShotKind = Gather.Meal;
                else if (args[i] == "--coffee") ShotKind = Gather.Coffee;
                else if (args[i] == "--study") ShotKind = Gather.Study;
                else if (args[i] == "--tree") ShotKind = Gather.Tree;
                else if (args[i] == "--igloo") ShotKind = Gather.Igloo;
                else if (args[i] == "--probe" && i + 1 < args.Length) ProbePath = args[++i];
                else if (args[i] == "--plan" && i + 1 < args.Length) { PlanArg = IOPath.GetFullPath(args[++i]); Store.FilePath = PlanArg; }
                else if (args[i] == "--quiet") Quiet = true;
                else if (args[i] == "--quit") quit = true;
                else if (args[i] == "--updated") Updated = true;
                else if (args[i] == "--update-now") UpdateNow = true;
                else if (args[i] == "--probe-delay" && i + 1 < args.Length) int.TryParse(args[++i], out ProbeDelay);
                else if (args[i] == "--wait" && i + 1 < args.Length) int.TryParse(args[++i], out waitPid);
            }
            if (icon != null) { Logo.WriteIco(icon); return; }
            if (waitPid > 0) { try { Process.GetProcessById(waitPid).WaitForExit(10000); } catch { } }   // the old version is on its way out

            Mutex mutex = null;
            EventWaitHandle showEvt = null, quitEvt = null;
            if (snap == null)
            {
                // one launcher per settings file: starting it again only brings the running one forward
                string id = "HaemaPlan.Launcher";
                if (PlanArg != null)
                {
                    uint h = 2166136261;
                    foreach (char c in PlanArg.ToLowerInvariant()) h = unchecked((h ^ c) * 16777619);
                    id += "." + h.ToString("x8");
                }
                bool created;
                mutex = new Mutex(true, id + ".Mutex", out created);
                showEvt = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".Show");
                quitEvt = new EventWaitHandle(false, EventResetMode.AutoReset, id + ".Quit");
                if (!created)
                {
                    if (quit) quitEvt.Set(); else showEvt.Set();
                    return;
                }
                if (quit) return;       // nothing was running
            }

            var app = new App();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(ResXaml));
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                try { File.AppendAllText(IOPath.Combine(dir, "error.log"), DateTime.Now + "\r\n" + e.Exception + "\r\n\r\n", Encoding.UTF8); } catch { }
                e.Handled = snap == null;
                // an error before the window is even up would leave an invisible process behind
                Window mw = Application.Current != null ? Application.Current.MainWindow : null;
                if (mw == null || !mw.IsLoaded) Environment.Exit(1);
            };
            var win = new MainWindow(snap);
            bool normal = snap == null && ProbePath == null;
            if (normal)
            {
                win.StartBackground();
                app.SessionEnding += delegate { win.Quitting = true; };
            }
            if (showEvt != null)
            {
                var t = new Thread(delegate()
                {
                    var signals = new WaitHandle[] { showEvt, quitEvt };
                    while (true)
                    {
                        if (WaitHandle.WaitAny(signals) == 1)
                        {
                            win.Dispatcher.BeginInvoke(new Action(win.Quit));
                            return;
                        }
                        win.Dispatcher.BeginInvoke(new Action(win.BringToFront));
                    }
                });
                t.IsBackground = true;
                t.Start();
            }
            // started with Windows: the plan comes up as it was left; one that had been put away waits in the notification area
            if (normal && Quiet && win.Plan.Hidden && win.HasTray) { app.MainWindow = win; app.Run(); }
            else app.Run(win);
            GC.KeepAlive(mutex);
        }
    }
}
