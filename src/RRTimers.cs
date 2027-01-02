// RR Timers - tiny click-to-start station timers for ROB RUN.
// Workbench 30 min (24 when upgraded), Freezer 60, Meth cook 60. Add more rows for more benches.
// Free to use and share. One optional network call: the Server wipe dialog asks
// metaforge.app for your server's open time - nothing else, ever. No installs, no
// admin rights, no microphone, no hotkeys.
// It never opens, reads, injects into or changes the game process, its files, its memory or its network traffic.
// Build: see build.ps1 (uses the C# compiler that ships with Windows).

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("RR Timers")]
[assembly: AssemblyDescription("Click-to-start station timers for ROB RUN. Offline. Free.")]
[assembly: AssemblyProduct("RR Timers")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace RRTimers
{
    // One station timer. The upgrade cut only applies to workbench rows.
    class Row
    {
        public string Type = "workbench";   // workbench | contrabench | freezer | meth | custom
        public string Name = "";            // filled from the type when an INI block omits name=
        public double Minutes = 30;
        public bool Running;
        public bool Ready;
        // counters (reagents backlog, grow-table plants): click +1, right-click -1
        public int Count;
        // the in-game speedup items installed on this station (ids from ModsFor);
        // empty = bare station
        public List<string> Mods = new List<string>();
        // legacy `upgraded=on` from older configs, applied in Config.Parse's cleanup
        public bool LegacyUpgraded;
        // set by the first click on a fired row: the alarm stops repeating but the
        // row stays READY (the tray is still done and waiting to be collected)
        public bool Silenced;
        public DateTime EndsUtc;
        public DateTime NextRemindUtc = DateTime.MaxValue;

        // One in-game speedup item that fits a station type. Bonuses are straight
        // from the game's balance tables; stacking is subtractive (time x (1 - sum)),
        // settled by four independent calibration points (see README).
        public class ModDef
        {
            public string Id, Name, Short, Group;
            public double Bonus;
        }

        // The cargo-open tools fit every open timer (workbench, crate, safe); the
        // printer grades share one slot, so they are exclusive (same Group).
        public static ModDef[] ModsFor(string type)
        {
            if (type == "workbench" || type == "crate" || type == "safe")
                return new ModDef[]
                {
                    new ModDef { Id = "locksmith",  Name = "Locksmith Tools +20%",     Short = "Locksmith",   Bonus = 0.20 },
                    new ModDef { Id = "saw",        Name = "Cargo Saw +20%",            Short = "Saw",         Bonus = 0.20 },
                    new ModDef { Id = "plasma",     Name = "Plasma Cutter +25%",        Short = "Plasma",      Bonus = 0.25 }
                };
            if (type == "contrabench")
                return new ModDef[]
                {
                    new ModDef { Id = "printer15", Name = "Label Printer +15%",        Short = "Printer 15%", Bonus = 0.15, Group = "printer" },
                    new ModDef { Id = "printer25", Name = "Label Printer +25%",        Short = "Printer 25%", Bonus = 0.25, Group = "printer" }
                };
            if (type == "meth")
                return new ModDef[]
                {
                    // the Global Map's Laboratory building ("Location Benefits"), one of
                    // seven: whole cooking cycle 20% faster - reactor, freezer, lab table.
                    // The Reservoir's +50% is extra-harvest CHANCE, not time, so grow
                    // rows deliberately have no settlement mod.
                    new ModDef { Id = "labdist", Name = "Lab settlement +20%", Short = "Lab +20%", Bonus = 0.20 }
                };
            if (type == "freezer")
                return new ModDef[]
                {
                    new ModDef { Id = "evaporator",  Name = "Evaporator +11.7%",        Short = "Evaporator",  Bonus = 0.117 },
                    new ModDef { Id = "refrigerant", Name = "Quality Refrigerant +13%", Short = "Refrigerant", Bonus = 0.13 },
                    new ModDef { Id = "labdist",     Name = "Lab settlement +20%",      Short = "Lab +20%",    Bonus = 0.20 }
                };
            if (type == "grow")
                return new ModDef[]
                {
                    new ModDef { Id = "fan", Name = "Fan +12%",      Short = "Fan",  Bonus = 0.12 },
                    new ModDef { Id = "pump", Name = "Water Pump +14%", Short = "Pump", Bonus = 0.14 },
                    new ModDef { Id = "uv",  Name = "UV Lamp +24%", Short = "UV",   Bonus = 0.24 }
                };
            return new ModDef[0];
        }

        public double BonusSum()
        {
            double b = 0;
            foreach (ModDef m in ModsFor(Type))
                if (Mods.Contains(m.Id)) b += m.Bonus;
            return b;
        }

        public string ModSummary()
        {
            List<string> names = new List<string>();
            foreach (ModDef m in ModsFor(Type))
                if (Mods.Contains(m.Id)) names.Add(m.Short);
            return string.Join(", ", names.ToArray());
        }

        public static Color ColorOf(string type)
        {
            if (type == "contrabench") return Color.FromArgb(251, 146, 60);   // #FB923C
            if (type == "crate") return Color.FromArgb(163, 230, 53);         // #A3E635
            if (type == "custom") return Color.FromArgb(148, 163, 184);       // #94A3B8
            if (type == "freezer") return Color.FromArgb(96, 165, 250);       // #60A5FA
            if (type == "grow") return Color.FromArgb(167, 139, 250);         // #A78BFA
            if (type == "meth") return Color.FromArgb(248, 113, 113);         // #F87171
            if (type == "safe") return Color.FromArgb(203, 213, 225);         // #CBD5E1
            if (type == "tax") return Color.FromArgb(45, 212, 191);           // #2DD4BF
            if (type == "wipe") return Color.FromArgb(244, 114, 182);         // #F472B6
            if (type == "city") return Color.FromArgb(250, 204, 21);          // #FACC15
            return Color.FromArgb(74, 222, 128);                              // #4ADE80
        }

        public static string DefaultName(string type)
        {
            if (type == "contrabench") return "Contrabench";
            if (type == "crate") return "Crate open";
            if (type == "custom") return "Custom";
            if (type == "freezer") return "Freezer";
            if (type == "grow") return "Grow table";
            if (type == "meth") return "Meth cook";
            if (type == "plants") return "Grow table";
            if (type == "reagents") return "Reagents";
            if (type == "safe") return "Safe open";
            if (type == "tax") return "Tax batch";
            if (type == "wipe") return "Wipe raid";
            if (type == "city") return "Looty Bay";
            return "Workbench";
        }

        public static bool IsCounter(string type)
        {
            return type == "reagents" || type == "plants";
        }

        // one grow card walks the frontier: count packs table*6 + plants ((N-1)*6 + x),
        // 0..36 across 6 tables of 6; the reagent backlog is unbounded
        public static int CounterMax(string type)
        {
            return type == "plants" ? 36 : 0;
        }

        // 0 -> table 1, 0/6 · 6 -> table 1, 6/6 · 7 -> table 2, 1/6 · 36 -> table 6, 6/6
        public static void PlantsSplit(int count, out int table, out int inTable)
        {
            if (count <= 0) { table = 1; inTable = 0; return; }
            table = (count - 1) / 6 + 1;
            inTable = count - (table - 1) * 6;
        }

        // Defaults for the researched rows (timers-report, 2026-12-16):
        //   grow 60 - agreed everywhere for every rarity; boosters fork (40 vs 30), so
        //     there is no upgrade toggle - set Minutes to what your own table does
        //   crate 15 - the 900-second open timer, in the game's own data
        //   safe 60 - safes take an hour where most cargo takes 30
        //   city 35 - the Looty Bay clock is 40 min and only warns in the last 5,
        //     so this row chimes when it is time to leave, not when the gear is gone
        //   tax 60 - the only measurement is one player's 59 minutes; recalibrate
        //   wipe 10080 - the raid lands 7 days after a server opens
        public static double DefaultMinutes(string type)
        {
            if (IsCounter(type)) return 0;   // counters have no duration
            if (type == "crate") return 15;
            // game's own startup balance data: a concentrate freezes in 10 charge
            // points and the freezer ticks every 360,000 ms = 6 min -> 60 min.
            // The "30 min" community number was never measured (grow table in the
            // same capture calibrates: 100 x 36 s tick = the verified 60-min grow).
            if (type == "freezer") return 60;
            if (type == "grow") return 60;
            if (type == "meth") return 60;
            if (type == "safe") return 60;
            if (type == "tax") return 60;
            if (type == "wipe") return 10080;
            if (type == "city") return 35;
            return 30;
        }

        // (the old single Upgraded flag is gone - mods replaced it; configs with
        //  `upgraded=on` are translated in Config.Parse)

        // Mods apply at the next start, so a running timer is never cut short mid-cycle.
        // Stacking is subtractive: time x (1 - sum of bonuses), kept exact to the
        // second (a 15% printer on 30 min is 25:30 - play-measured - not 26).
        // TotalSeconds does the only rounding.
        public double EffectiveMinutes
        {
            get
            {
                double b = BonusSum();
                if (b > 0 && b < 0.95) return Math.Max(1.0, Minutes * (1.0 - b));
                return Minutes;
            }
        }

        public int TotalSeconds { get { return Math.Max(1, (int)Math.Round(EffectiveMinutes * 60.0)); } }

        // Meth cook: trays pop on the reactor's own tick. Game data per tier:
        // t1 = 4 ticks x 900 s (60 min), t2 = 6 x 530 s (53 min), t3 = 8 x 337 s
        // (44:56). The last tray IS the cook finishing - the READY chime - so the
        // tag tops out one below the tick count. A settlement bordering the Global
        // Map's Laboratory building runs the whole cycle 20% faster; the ticks are
        // the cycle cut by its tick count, so they shrink with it (t1 720 s,
        // t2 424 s, t3 269.6 s). Any other length falls back to quarters of the run.
        public static int MethTraysOut(double remainingSeconds, double totalSeconds)
        {
            if (totalSeconds <= 0) return 0;
            double tick, maxOut;
            if (Math.Abs(totalSeconds - 3600) < 90) { tick = 900; maxOut = 3; }
            else if (Math.Abs(totalSeconds - 3180) < 90) { tick = 530; maxOut = 5; }
            else if (Math.Abs(totalSeconds - 2696) < 90) { tick = 337; maxOut = 7; }
            else if (Math.Abs(totalSeconds - 2880) < 90) { tick = 720; maxOut = 3; }      // t1 + lab district
            else if (Math.Abs(totalSeconds - 2544) < 90) { tick = 424; maxOut = 5; }      // t2 + lab district
            else if (Math.Abs(totalSeconds - 2156.8) < 90) { tick = 269.6; maxOut = 7; }  // t3 + lab district
            else { tick = totalSeconds / 4.0; maxOut = 3; }
            double elapsed = totalSeconds - remainingSeconds;
            int n = (int)Math.Floor(elapsed / tick);
            return (int)Math.Max(0, Math.Min(maxOut, n));
        }

        public string DurationLabel
        {
            get
            {
                string label;
                if (EffectiveMinutes >= 1440 && Math.Abs(EffectiveMinutes % 1440) < 0.001)
                {
                    int dys = (int)(EffectiveMinutes / 1440);
                    label = dys == 1 ? "1 day" : dys + " days";
                }
                else if (EffectiveMinutes >= 60 && Math.Abs(EffectiveMinutes % 60) < 0.001)
                {
                    int h = (int)(EffectiveMinutes / 60);
                    label = h == 1 ? "1 hour" : h + " hours";
                }
                else if (EffectiveMinutes < 1) label = TotalSeconds + " seconds";
                else if (Math.Abs(EffectiveMinutes - Math.Round(EffectiveMinutes)) < 0.001)
                    label = ((int)Math.Round(EffectiveMinutes)) + " minutes";
                else label = (TotalSeconds / 60) + ":" + (TotalSeconds % 60).ToString("00");
                if (Mods.Count > 0) label += " \u00b7 " + ModSummary();
                return label;
            }
        }
    }

    class Config
    {
        public bool Voice = true;
        public int Volume = 100;
        public int RemindSeconds = 120;
        public int Opacity = 92;
        public bool TopMost = true;
        public string ServerRegion = "na";
        public string ServerType = "veterans";
        public string ServerId = "";
        public List<Row> Rows = new List<Row>();
        public string Path;
        // set when Load had to recover (unreadable/empty file, backup used): the
        // overlay flashes it so a silent fallback can never masquerade as defaults
        public string LoadNotice;
        // the on-disk file was unreadable: before the next Save overwrites it,
        // copy it aside as .bad-<timestamp> so whatever was there survives
        public bool PreserveOnNextSave;

        public const string DefaultText =
@"; RR Timers settings
; Edit, save, then right-click the timer box and pick Reload settings.
; Lines starting with ; are notes. The app rewrites the [timer] blocks when
; you add or remove rows, so keep your own notes in [settings].

[settings]
volume=100               ; 0 to 100
voice=on                 ; say ""Workbench is ready"" out loud when a timer finishes
remind_every_seconds=120 ; repeat the alert while a timer sits finished. 0 = alert once
opacity=92               ; 30 to 100
always_on_top=on

; One [timer] block per row. type= workbench, contrabench, freezer, meth, grow,
; crate, safe, city, tax, wipe or custom.
; mods= lists the speedup items installed on that station (subtractive stacking):
;   workbench/crate/safe: locksmith, saw, plasma (+20/20/25%)
;   contrabench: printer15 or printer25 (+15/25%, one slot)
;   freezer: evaporator, refrigerant (+11.7/13%), labdist (+20%, your settlement
;     borders the Laboratory building - the whole cooking cycle runs faster)
;   meth: labdist (+20%, the same Laboratory bonus; the tray ticks shrink with it)
;   grow: fan, pump, uv (+12/14/24% - the Reservoir building is extra harvest
;     chance, not speed, so grow has no settlement mod)
; freezer: one row per slot, 60 minutes (game data: 10 points x 6-min tick).
; The researched defaults: grow 60, crate 15, safe 60, city 35 (leave-before-zero),
; tax 60, wipe 10080 (the 7-day raid).

[timer]
type=workbench
name=Workbench
minutes=30
mods=locksmith

[timer]
type=freezer
name=Freezer
minutes=60

[timer]
type=meth
name=Meth cook
minutes=60
";

        static bool On(string v)
        {
            v = v.Trim().ToLowerInvariant();
            return v == "on" || v == "yes" || v == "true" || v == "1";
        }

        static string StripNote(string v)
        {
            int i = v.IndexOf(" ;", StringComparison.Ordinal);
            if (i >= 0) v = v.Substring(0, i);
            i = v.IndexOf("\t;", StringComparison.Ordinal);
            if (i >= 0) v = v.Substring(0, i);
            return v.Trim();
        }

        public static string FindPath()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string local = System.IO.Path.Combine(exeDir, "RRTimers.ini");
            if (File.Exists(local)) return local;
            try
            {
                string probe = System.IO.Path.Combine(exeDir, "rrt_write_test.tmp");
                File.WriteAllText(probe, "x");
                File.Delete(probe);
                return local;
            }
            catch
            {
                string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RRTimers");
                Directory.CreateDirectory(dir);
                return System.IO.Path.Combine(dir, "RRTimers.ini");
            }
        }

        // instrumented so the self-test can prove a healthy file reads in one try;
        // three attempts with a pause absorb a post-boot antivirus/indexer hold
        public static int ReadTries;

        static string TryRead(string path)
        {
            for (int i = 1; ; i++)
            {
                ReadTries = i;
                try { return File.ReadAllText(path); }
                catch
                {
                    if (i >= 3) return null;
                    System.Threading.Thread.Sleep(120);
                }
            }
        }

        // a real saved file always has at least a [settings] section; no '[' anywhere
        // means truncated-to-nothing (power-off mid-save) or otherwise unreadable
        static bool HasSections(string text)
        {
            return text != null && text.IndexOf('[') >= 0;
        }

        public static Config Load(string path)
        {
            if (!File.Exists(path))
            {
                try { File.WriteAllText(path, new Config().BuildIni(), Encoding.UTF8); } catch { }
            }
            string text = TryRead(path);
            Config c;
            if (HasSections(text))
            {
                c = Parse(text);
            }
            else
            {
                // never silently run on defaults and bury the real file: fall back to
                // the last backup, and if none helps, keep the original as .bad-* on
                // the next save (2026-12-27: a truncated ini cost him his whole setup)
                string bak = TryRead(path + ".bak");
                if (HasSections(bak))
                {
                    c = Parse(bak);
                    c.LoadNotice = "settings unreadable - restored the last backup";
                }
                else
                {
                    c = Parse("");
                    c.LoadNotice = "settings unreadable - starting fresh, old file kept as .bad";
                }
                c.PreserveOnNextSave = File.Exists(path);
            }
            c.Path = path;
            return c;
        }

        // write-then-swap so a power-off mid-save can never leave a truncated file;
        // File.Replace also drops the previous generation at path + ".bak"
        public static void AtomicWrite(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, Encoding.UTF8);
            if (File.Exists(path))
            {
                // rotate the trail before the swap: .bak.19 dies, .bak.18->.bak.19 ...
                // .bak -> .bak.1, and the live file becomes the new .bak - so a loss
                // event always leaves the last 20 generations to read back
                for (int i = 19; i >= 1; i--)
                {
                    string from = path + ".bak" + (i > 1 ? "." + (i - 1) : "");
                    if (File.Exists(from))
                    {
                        try { File.Delete(path + ".bak." + i); File.Move(from, path + ".bak." + i); } catch { }
                    }
                }
                try { File.Replace(tmp, path, path + ".bak"); }
                catch
                {
                    try { File.Copy(path, path + ".bak", true); File.Delete(path); File.Move(tmp, path); }
                    catch { File.Move(tmp, path); }
                }
            }
            else
            {
                try { File.Move(tmp, path); }
                catch { File.Delete(tmp); File.WriteAllText(path, text, Encoding.UTF8); }
            }
        }

        public static Config Parse(string text)
        {
            Config c = new Config();
            Row cur = null;
            bool inSettings = false;
            string[] lines = (text ?? "").Replace("\r", "").Split('\n');
            foreach (string raw in lines)
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == ';') continue;
                if (line[0] == '[')
                {
                    string sec = line.Trim('[', ']', ' ').ToLowerInvariant();
                    // zero so a block that never says minutes= (or says junk) gets its
                    // own type's default below, not the workbench 30 every Row starts with
                    if (sec == "timer") { cur = new Row(); cur.Minutes = 0; c.Rows.Add(cur); inSettings = false; }
                    else { cur = null; inSettings = (sec == "settings"); }
                    continue;
                }
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                string val = StripNote(line.Substring(eq + 1));
                try
                {
                    if (cur != null)
                    {
                        if (key == "type")
                        {
                            string tv = val.ToLowerInvariant();
                            cur.Type = KnownType(tv) ? tv : "workbench";
                        }
                        else if (key == "name" && val.Length > 0) cur.Name = val;
                        else if (key == "minutes")
                        {
                            double m = double.Parse(val, CultureInfo.InvariantCulture);
                            // 31 days covers the 7-day wipe row and everything shorter
                            if (m > 0) cur.Minutes = Math.Min(31.0 * 1440, m);
                        }
                        else if (key == "count")
                        {
                            int n;
                            if (int.TryParse(val, out n)) cur.Count = Math.Max(0, n);
                        }
                        else if (key == "upgraded") cur.LegacyUpgraded = On(val);
                        else if (key == "mods")
                        {
                            foreach (string mid in val.Split(','))
                            {
                                string id = mid.Trim().ToLowerInvariant();
                                if (id.Length > 0 && !cur.Mods.Contains(id)) cur.Mods.Add(id);
                            }
                        }
                    }
                    else if (inSettings)
                    {
                        if (key == "voice") c.Voice = On(val);
                        else if (key == "volume") c.Volume = Math.Min(100, Math.Max(0, int.Parse(val)));
                        else if (key == "remind_every_seconds") c.RemindSeconds = Math.Max(0, int.Parse(val));
                        else if (key == "opacity") c.Opacity = Math.Min(100, Math.Max(30, int.Parse(val)));
                        else if (key == "always_on_top") c.TopMost = On(val);
                        else if (key == "server_region" && val.Length > 0) c.ServerRegion = val.ToLowerInvariant();
                        else if (key == "server_type" && val.Length > 0) c.ServerType = val.ToLowerInvariant();
                        else if (key == "server_id") c.ServerId = val.Trim();
                    }
                }
                catch { }
            }
            // a [timer] block that never said its type keeps the workbench defaults
            foreach (Row r in c.Rows)
            {
                if (String.IsNullOrEmpty(r.Name)) r.Name = Row.DefaultName(r.Type);
                if (r.Minutes <= 0) r.Minutes = Row.DefaultMinutes(r.Type);
                if (Row.IsCounter(r.Type))
                {
                    r.Running = false; r.Ready = false; r.Silenced = false;
                    int cap = Row.CounterMax(r.Type);
                    if (cap > 0) r.Count = Math.Min(cap, r.Count);
                }
                // mods must belong to this station type, no duplicates, and one per
                // slot group (first listed wins)
                List<string> ok = new List<string>();
                foreach (Row.ModDef m in Row.ModsFor(r.Type))
                {
                    if (!r.Mods.Contains(m.Id)) continue;
                    if (m.Group != null && ok.Count > 0)
                    {
                        bool groupTaken = false;
                        foreach (string have in ok)
                            foreach (Row.ModDef o in Row.ModsFor(r.Type))
                                if (o.Id == have && o.Group == m.Group) groupTaken = true;
                        if (groupTaken) continue;
                    }
                    ok.Add(m.Id);
                }
                r.Mods = ok;
                // `upgraded=on` from older configs maps to that type's classic loadout:
                // workbench = one 20% tool (24 min), contrabench = basic printer (26),
                // freezer = both modules (45)
                if (r.LegacyUpgraded && r.Mods.Count == 0)
                {
                    if (r.Type == "workbench") r.Mods.Add("locksmith");
                    else if (r.Type == "contrabench") r.Mods.Add("printer15");
                    else if (r.Type == "freezer") { r.Mods.Add("evaporator"); r.Mods.Add("refrigerant"); }
                }
                r.LegacyUpgraded = false;
            }
            // older configs had one row per table - fold them into the single
            // frontier card (counts add: 6/6 + 2/6 -> table 2, 2/6)
            Row firstPlants = null;
            foreach (Row r2 in c.Rows)
            {
                if (r2.Type != "plants") continue;
                if (firstPlants == null) { firstPlants = r2; continue; }
                firstPlants.Count = Math.Min(Row.CounterMax("plants"), firstPlants.Count + r2.Count);
                r2.Type = "__drop__";
            }
            if (firstPlants != null) c.Rows.RemoveAll(delegate(Row r3) { return r3.Type == "__drop__"; });
            // keep the groups together: workbenches first, then freezers, then meths.
            // OrderBy is stable by contract; List.Sort is NOT on .NET Framework and
            // shuffles rows of one kind (caught on Windows, invisible under mono).
            c.Rows = c.Rows.OrderBy(r => TypeOrder(r.Type)).ToList();
            if (c.Rows.Count == 0) c.Rows.AddRange(DefaultRows());
            return c;
        }

        // Rows stay grouped: benches, station loops (freezer, meth, grow), cargo
        // (crate, safe), the world (city, tax, wipe), custom last.
        static int TypeOrder(string type)
        {
            if (type == "contrabench") return 1;
            if (type == "freezer") return 2;
            if (type == "meth") return 3;
            if (type == "grow") return 4;
            if (type == "crate") return 5;
            if (type == "safe") return 6;
            if (type == "city") return 7;
            if (type == "tax") return 8;
            if (type == "wipe") return 9;
            if (Row.IsCounter(type)) return 10;
            if (type == "custom") return 11;
            return 0;
        }

        static bool KnownType(string t)
        {
            return t == "workbench" || t == "contrabench" || t == "freezer" || t == "meth"
                || t == "grow" || t == "crate" || t == "safe" || t == "city" || t == "tax"
                || t == "wipe" || t == "custom" || t == "reagents" || t == "plants";
        }

        public static List<Row> DefaultRows()
        {
            List<Row> rows = new List<Row>();
            Row w = new Row(); w.Name = "Workbench"; rows.Add(w);
            Row f = new Row(); f.Type = "freezer"; f.Name = "Freezer"; f.Minutes = Row.DefaultMinutes("freezer"); rows.Add(f);
            Row m = new Row(); m.Type = "meth"; m.Name = "Meth cook"; m.Minutes = Row.DefaultMinutes("meth"); rows.Add(m);
            return rows;
        }

        // The full file: settings first, then one block per row. Used on first run and
        // whenever rows are added, removed, toggled or reset.
        public string BuildIni()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("; RR Timers settings");
            sb.AppendLine("; Lines starting with ; are notes. The app rewrites the [timer] blocks when");
            sb.AppendLine("; you add or remove rows, so keep your own notes in [settings].");
            sb.AppendLine();
            sb.AppendLine("[settings]");
            sb.AppendLine("volume=" + Volume + "               ; 0 to 100");
            sb.AppendLine("voice=" + (Voice ? "on" : "off") + "                 ; say the alert out loud when a timer finishes");
            sb.AppendLine("remind_every_seconds=" + RemindSeconds + " ; repeat the alert while a timer sits finished. 0 = alert once");
            sb.AppendLine("opacity=" + Opacity + "               ; 30 to 100");
            sb.AppendLine("always_on_top=" + (TopMost ? "on" : "off"));
            sb.AppendLine("server_region=" + ServerRegion + "            ; Server wipe dialog: na or eu");
            sb.AppendLine("server_type=" + ServerType + "   ; veterans or first-timers");
            sb.AppendLine("server_id=" + ServerId + "               ; your server's 4 digits");
            sb.AppendLine();
            foreach (Row r in Rows)
            {
                sb.AppendLine("[timer]");
                sb.AppendLine("type=" + r.Type);
                sb.AppendLine("name=" + r.Name);
                if (Row.IsCounter(r.Type))
                {
                    sb.AppendLine("count=" + r.Count);
                    sb.AppendLine();
                    continue;
                }
                sb.AppendLine("minutes=" + r.Minutes.ToString("0.##", CultureInfo.InvariantCulture));
                if (r.Mods.Count > 0) sb.AppendLine("mods=" + string.Join(",", r.Mods.ToArray()));
                sb.AppendLine();
            }
            return sb.ToString();
        }

        // Settings keys the app owns and rewrites; anything else in [settings]
        // (user notes, comment lines) is carried over untouched by Save().
        static string[] OwnedSettingKeys = new string[]
        {
            "volume", "voice", "remind_every_seconds", "opacity", "always_on_top",
            "upgraded_default",   // retired; owned so it is dropped from old files, not preserved as junk
            "server_region", "server_type", "server_id"
        };

        List<string> UnknownSettingLines()
        {
            List<string> extra = new List<string>();
            try
            {
                bool inSettings = false;
                foreach (string raw in File.ReadAllLines(Path))
                {
                    string tr = raw.Trim();
                    if (tr.Length == 0) continue;
                    if (tr.StartsWith("[")) { inSettings = tr.ToLowerInvariant().StartsWith("[settings"); continue; }
                    if (!inSettings) continue;
                    if (tr[0] == ';') { extra.Add(tr); continue; }   // note lines survive too
                    int eq = tr.IndexOf('=');
                    if (eq <= 0) continue;
                    if (Array.IndexOf(OwnedSettingKeys, tr.Substring(0, eq).Trim().ToLowerInvariant()) < 0)
                        extra.Add(tr);
                }
            }
            catch { }
            return extra;
        }

        public void Save()
        {
            try
            {
                if (PreserveOnNextSave && File.Exists(Path))
                {
                    try { File.Copy(Path, Path + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true); } catch { }
                    PreserveOnNextSave = false;
                }
                string body = BuildIni();
                List<string> extra = UnknownSettingLines();
                if (extra.Count > 0)
                {
                    int at = body.IndexOf("[timer]", StringComparison.Ordinal);
                    if (at > 0)
                        body = body.Substring(0, at) + string.Join(Environment.NewLine, extra.ToArray()) + Environment.NewLine + body.Substring(at);
                }
                AtomicWrite(Path, body);
            }
            catch { }
        }

        // Rewrites one key in the [settings] block and keeps the note after it.
        public void SaveSetting(string key, string value)
        {
            try
            {
                string[] lines = File.ReadAllLines(Path);
                bool inSettings = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string tr = lines[i].Trim();
                    if (tr.StartsWith("[")) { inSettings = tr.ToLowerInvariant().StartsWith("[settings"); continue; }
                    if (!inSettings || !tr.ToLowerInvariant().StartsWith(key + "=")) continue;
                    int note = lines[i].IndexOf(" ;", StringComparison.Ordinal);
                    string head = key + "=" + value;
                    lines[i] = note >= 0 ? head.PadRight(Math.Max(head.Length + 1, note + 1)) + lines[i].Substring(note + 1) : head;
                    File.WriteAllLines(Path, lines);
                    return;
                }
            }
            catch { }
        }
    }

    // Chimes are generated in memory so the app stays a single file.
    static class Sounds
    {
        static byte[] Tone(double[] freqs, double noteSec, double volume)
        {
            const int rate = 22050;
            int per = (int)(rate * noteSec);
            int total = per * freqs.Length + rate / 10;
            short[] data = new short[total];
            for (int n = 0; n < freqs.Length; n++)
            {
                for (int i = 0; i < per; i++)
                {
                    double t = (double)i / rate;
                    double env = Math.Min(1.0, i / (rate * 0.008)) * Math.Exp(-3.2 * t / noteSec);
                    double v = Math.Sin(2 * Math.PI * freqs[n] * t) * 0.75 + Math.Sin(4 * Math.PI * freqs[n] * t) * 0.2;
                    data[n * per + i] = (short)(v * env * volume * 14000);
                }
            }
            MemoryStream ms = new MemoryStream();
            BinaryWriter w = new BinaryWriter(ms);
            int bytes = total * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (short s in data) w.Write(s);
            w.Flush();
            return ms.ToArray();
        }

        public static byte[] Alert(int index, double volume)
        {
            double[][] sets = new double[][] {
                new double[] { 659.25, 783.99, 1046.5, 1318.5 },
                new double[] { 1318.5, 987.77, 1318.5, 1567.98 },
                new double[] { 523.25, 659.25, 783.99, 1046.5 },
                new double[] { 880, 1108.73, 1318.5, 1760 }
            };
            return Tone(sets[index % sets.Length], 0.16, volume);
        }

        public static byte[] Blip(double volume)
        {
            return Tone(new double[] { 880, 1174.66 }, 0.07, volume * 0.6);
        }
    }

    class OverlayForm : Form
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        Config cfg;
        SpeechSynthesizer synth;
        readonly object audioLock = new object();

        System.Windows.Forms.Timer tick;
        NotifyIcon tray;

        // The app's stopwatch icon: embedded in the exe as a resource (see build.ps1
        // /resource) for the tray, with the extracted exe icon as fallback so a
        // resource-less build still shows something.
        static Icon LoadAppIcon()
        {
            try
            {
                using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("RRTimers.rr.ico"))
                    if (s != null) return new Icon(s);
            }
            catch { }
            try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }
            return SystemIcons.Application;
        }
        ContextMenuStrip trayMenu;
        Font fName, fTime, fSub, fStatus;
        int hoverRow = -1;
        string statusText = "";
        DateTime statusUntilUtc = DateTime.MinValue;
        bool blink;
        string lastPaintKey = "";
        float DPI = 1f;

        // counts alerts so the self-test can pin the remind schedule without listening to anything
        public int AlertsFired;

        // the self-test replaces this to walk time by hand; everything reads it, never DateTime.UtcNow directly
        public static Func<DateTime> Clock = delegate { return DateTime.UtcNow; };
        public bool Silent;   // self-test: no sound, no speech
        public bool NoTray;   // self-test: mono's NotifyIcon finalizer crashes a headless exit

        // drag / click
        bool mouseDown, dragged;
        int downClicks;
        Point downScreen, downLocation;

        const int W = 292, PAD = 10, ROW = 52, STATUS = 24;

        public OverlayForm(Config c) : this(c, false) { }

        // selftest forms pass true: no tray (mono's NotifyIcon finalizer crashes a headless
        // exit), no sound. Flags must be in hand during the constructor - the tray is built there.
        public OverlayForm(Config c, bool selftest)
        {
            cfg = c;
            Silent = selftest;
            NoTray = selftest;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(17, 19, 24);
            Text = "RR Timers";
            try { Icon = LoadAppIcon(); } catch { }   // alt-tab / anywhere a form icon shows
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                try { DPI = g.DpiX / 96f; } catch { DPI = 1f; }
            }
            fName = new Font("Segoe UI Semibold", 10.5f);
            fTime = new Font("Segoe UI Semibold", 18f);
            fSub = new Font("Segoe UI", 8f);
            fStatus = new Font("Segoe UI", 8f);

            // the tray menu is its own strip, built fresh each time it opens; the box's
            // right-click builds either the row menu or the main menu into `menuRows`
            menuRows = new ContextMenuStrip();
            trayMenu = new ContextMenuStrip();
            trayMenu.Opening += delegate(object o, System.ComponentModel.CancelEventArgs e) { BuildMenu(trayMenu); e.Cancel = false; };
            trayMenu.Items.Add("x"); // placeholder so Opening fires

            try
            {
                if (NoTray) throw new InvalidOperationException(); // self-test: no tray at all
                tray = new NotifyIcon();
                tray.Icon = LoadAppIcon();
                tray.Text = "RR Timers";
                tray.ContextMenuStrip = trayMenu;
                tray.Visible = true;
                tray.MouseClick += delegate(object o, MouseEventArgs e)
                {
                    if (e.Button == MouseButtons.Left) Visible = !Visible;
                };
            }
            catch { tray = null; }   // no tray area (some hosts)

            tick = new System.Windows.Forms.Timer();
            tick.Interval = 500;
            tick.Tick += delegate { OnTick(); };

            ApplyConfig(true);
            LoadState();
            tick.Start();
            if (!string.IsNullOrEmpty(cfg.LoadNotice))
            {
                Flash(cfg.LoadNotice);
                if (tray != null)
                {
                    try { tray.ShowBalloonTip(8000, "RR Timers", cfg.LoadNotice, ToolTipIcon.Warning); } catch { }
                }
            }
        }

        int Px(float v) { return (int)Math.Round(v * DPI); }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE: clicking the box never steals focus from the game
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW: keep it out of Alt+Tab
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
        }

        void ApplyConfig(bool first)
        {
            Size = new Size(Px(W), Px(PAD + cfg.Rows.Count * ROW + STATUS + 4));
            Opacity = cfg.Opacity / 100.0;
            TopMost = cfg.TopMost;
            if (first)
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(wa.Right - Width - Px(16), wa.Top + Px(120));
            }
            if (synth == null)
            {
                try { synth = new SpeechSynthesizer(); synth.SetOutputToDefaultAudioDevice(); }
                catch { synth = null; }
            }
            if (synth != null) { try { synth.Volume = Math.Min(100, cfg.Volume); } catch { } }
            lastPaintKey = "";
            Invalidate();
        }

        // ---------- rows: start / stop / alerts ----------

        void StartRow(int idx)
        {
            Row r = cfg.Rows[idx];
            r.Running = true;
            r.Ready = false;
            r.Silenced = false;
            r.EndsUtc = Clock().AddSeconds(r.TotalSeconds);
            r.NextRemindUtc = DateTime.MaxValue;
            SaveState();
            Flash(r.Name + " timer set, " + r.DurationLabel);
            PlayAsync(Sounds.Blip(cfg.Volume / 100.0), null);
            lastPaintKey = "";
            Invalidate();
        }

        void StopRow(int idx)
        {
            Row r = cfg.Rows[idx];
            r.Running = false;
            r.Ready = false;
            r.Silenced = false;
            r.NextRemindUtc = DateTime.MaxValue;
            SaveState();
            Flash(r.Name + " timer stopped");
            lastPaintKey = "";
            Invalidate();
        }

        void FireAlert(int idx, bool first)
        {
            Row r = cfg.Rows[idx];
            AlertsFired++;
            string say = r.Name + " is ready.";
            PlayAsync(Sounds.Alert(idx, cfg.Volume / 100.0), cfg.Voice ? say : null);
            if (first && tray != null)
            {
                try { tray.ShowBalloonTip(8000, r.Name + " is ready", say, ToolTipIcon.None); } catch { }
            }
        }

        void OnTick()
        {
            DateTime now = Clock();
            blink = !blink;
            bool changed = false;
            for (int i = 0; i < cfg.Rows.Count; i++)
            {
                Row r = cfg.Rows[i];
                if (r.Running && now >= r.EndsUtc)
                {
                    r.Running = false;
                    r.Ready = true;
                    r.Silenced = false;
                    r.NextRemindUtc = cfg.RemindSeconds > 0 ? now.AddSeconds(cfg.RemindSeconds) : DateTime.MaxValue;
                    SaveState();
                    FireAlert(i, true);
                    changed = true;
                }
                else if (r.Ready && now >= r.NextRemindUtc)
                {
                    r.NextRemindUtc = now.AddSeconds(Math.Max(15, cfg.RemindSeconds));
                    FireAlert(i, false);
                    changed = true;
                }
            }
            if (changed) lastPaintKey = "";
            string key = PaintKey(now);
            if (key != lastPaintKey) { lastPaintKey = key; Invalidate(); }
        }

        static string Fmt(double seconds)
        {
            int sec = (int)Math.Ceiling(Math.Max(0, seconds));
            int d = sec / 86400;
            // a day or more reads as "6d 23h", not "167:59:51" - nobody counts a
            // raid countdown in hours
            if (d >= 1) return d + "d " + ((sec % 86400) / 3600) + "h";
            int h = sec / 3600, m = (sec % 3600) / 60, ss = sec % 60;
            if (h > 0) return h + ":" + m.ToString("00") + ":" + ss.ToString("00");
            return m + ":" + ss.ToString("00");
        }

        string PaintKey(DateTime now)
        {
            StringBuilder sb = new StringBuilder();
            foreach (Row r in cfg.Rows)
            {
                if (Row.IsCounter(r.Type)) sb.Append("C").Append(r.Count);
                else if (r.Running) sb.Append(Fmt((r.EndsUtc - now).TotalSeconds));
                else if (r.Ready) sb.Append("R").Append(r.Silenced ? "s" : (blink ? "1" : "0")).Append(Fmt((now - r.EndsUtc).TotalSeconds));
                else sb.Append("-");
                sb.Append('|');
            }
            if (DateTime.Now < statusUntilUtc) sb.Append(statusText);
            return sb.ToString();
        }

        void Flash(string text)
        {
            statusText = text;
            statusUntilUtc = DateTime.Now.AddSeconds(5);
            lastPaintKey = "";
            Invalidate();
        }

        void PlayAsync(byte[] wav, string say)
        {
            if (Silent) return;
            if (cfg.Volume <= 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (audioLock)
                {
                    try
                    {
                        if (wav != null)
                        {
                            using (MemoryStream ms = new MemoryStream(wav))
                            using (SoundPlayer sp = new SoundPlayer(ms)) sp.PlaySync();
                        }
                        if (say != null && synth != null) synth.Speak(say);
                    }
                    catch { }
                }
            });
        }

        // ---------- state ----------

        // The state file is named after the ini, so a self-test config sitting beside the real
        // one can never clobber the player's saved timers (this bit once: --selftest . in the
        // dist folder wiped the real state file).
        static string StateFileFor(string iniPath)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(iniPath);
            return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(iniPath), name + ".state");
        }

        string StatePath()
        {
            return StateFileFor(cfg.Path);
        }

        void SaveState()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("pos=" + Location.X + "," + Location.Y);
                for (int i = 0; i < cfg.Rows.Count; i++)
                {
                    Row r = cfg.Rows[i];
                    if (r.Running || r.Ready)
                        sb.AppendLine("end.n." + r.Type + "." + r.Name + "=" + r.EndsUtc.Ticks);
                }
                Config.AtomicWrite(StatePath(), sb.ToString());
            }
            catch { }
        }

        // one saved end-timestamp lands on its row: still-future = running,
        // fired within 6h = ready-and-silenced (the "done, come collect" state)
        static void ApplyEnd(Row r, string ticks, DateTime now)
        {
            r.EndsUtc = new DateTime(long.Parse(ticks), DateTimeKind.Utc);
            if (r.EndsUtc > now) r.Running = true;
            else if ((now - r.EndsUtc).TotalHours < 6) { r.Ready = true; r.NextRemindUtc = DateTime.MaxValue; r.Silenced = true; }
        }

        void LoadState()
        {            try
            {
                string path = StatePath();
                if (!File.Exists(path)) return;
                DateTime now = Clock();
                foreach (string line in File.ReadAllLines(path))
                {
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                    if (k == "pos")
                    {
                        string[] xy = v.Split(',');
                        Point p = new Point(int.Parse(xy[0]), int.Parse(xy[1]));
                        Rectangle r = new Rectangle(p, Size);
                        foreach (Screen sc in Screen.AllScreens)
                        {
                            if (sc.WorkingArea.IntersectsWith(r)) { Location = p; break; }
                        }
                    }
                    else if (k.StartsWith("end.n."))
                    {
                        // keyed by who the row is (type + name), so moving or
                        // re-adding rows can never cost a running timer its countdown
                        string body = k.Substring(6);
                        int dot = body.IndexOf('.');
                        if (dot > 0)
                        {
                            string ty = body.Substring(0, dot), nm = body.Substring(dot + 1);
                            foreach (Row r in cfg.Rows)
                            {
                                if (r.Type != ty) continue;
                                if (!string.Equals(r.Name, nm, StringComparison.OrdinalIgnoreCase)) continue;
                                ApplyEnd(r, v, now);
                                break;
                            }
                        }
                    }
                    else if (k.StartsWith("end."))
                    {
                        string[] parts = k.Substring(4).Split('.');
                        int idx;
                        if (parts.Length == 2 && int.TryParse(parts[0], out idx) && idx >= 0 && idx < cfg.Rows.Count)
                        {
                            Row r = cfg.Rows[idx];
                            if (r.Type != parts[1]) continue;
                            ApplyEnd(r, v, now);
                        }
                    }
                }
            }
            catch { }
        }

        // ---------- config changes from the menus ----------

        void SaveRowsIni()
        {
            cfg.Save();   // full rewrite: rows are app-managed blocks
        }

        void Reload()
        {
            List<string> oldTypes = new List<string>();
            foreach (Row r in cfg.Rows) oldTypes.Add(r.Type);
            Config n = Config.Load(cfg.Path);
            for (int i = 0; i < n.Rows.Count && i < oldTypes.Count; i++)
            {
                if (n.Rows[i].Type != oldTypes[i]) continue;
                Row o = cfg.Rows[i];
                if (o.Running || o.Ready)
                {
                    n.Rows[i].Running = o.Running;
                    n.Rows[i].Ready = o.Ready;
                    n.Rows[i].EndsUtc = o.EndsUtc;
                    n.Rows[i].NextRemindUtc = o.NextRemindUtc;
                }
            }
            cfg = n;
            ApplyConfig(false);
            Flash("settings reloaded");
        }

        // counters: click +1, right-click -1, clamped to [0, max]
        // A counter's right-click is the minus while it can go down; at zero (nothing
        // left to subtract) or with Shift held it opens the row's menu instead -
        // Reset count / Remove - so the menu is reachable without reading the guide.
        public static bool CounterRightClickIsMinus(Row r, bool shiftHeld)
        {
            return r != null && Row.IsCounter(r.Type) && !shiftHeld && r.Count > 0;
        }

        public void BumpCounter(int idx, int delta)
        {
            Row r = cfg.Rows[idx];
            if (!Row.IsCounter(r.Type)) return;
            int n = r.Count + delta;
            if (n < 0) n = 0;
            int cap = Row.CounterMax(r.Type);
            if (cap > 0 && n > cap) n = cap;
            if (n == r.Count)
            {
                Flash(r.Name + (delta > 0 && cap > 0 ? " is full" : " is at zero"));
                return;
            }
            r.Count = n;
            SaveRowsIni();
            PlayAsync(Sounds.Blip(cfg.Volume / 100.0), null);
            if (r.Type == "plants")
            {
                int t, x;
                Row.PlantsSplit(n, out t, out x);
                Flash("Grow table " + t + ": " + x + "/6");
            }
            else Flash(r.Name + ": " + n);
            lastPaintKey = "";
            Invalidate();
        }

        void AddRow(string type)
        {
            if (type == "plants")
            {
                foreach (Row o in cfg.Rows)
                    if (o.Type == "plants") { Flash("one grow card tracks them all - it advances by itself"); return; }
            }
            Row r = new Row();
            r.Type = type;
            r.Name = Row.DefaultName(type);
            r.Minutes = Row.DefaultMinutes(type);
            int same = 1;
            foreach (Row o in cfg.Rows) if (o.Type == type) same++;
            if (same > 1) r.Name = r.Name + " " + same;
            r.Mods = new List<string>();   // new rows start bare - tick your mods
            // a new row joins its own group, right after the last row of that kind
            int at = 0;
            for (int i = 0; i < cfg.Rows.Count; i++)
                if (cfg.Rows[i].Type == type) at = i + 1;
            cfg.Rows.Insert(at, r);
            SaveRowsIni();
            ApplyConfig(false);
            Flash(Row.IsCounter(type) ? r.Name + " counter added" : r.Name + " added, " + r.DurationLabel);
        }

        // right-click Duplicate: a copy of this row with the same mods (and the
        // same minutes - on a meth row the Minutes ARE the reactor tier). The copy
        // gets a FRESH name by AddRow's rule (plus a collision walk for hand-named
        // rows): running timers are keyed by type+name in the state file, so a
        // same-named clone would read the original's end time. Deliberately not
        // carried: running/end time (the copy starts idle), counter counts (a
        // cloned counter starts at 0), the silenced flag. Lands under the original.
        void DuplicateRow(int idx)
        {
            Row src = cfg.Rows[idx];
            if (src.Type == "plants") { Flash("one grow card tracks them all - it advances by itself"); return; }
            Row r = new Row();
            r.Type = src.Type;
            r.Minutes = src.Minutes;
            r.Mods = new List<string>(src.Mods);
            string baseName = Row.DefaultName(src.Type);
            int same = 1;
            foreach (Row o in cfg.Rows) if (o.Type == src.Type) same++;
            r.Name = baseName + (same > 1 ? " " + same : "");
            while (NameTaken(r.Name)) { same++; r.Name = baseName + " " + same; }
            cfg.Rows.Insert(idx + 1, r);
            SaveRowsIni();
            ApplyConfig(false);
            Flash(r.Name + " duplicated from " + src.Name + ", " + r.DurationLabel);
        }

        bool NameTaken(string name)
        {
            foreach (Row o in cfg.Rows) if (String.Compare(o.Name, name, true) == 0) return true;
            return false;
        }

        void RemoveRow(int idx)
        {
            if (cfg.Rows.Count <= 1) return;
            string name = cfg.Rows[idx].Name;
            cfg.Rows.RemoveAt(idx);
            SaveRowsIni();
            ApplyConfig(false);
            Flash(name + " removed");
        }

        void ToggleMod(int idx, string modId)
        {
            Row r = cfg.Rows[idx];
            foreach (Row.ModDef m in Row.ModsFor(r.Type))
            {
                if (m.Id != modId) continue;
                if (r.Mods.Remove(modId)) { /* off */ }
                else
                {
                    // one item per physical slot: same-group items replace each other
                    if (m.Group != null)
                        foreach (Row.ModDef o in Row.ModsFor(r.Type))
                            if (o.Group == m.Group) r.Mods.Remove(o.Id);
                    r.Mods.Add(modId);
                }
                SaveRowsIni();
                Flash(r.Name + " set to " + r.DurationLabel + (r.Running ? " (next start)" : ""));
                lastPaintKey = "";
                Invalidate();
                return;
            }
        }

        void ResetAll()
        {
            Config n = new Config();
            n.Voice = cfg.Voice; n.Volume = cfg.Volume; n.RemindSeconds = cfg.RemindSeconds;
            n.Opacity = cfg.Opacity; n.TopMost = cfg.TopMost;
            n.Path = cfg.Path;
            cfg = n;
            SaveRowsIni();
            try { File.Delete(StatePath()); } catch { }
            ApplyConfig(false);
            Flash("all timers reset");
        }

        // ---------- menus ----------

        void AddMenuItems(ContextMenuStrip m)
        {
            m.Items.Add("Add Workbench", null, delegate { AddRow("workbench"); });
            m.Items.Add("Add Contrabench", null, delegate { AddRow("contrabench"); });
            m.Items.Add("Add Grow table", null, delegate { AddRow("grow"); });
            // everything else lives one level down so the top menu stays short
            ToolStripMenuItem more = new ToolStripMenuItem("Add more");
            more.DropDownItems.Add("Freezer (60 min)", null, delegate { AddRow("freezer"); });
            more.DropDownItems.Add("Meth cook (60 min)", null, delegate { AddRow("meth"); });
            more.DropDownItems.Add("Crate open (15 min)", null, delegate { AddRow("crate"); });
            more.DropDownItems.Add("Safe open (60 min)", null, delegate { AddRow("safe"); });
            more.DropDownItems.Add("Looty Bay (35 min)", null, delegate { AddRow("city"); });
            more.DropDownItems.Add("Tax batch (60 min)", null, delegate { AddRow("tax"); });
            more.DropDownItems.Add("Wipe raid (7 days)", null, delegate { AddRow("wipe"); });
            more.DropDownItems.Add(new ToolStripSeparator());
            more.DropDownItems.Add("Reagent counter (click +, right-click -)", null, delegate { AddRow("reagents"); });
            more.DropDownItems.Add("Grow table tracker (one card, fills table by table)", null, delegate { AddRow("plants"); });
            m.Items.Add(more);
            m.Items.Add("Add Custom timer", null, delegate { AddRow("custom"); });
            m.Items.Add("Reset all timers", null, delegate { ResetAll(); });
            m.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem top = new ToolStripMenuItem("Always on top");
            top.Checked = cfg.TopMost;
            top.Click += delegate { cfg.TopMost = !cfg.TopMost; TopMost = cfg.TopMost; cfg.SaveSetting("always_on_top", cfg.TopMost ? "on" : "off"); };
            m.Items.Add(top);
            ToolStripMenuItem v = new ToolStripMenuItem("Voice alerts");
            v.Checked = cfg.Voice;
            v.Click += delegate { cfg.Voice = !cfg.Voice; cfg.SaveSetting("voice", cfg.Voice ? "on" : "off"); Flash(cfg.Voice ? "voice on" : "voice off"); };
            m.Items.Add(v);
            ToolStripMenuItem remind = new ToolStripMenuItem("Remind every");
            int[] choices = new int[] { 0, 30, 60, 120, 300 };
            foreach (int secs in choices)
            {
                string label = secs == 0 ? "once" : secs < 60 ? secs + " s" : (secs / 60) + " min";
                ToolStripMenuItem it = new ToolStripMenuItem(label);
                it.Checked = cfg.RemindSeconds == secs;
                int val = secs;
                it.Click += delegate { cfg.RemindSeconds = val; cfg.SaveSetting("remind_every_seconds", val.ToString()); };
                remind.DropDown.Items.Add(it);
            }
            m.Items.Add(remind);
            ToolStripMenuItem op = new ToolStripMenuItem("Opacity");
            int[] ops = new int[] { 50, 75, 92, 100 };
            foreach (int pct in ops)
            {
                ToolStripMenuItem it = new ToolStripMenuItem(pct + "%");
                it.Checked = cfg.Opacity == pct;
                int val = pct;
                it.Click += delegate { cfg.Opacity = val; Opacity = val / 100.0; cfg.SaveSetting("opacity", val.ToString()); };
                op.DropDown.Items.Add(it);
            }
            m.Items.Add(op);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("Edit settings", null, delegate
            {
                try { System.Diagnostics.Process.Start("notepad.exe", "\"" + cfg.Path + "\""); } catch { }
            });
            m.Items.Add("Server wipe\u2026", null, delegate { ShowServerWipe(); });
            m.Items.Add("Reload settings", null, delegate { Reload(); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(Visible ? "Hide timer box" : "Show timer box", null, delegate { Visible = !Visible; });
            m.Items.Add("Exit", null, delegate { Close(); });
        }

        // Re-sync a running countdown with the game: type what is really left ("10:01",
        // "90" minutes, or "1:23:45") and the row's end moves there.
        void ShowSetRemaining(int idx)
        {
            Row r = cfg.Rows[idx];
            SetForegroundWindow(Handle);
            using (Form d = new Form())
            {
                d.FormBorderStyle = FormBorderStyle.FixedToolWindow;
                d.StartPosition = FormStartPosition.Manual;
                d.Size = new Size(Px(250), Px(120));
                d.Location = new Point(Location.X + Width / 2 - Px(125), Location.Y + Height + Px(6));
                d.BackColor = Color.FromArgb(24, 26, 32);
                d.ForeColor = Color.FromArgb(242, 244, 247);
                d.Text = "Set remaining";
                d.ShowInTaskbar = false;
                d.TopMost = true;

                Label l = new Label { Text = "Time left on " + r.Name + " (mm:ss, minutes, or 6d 23h):", AutoSize = true, Location = new Point(Px(10), Px(10)) };
                TextBox tb = new TextBox { Location = new Point(Px(10), Px(36)), Width = Px(130), Text = Fmt((r.EndsUtc - Clock()).TotalSeconds) };
                Button ok = new Button { Text = "Set", Location = new Point(Px(155), Px(34)), DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = "Cancel", Location = new Point(Px(10), Px(70)), DialogResult = DialogResult.Cancel };
                d.Controls.Add(l);
                d.Controls.Add(tb);
                d.Controls.Add(ok);
                d.Controls.Add(cancel);
                d.AcceptButton = ok;
                d.CancelButton = cancel;
                d.ActiveControl = tb;
                // the owner never takes focus by design, so the box must grab the keyboard itself
                d.Shown += delegate { tb.Focus(); tb.SelectAll(); };
                d.Activate();

                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    double? secs = ParseRemaining(tb.Text);
                    if (secs != null)
                    {
                        r.EndsUtc = Clock().AddSeconds(Math.Max(1.0, Math.Round(secs.Value)));
                        SaveState();
                        Flash(r.Name + " set to " + Fmt(secs.Value) + " left");
                    }
                    else Flash("could not read \"" + tb.Text + "\" - use mm:ss or minutes");
                    lastPaintKey = "";
                    Invalidate();
                }
            }
        }

        // "10:01" = 601 s, "90" = 90 minutes, "1:23:45" = 5025 s, "6d 23h" = 592200 s.
        // Without a colon, tokens may carry a unit (d/h/m/s); a bare number is minutes,
        // as before. Minutes and seconds must stay under 60 when a colon is present;
        // anything unreadable is null.
        public static double? ParseRemaining(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return null;
            string[] parts = s.Split(':');
            try
            {
                if (parts.Length == 1)
                {
                    double total = 0.0;
                    foreach (string tokRaw in parts[0].Split(' ', '\t'))
                    {
                        string t = tokRaw.Trim();
                        if (t.Length == 0) return null;
                        char last = t[t.Length - 1];
                        double mult;
                        string numStr;
                        if ((last >= 'a' && last <= 'z') || (last >= 'A' && last <= 'Z'))
                        {
                            char l = char.ToLowerInvariant(last);
                            if (l == 'd') mult = 86400.0;
                            else if (l == 'h') mult = 3600.0;
                            else if (l == 'm') mult = 60.0;
                            else if (l == 's') mult = 1.0;
                            else return null;
                            numStr = t.Substring(0, t.Length - 1);
                        }
                        else
                        {
                            mult = 60.0;   // a bare number is minutes, as it always was
                            numStr = t;
                        }
                        if (numStr.Length == 0) return null;
                        double v = double.Parse(numStr, CultureInfo.InvariantCulture);
                        if (v < 0) return null;
                        total += v * mult;
                    }
                    return total > 0 ? total : (double?)null;
                }
                if (parts.Length == 2 || parts.Length == 3)
                {
                    double mult = 1.0, total = 0.0;
                    for (int i = parts.Length - 1; i >= 0; i--)
                    {
                        double v = double.Parse(parts[i], CultureInfo.InvariantCulture);
                        if (i < parts.Length - 1 && v >= 60.0) return null;
                        total += v * mult;
                        mult *= 60.0;
                    }
                    return total > 0 ? total : (double?)null;
                }
            }
            catch { }
            return null;
        }

        // Plain minutes for the "Other..." picker entry: "40", "52.8", "10080".
        // Decimals allowed; 0, negatives and anything over 31 days are null.
        public static double? ParseMinutesText(string s)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) return null;
            try
            {
                double m = double.Parse(s, CultureInfo.InvariantCulture);
                if (m <= 0 || m > 31.0 * 1440) return null;
                return m;
            }
            catch { }
            return null;
        }

        // Set a row's length to any value the picker list does not hold.
        void ShowMinutesCustom(int idx)
        {
            Row r = cfg.Rows[idx];
            SetForegroundWindow(Handle);
            using (Form d = new Form())
            {
                d.FormBorderStyle = FormBorderStyle.FixedToolWindow;
                d.StartPosition = FormStartPosition.Manual;
                d.Size = new Size(Px(250), Px(120));
                d.Location = new Point(Location.X + Width / 2 - Px(125), Location.Y + Height + Px(6));
                d.BackColor = Color.FromArgb(24, 26, 32);
                d.ForeColor = Color.FromArgb(242, 244, 247);
                d.Text = "Set minutes";
                d.ShowInTaskbar = false;
                d.TopMost = true;

                Label l = new Label { Text = "Minutes for " + r.Name + " (e.g. 40, 52.8, 10080):", AutoSize = true, Location = new Point(Px(10), Px(10)) };
                TextBox tb = new TextBox { Location = new Point(Px(10), Px(36)), Width = Px(130), Text = r.Minutes.ToString("0.##", CultureInfo.InvariantCulture) };
                Button ok = new Button { Text = "Set", Location = new Point(Px(155), Px(34)), DialogResult = DialogResult.OK };
                Button cancel = new Button { Text = "Cancel", Location = new Point(Px(10), Px(70)), DialogResult = DialogResult.Cancel };
                d.Controls.Add(l);
                d.Controls.Add(tb);
                d.Controls.Add(ok);
                d.Controls.Add(cancel);
                d.AcceptButton = ok;
                d.CancelButton = cancel;
                d.ActiveControl = tb;
                d.Shown += delegate { tb.Focus(); tb.SelectAll(); };
                d.Activate();

                if (d.ShowDialog(this) == DialogResult.OK)
                {
                    double? m = ParseMinutesText(tb.Text);
                    if (m != null)
                    {
                        r.Minutes = m.Value;
                        SaveRowsIni();
                        Flash(r.Name + " set to " + r.DurationLabel + (r.Running ? " (next start)" : ""));
                        lastPaintKey = "";
                        Invalidate();
                    }
                    else Flash("could not read \"" + tb.Text + "\" - use minutes, up to 31 days");
                }
            }
        }

        // ---------- server wipe anchor (the app's only network call) ----------

        static string FetchServerJson(string region, string type)
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                using (WebClient wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "RRTimers station-timer box");
                    wc.Proxy = null;   // direct; skip system-proxy auto-detect stalls
                    return wc.DownloadString("https://metaforge.app/api/rob-run/servers?region="
                        + Uri.EscapeDataString(region) + "&type=" + Uri.EscapeDataString(type));
                }
            }
            catch { return null; }
        }

        // metaforge's reply -> the one server we asked for. Only the top-level
        // "servers" array is searched, so a same-id entry in the region's closed
        // list can never shadow the live one. Objects are flat, so a bounded
        // per-object pattern is honest here; anything not matching is a miss.
        public static string ParseServerStart(string json, int serverId, out long startTsMs)
        {
            startTsMs = 0;
            int at = (json ?? "").IndexOf("\"servers\":", StringComparison.Ordinal);
            if (at < 0) return null;
            Match m = Regex.Match(json.Substring(at),
                "\\{\"id\":(\\d+),\"name\":\"([^\"]*)\"[^{}]*?\"startTs\":(\\d+)");
            while (m.Success)
            {
                if (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) == serverId)
                {
                    startTsMs = long.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    return m.Groups[2].Value;
                }
                m = m.NextMatch();
            }
            return null;
        }

        // The raid lands 7 days after the server opens - the wipe row's own default.
        public static DateTime RaidUtcFromStartMs(long startTsMs)
        {
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(startTsMs).AddDays(7);
        }

        DateTime raidUtcFromFetch = DateTime.MinValue;

        void ShowServerWipe()
        {
            SetForegroundWindow(Handle);
            raidUtcFromFetch = DateTime.MinValue;
            using (Form d = new Form())
            {
                d.FormBorderStyle = FormBorderStyle.FixedToolWindow;
                d.StartPosition = FormStartPosition.Manual;
                d.Size = new Size(Px(430), Px(218));
                d.Location = new Point(Location.X + Width / 2 - Px(215), Location.Y + Height + Px(6));
                d.BackColor = Color.FromArgb(24, 26, 32);
                d.ForeColor = Color.FromArgb(242, 244, 247);
                d.Text = "Anchor Wipe raid to your server";
                d.ShowInTaskbar = false;
                d.TopMost = true;

                Label lr = new Label { Text = "Region", AutoSize = true, Location = new Point(Px(10), Px(13)), ForeColor = d.ForeColor, BackColor = d.BackColor };
                ComboBox cbR = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(Px(62), Px(10)), Width = Px(60) };
                cbR.Items.AddRange(new object[] { "na", "eu" });
                cbR.SelectedItem = cfg.ServerRegion == "eu" ? "eu" : "na";
                Label lt = new Label { Text = "Type", AutoSize = true, Location = new Point(Px(140), Px(13)), ForeColor = d.ForeColor, BackColor = d.BackColor };
                ComboBox cbT = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(Px(180), Px(10)), Width = Px(115) };
                cbT.Items.AddRange(new object[] { "veterans", "first-timers" });
                cbT.SelectedItem = cfg.ServerType == "first-timers" ? "first-timers" : "veterans";
                Label li = new Label { Text = "Server", AutoSize = true, Location = new Point(Px(310), Px(13)), ForeColor = d.ForeColor, BackColor = d.BackColor };
                TextBox tbId = new TextBox { Location = new Point(Px(355), Px(10)), Width = Px(55), Text = cfg.ServerId };
                Button fetch = new Button { Text = "Fetch", Location = new Point(Px(10), Px(46)) };
                Label res = new Label { AutoSize = false, Location = new Point(Px(10), Px(84)), Size = new Size(Px(400), Px(54)), ForeColor = d.ForeColor, BackColor = d.BackColor, Text = "The raid lands 7 days after your server opened - fetch reads its open time from metaforge.app." };
                Button apply = new Button { Text = "Set wipe row", Location = new Point(Px(10), Px(150)), Enabled = false };
                Button close = new Button { Text = "Close", Location = new Point(Px(110), Px(150)), DialogResult = DialogResult.Cancel };
                d.Controls.AddRange(new Control[] { lr, cbR, lt, cbT, li, tbId, fetch, res, apply, close });
                d.CancelButton = close;
                d.ActiveControl = tbId;
                d.Shown += delegate { tbId.Focus(); tbId.SelectAll(); };
                d.Activate();

                fetch.Click += delegate
                {
                    string region = cbR.SelectedItem as string ?? "na";
                    string type = cbT.SelectedItem as string ?? "veterans";
                    string id = tbId.Text.Trim();
                    res.Text = "asking metaforge.app ...";
                    fetch.Enabled = false;
                    apply.Enabled = false;
                    // never block the box's own ticking on the wire
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        string json = FetchServerJson(region, type);
                        try { d.BeginInvoke((MethodInvoker)delegate { Fetched(d, res, apply, json, region, type, id); }); }
                        catch { }   // dialog closed mid-fetch
                    });
                };
                apply.Click += delegate
                {
                    if (raidUtcFromFetch == DateTime.MinValue) return;
                    int wi = -1;
                    for (int i = 0; i < cfg.Rows.Count; i++) if (cfg.Rows[i].Type == "wipe") { wi = i; break; }
                    if (wi < 0) { AddRow("wipe"); for (int i = 0; i < cfg.Rows.Count; i++) if (cfg.Rows[i].Type == "wipe") { wi = i; break; } }
                    if (wi < 0) return;
                    Row r = cfg.Rows[wi];
                    r.Minutes = Row.DefaultMinutes("wipe");
                    r.Running = true; r.Ready = false; r.Silenced = false;
                    r.EndsUtc = raidUtcFromFetch; r.NextRemindUtc = DateTime.MaxValue;
                    SaveState();
                    Flash("Wipe raid anchored: " + raidUtcFromFetch.ToLocalTime().ToString("ddd M/d h:mm tt", CultureInfo.InvariantCulture));
                    lastPaintKey = "";
                    Invalidate();
                    d.Close();
                };
                d.ShowDialog(this);
            }
        }

        void Fetched(Form d, Label res, Button apply, string json, string region, string type, string id)
        {
            if (IsDisposed || d.IsDisposed) return;
            int sid;
            if (json == null) { res.Text = "could not reach metaforge.app - check you are online, then try again"; return; }
            if (!int.TryParse(id, out sid)) { res.Text = "server id is the 4 digits, e.g. 2568"; return; }
            long ts;
            string nm = ParseServerStart(json, sid, out ts);
            if (nm == null) { res.Text = "no " + type + " server " + id + " is live in " + region.ToUpperInvariant() + " right now"; return; }
            DateTime raid = RaidUtcFromStartMs(ts);
            raidUtcFromFetch = raid;
            res.Text = nm + " \u00b7 raid " + raid.ToLocalTime().ToString("ddd M/d h:mm tt", CultureInfo.InvariantCulture)
                + "  (" + Fmt((raid - Clock()).TotalSeconds) + " from now)";
            apply.Enabled = true;
            // remember the pick for next time
            cfg.ServerRegion = region; cfg.ServerType = type; cfg.ServerId = id;
            SaveRowsIni();
        }

        void BuildMenu(ContextMenuStrip m)
        {
            m.Items.Clear();
            AddMenuItems(m);
        }

        void BuildRowMenu(int idx)
        {
            Row r = cfg.Rows[idx];
            menuRows.Items.Clear();
            if (Row.IsCounter(r.Type))
            {
                string head;
                if (r.Type == "plants")
                {
                    int t, x;
                    Row.PlantsSplit(r.Count, out t, out x);
                    head = "Grow table " + t + ": " + x + "/6";
                }
                else head = r.Name + ": " + r.Count;
                menuRows.Items.Add(head, null, delegate { });
                ((ToolStripMenuItem)menuRows.Items[0]).Enabled = false;
                menuRows.Items.Add(new ToolStripSeparator());
                ToolStripMenuItem rst = new ToolStripMenuItem("Reset count");
                rst.Click += delegate { r.Count = 0; SaveRowsIni(); Flash(r.Name + " reset to 0"); lastPaintKey = ""; Invalidate(); };
                menuRows.Items.Add(rst);
                ToolStripMenuItem rem2 = new ToolStripMenuItem("Remove " + r.Name);
                rem2.Enabled = cfg.Rows.Count > 1;
                rem2.Click += delegate { RemoveRow(idx); };
                menuRows.Items.Add(rem2);
                return;
            }
            string lead = (r.Running || r.Ready) ? "Restart " : "Start ";
            menuRows.Items.Add(lead + r.Name + " (" + r.DurationLabel + ")", null, delegate { StartRow(idx); });
            if (r.Running || r.Ready)
                menuRows.Items.Add("Stop " + r.Name, null, delegate { StopRow(idx); });
            if (r.Running)
                menuRows.Items.Add("Set remaining\u2026 (" + Fmt((r.EndsUtc - Clock()).TotalSeconds) + " left)", null, delegate { ShowSetRemaining(idx); });
            // the station's mod slots - check what you have installed, the row's
            // time follows (applies at the next start)
            Row.ModDef[] rowMods = Row.ModsFor(r.Type);
            if (rowMods.Length > 0)
            {
                ToolStripMenuItem ms = new ToolStripMenuItem("Mods");
                foreach (Row.ModDef m in rowMods)
                {
                    ToolStripMenuItem it = new ToolStripMenuItem(m.Name);
                    it.Checked = r.Mods.Contains(m.Id);
                    string modId = m.Id;
                    it.Click += delegate { ToggleMod(idx, modId); };
                    ms.DropDown.Items.Add(it);
                }
                menuRows.Items.Add(ms);
            }
            // meth rows: the tier is the station's own speed step, so it gets its own
            // picker beside the Mods menu (Lab settlement +20% lives in Mods)
            if (r.Type == "meth")
            {
                ToolStripMenuItem tier = new ToolStripMenuItem("Reactor tier");
                double[] tierMin = new double[] { 60.0, 53.0, 2696.0 / 60.0 };
                string[] tierLbl = new string[] { "1 \u00b7 60 min, tray every 15:00", "2 \u00b7 53 min, tray every 8:50", "3 \u00b7 44:56, tray every 5:37" };
                for (int t = 0; t < tierMin.Length; t++)
                {
                    ToolStripMenuItem it = new ToolStripMenuItem(tierLbl[t]);
                    it.Checked = Math.Abs(r.Minutes - tierMin[t]) < 0.5;
                    int val = t;
                    it.Click += delegate
                    {
                        r.Minutes = tierMin[val];
                        SaveRowsIni();
                        Flash(r.Name + " set to tier " + (val + 1) + " (" + tierLbl[val].Split('\u00b7')[1].Trim() + ")" + (r.Running ? " (next start)" : ""));
                        lastPaintKey = "";
                        Invalidate();
                    };
                    tier.DropDown.Items.Add(it);
                }
                menuRows.Items.Add(tier);
            }
            // any row's minutes can be changed here; the INI takes odd values like 27.5
            ToolStripMenuItem mins = new ToolStripMenuItem("Minutes: " + ((int)Math.Round(r.Minutes)));
            int[] minChoices = new int[] { 1, 2, 3, 5, 10, 15, 20, 25, 30, 35, 40, 45, 60, 90, 120 };
            foreach (int n in minChoices)
            {
                ToolStripMenuItem it = new ToolStripMenuItem(n + " min");
                it.Checked = (int)Math.Round(r.Minutes) == n;
                int val = n;
                it.Click += delegate
                {
                    r.Minutes = val;
                    SaveRowsIni();
                    Flash(r.Name + " set to " + val + " min" + (r.Running ? " (next start)" : ""));
                    lastPaintKey = "";
                    Invalidate();
                };
                mins.DropDown.Items.Add(it);
            }
            // anything the list does not hold - 52.8 for a boosted grow table, 10080 for a wipe
            ToolStripMenuItem other = new ToolStripMenuItem("Other\u2026");
            other.Click += delegate { ShowMinutesCustom(idx); };
            mins.DropDown.Items.Add(other);
            menuRows.Items.Add(mins);
            menuRows.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem dup = new ToolStripMenuItem("Duplicate " + r.Name);
            dup.Click += delegate { DuplicateRow(idx); };
            menuRows.Items.Add(dup);
            ToolStripMenuItem rem = new ToolStripMenuItem("Remove " + r.Name);
            rem.Enabled = cfg.Rows.Count > 1;
            rem.Click += delegate { RemoveRow(idx); };
            menuRows.Items.Add(rem);
            menuRows.Items.Add(new ToolStripSeparator());
            menuRows.Items.Add("More...", null, delegate { SetForegroundWindow(Handle); BuildMenu(menuRows); menuRows.Show(Cursor.Position); });
        }

        ContextMenuStrip menuRows;   // the per-row menu, built on right-click over a row

        // ---------- mouse ----------

        int RowAt(Point p)
        {
            int y = p.Y - Px(PAD);
            if (y < 0) return -1;
            int idx = y / Px(ROW);
            return idx < cfg.Rows.Count ? idx : -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                mouseDown = true; dragged = false; downClicks = e.Clicks;
                downScreen = Cursor.Position; downLocation = Location;
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hoverRow != -1) { hoverRow = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!mouseDown)
            {
                int hr = RowAt(e.Location);
                if (hr != hoverRow) { hoverRow = hr; Cursor = hr >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
                return;
            }
            Point c = Cursor.Position;
            int dx = c.X - downScreen.X, dy = c.Y - downScreen.Y;
            if (!dragged && Math.Abs(dx) + Math.Abs(dy) < Px(5)) return;
            dragged = true;
            Location = new Point(downLocation.X + dx, downLocation.Y + dy);
        }

        // Hush a fired row without losing the "done, come collect it" state:
        // the repeating chime/voice stops and the row sits steady READY.
        void SilenceRow(int idx)
        {
            Row r = cfg.Rows[idx];
            r.Silenced = true;
            r.NextRemindUtc = DateTime.MaxValue;
            SaveState();
            Flash(r.Name + " silenced");
            lastPaintKey = "";
            Invalidate();
        }

        // A click advances one step: an idle row starts; a fired row first silences
        // (the row stays READY - the tray is still done), the next click stops it
        // back to idle, and the one after starts it. A running row needs a
        // double-click so a stray click cannot reset it.
        public void ClickRow(int idx, int clicks)
        {
            Row r = cfg.Rows[idx];
            if (Row.IsCounter(r.Type)) { BumpCounter(idx, +1); return; }
            if (r.Ready)
            {
                if (!r.Silenced) { SilenceRow(idx); return; }
                StopRow(idx); return;
            }
            if (!r.Running) { StartRow(idx); return; }
            if (clicks >= 2) StartRow(idx);
            else Flash("double-click to restart " + r.Name);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && mouseDown)
            {
                mouseDown = false;
                if (dragged) { SaveState(); return; }
                int idx = RowAt(e.Location);
                if (idx < 0) return;
                ClickRow(idx, downClicks);
            }
            else if (e.Button == MouseButtons.Right)
            {
                int idx = RowAt(e.Location);
                SetForegroundWindow(Handle);
                // a counter's right-click is the minus; at zero, or with Shift held,
                // it opens the row's menu instead (Reset count / Remove)
                if (idx >= 0 && CounterRightClickIsMinus(cfg.Rows[idx], (Control.ModifierKeys & Keys.Shift) != 0))
                    BumpCounter(idx, -1);
                else if (idx >= 0) { BuildRowMenu(idx); menuRows.Show(Cursor.Position); }
                else { BuildMenu(menuRows); menuRows.Show(Cursor.Position); }
            }
        }

        // ---------- paint ----------

        static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // the time column is as wide as the widest thing it ever shows, measured in the
        // real font - "READY" and an hours-long countdown are both wider than "44:30"
        static float TimeColumn(Graphics g, Font timeFont)
        {
            float w = g.MeasureString("READY", timeFont).Width;
            float hours = g.MeasureString("1:23:45", timeFont).Width;
            if (hours > w) w = hours;
            float days = g.MeasureString("23d 23h", timeFont).Width;
            if (days > w) w = days;
            return w;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Render(e.Graphics, Clock());
        }

        public void Render(Graphics g, DateTime now)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);
            Color textCol = Color.FromArgb(242, 244, 247);
            Color dim = Color.FromArgb(138, 145, 158);
            Color track = Color.FromArgb(40, 44, 52);

            using (Pen border = new Pen(Color.FromArgb(46, 50, 60), 1f))
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

            StringFormat right = new StringFormat();
            right.Alignment = StringAlignment.Far;
            right.LineAlignment = StringAlignment.Center;
            StringFormat left = new StringFormat(StringFormatFlags.NoWrap);
            left.Trimming = StringTrimming.EllipsisCharacter;

            for (int i = 0; i < cfg.Rows.Count; i++)
            {
                Row r = cfg.Rows[i];
                float top = Px(PAD) + i * Px(ROW);
                RectangleF row = new RectangleF(Px(6), top, Width - Px(12), Px(ROW) - Px(6));
                Color col = Row.ColorOf(r.Type);

                string timeText, sub;
                float frac = 0f;
                Color timeCol = textCol;
                if (r.Running)
                {
                    double rem = (r.EndsUtc - now).TotalSeconds;
                    timeText = Fmt(rem);
                    frac = (float)Math.Max(0, Math.Min(1, rem / r.TotalSeconds));
                    sub = "ready at " + r.EndsUtc.ToLocalTime().ToString("h:mm tt", CultureInfo.InvariantCulture);
                }
                else if (r.Ready)
                {
                    timeText = "READY";
                    sub = "waiting " + Fmt((now - r.EndsUtc).TotalSeconds) + "  \u00b7  click to " + (r.Silenced ? "stop" : "silence");
                    // a plain fill: rounded arc paths render as wedges under some GDI+ stacks.
                    // alerting rows blink bright; a silenced one sits at the steady shade
                    bool lit = !r.Silenced && blink;
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(lit ? 235 : 150, col)))
                        g.FillRectangle(b, row);
                    timeCol = Color.FromArgb(12, 14, 18);
                }
                else if (Row.IsCounter(r.Type))
                {
                    if (r.Type == "plants")
                    {
                        int t, x;
                        Row.PlantsSplit(r.Count, out t, out x);
                        timeText = x + "/6";
                        timeCol = r.Count == 0 ? Color.FromArgb(90, 96, 108) : textCol;
                        sub = x == 6
                            ? (t >= 6 ? "all tables full" : "full - one more click starts table " + (t + 1))
                            : "click +1 \u00b7 right-click -1";
                    }
                    else
                    {
                        timeText = r.Count.ToString();
                        timeCol = r.Count == 0 ? Color.FromArgb(90, 96, 108) : textCol;
                        sub = r.Count == 0 ? "empty - time to pick some up" : "click +1 \u00b7 right-click -1";
                    }
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(45, col)))
                        g.FillRectangle(b, row);
                }
                else
                {
                    timeText = "--:--";
                    timeCol = Color.FromArgb(90, 96, 108);
                    sub = r.DurationLabel + "  \u00b7  click to start";
                }

                Color nameCol = r.Ready ? Color.FromArgb(12, 14, 18) : col;
                Color subCol = r.Ready ? Color.FromArgb(30, 34, 40) : dim;
                bool hot = hoverRow == i;

                float timeW = TimeColumn(g, fTime) + Px(4);
                RectangleF nameRect = new RectangleF(row.X + Px(8), top + Px(3), row.Width - timeW - Px(16), Px(20));
                // the sub line stops short of the time column, so a long sub never collides with it
                RectangleF subRect = new RectangleF(row.X + Px(9), top + Px(22), row.Width - timeW - Px(18), Px(16));
                RectangleF timeRect = new RectangleF(row.Right - timeW, top, timeW, Px(ROW) - Px(12));
                // the grow card's name carries the table number it is currently filling
                string shownName = r.Name;
                if (r.Type == "plants")
                {
                    int t, x;
                    Row.PlantsSplit(r.Count, out t, out x);
                    shownName = "Grow table " + t;
                }
                using (SolidBrush b = new SolidBrush(nameCol)) g.DrawString(shownName.ToUpperInvariant(), fName, b, nameRect, left);
                // a meth cook pops a tray each quarter of the run - show it between
                // the name and the countdown, e.g. METH COOK ... (2x tray ready) 31:07
                if (r.Type == "meth" && r.Running)
                {
                    int trays = Row.MethTraysOut((r.EndsUtc - now).TotalSeconds, r.TotalSeconds);
                    if (trays > 0)
                        using (SolidBrush b = new SolidBrush(col))
                            g.DrawString("(" + trays + "x tray ready)", fSub, b, nameRect, right);
                }
                using (SolidBrush b = new SolidBrush(subCol)) g.DrawString(sub, fSub, b, subRect, left);
                using (SolidBrush b = new SolidBrush(timeCol)) g.DrawString(timeText, fTime, b, timeRect, right);
                if (hot && !r.Ready)
                {
                    using (Pen hp = new Pen(Color.FromArgb(70, 255, 255, 255), 1f))
                        g.DrawRectangle(hp, row.X, row.Y, row.Width, row.Height);
                }

                if (!r.Ready && !Row.IsCounter(r.Type))
                {
                    RectangleF bar = new RectangleF(row.X + Px(8), top + Px(ROW) - Px(11), row.Width - Px(16), Px(3));
                    using (SolidBrush b = new SolidBrush(track)) g.FillRectangle(b, bar);
                    if (frac > 0)
                        using (SolidBrush b = new SolidBrush(col)) g.FillRectangle(b, bar.X, bar.Y, bar.Width * frac, bar.Height);
                }
            }

            // status line
            float sy = Px(PAD) + cfg.Rows.Count * Px(ROW);
            string status = DateTime.Now < statusUntilUtc ? statusText : cfg.Rows.Count + " timers  \u00b7  click a row to start it";
            using (SolidBrush b = new SolidBrush(Color.FromArgb(110, 116, 128)))
                g.DrawString(status, fStatus, b, new RectangleF(Px(14), sy, Width - Px(26), Px(STATUS)), left);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SaveState();
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            tick.Stop();
            base.OnFormClosed(e);
        }

        // ---------- self-test (RRTimers.exe --selftest <folder>) ----------
        // Runs the checks headless (works under xvfb on Linux too), renders sample states
        // to PNGs and writes a report. Exit code 1 on any failure.

        static int Check(List<string> fails, string name, bool ok)
        {
            if (!ok) fails.Add(name);
            return ok ? 1 : 0;
        }

        static int PxOf(OverlayForm f, int v) { return (int)Math.Round(v * f.DPI); }

        // takes the form explicitly: a bare Shot() inside SelfTest would render the outer
        // selftest form instead of the fixture (the bug that made three identical PNGs)
        static void Shot(OverlayForm f, string path, DateTime now)
        {
            using (Bitmap bmp = new Bitmap(f.Width, f.Height))
            {
                using (Graphics g = Graphics.FromImage(bmp)) f.Render(g, now);
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        public int SelfTest(string outDir)
        {
            System.IO.Directory.CreateDirectory(outDir);
            List<string> fails = new List<string>();
            List<string> logLines = new List<string>();
            int passed = 0;
            string iniPath = System.IO.Path.Combine(outDir, "selftest.ini");

            // --- config: defaults parse ---
            Config d = Config.Parse("");
            passed += Check(fails, "empty text gives 3 rows", d.Rows.Count == 3);
            passed += Check(fails, "row 1 workbench 30", d.Rows[0].Type == "workbench" && d.Rows[0].Minutes == 30 && d.Rows[0].Name == "Workbench");
            passed += Check(fails, "row 2 freezer 60", d.Rows[1].Type == "freezer" && d.Rows[1].Minutes == 60 && d.Rows[1].Name == "Freezer");
            passed += Check(fails, "row 3 meth 60", d.Rows[2].Type == "meth" && d.Rows[2].Minutes == 60 && d.Rows[2].Name == "Meth cook");
            passed += Check(fails, "settings defaults", d.Volume == 100 && d.Voice && d.RemindSeconds == 120 && d.Opacity == 92 && d.TopMost);

            // --- config: full round-trip through BuildIni ---
            d.Rows[0].Mods.Add("locksmith");
            d.RemindSeconds = 0;
            Config rt = Config.Parse(d.BuildIni());
            passed += Check(fails, "round-trip rows", rt.Rows.Count == 3 && rt.Rows[0].Mods.Contains("locksmith") && rt.Rows[1].Mods.Count == 0 && rt.Rows[2].Minutes == 60);
            passed += Check(fails, "round-trip settings", rt.RemindSeconds == 0 && rt.Opacity == 92);

            // --- config: junk never throws, falls back sanely ---
            Config junk = Config.Parse("[settings]\nvolume=abc\nopacity=5000\nremind_every_seconds=-5\n[timer]\ntype=sandwich\nminutes=xyz\nname=\n[timer]\n\n");
            passed += Check(fails, "junk volume falls back", junk.Volume == 100);
            passed += Check(fails, "junk opacity clamps", junk.Opacity == 100);
            passed += Check(fails, "junk remind clamps", junk.RemindSeconds == 0);
            passed += Check(fails, "unknown type becomes workbench", junk.Rows.Count == 2 && junk.Rows[0].Type == "workbench");
            passed += Check(fails, "bad minutes fall back to type default", junk.Rows[0].Minutes == 30 && junk.Rows[0].Name == "Workbench");
            passed += Check(fails, "typeless timer block gets defaults", junk.Rows[1].Type == "workbench" && junk.Rows[1].Minutes == 30);

            // --- a settings file that arrives empty or unreadable never silently
            // becomes the 3 defaults and buries the real one (the 2026-12-27 class:
            // a power-off mid-save truncated the ini, Parse refilled defaults, the
            // next click overwrote the setup). Load falls back to the .bak; Save is
            // atomic and leaves a one-generation backup; an unreadable original is
            // copied aside as .bad-<timestamp> before the first fresh save. ---
            string guardDir = System.IO.Path.Combine(outDir, "guard");
            Directory.CreateDirectory(guardDir);
            string g1 = System.IO.Path.Combine(guardDir, "g1.ini");
            File.WriteAllText(g1 + ".bak", "[settings]\n[timer]\ntype=contrabench\n[timer]\ntype=freezer\n", Encoding.UTF8);
            File.WriteAllText(g1, "", Encoding.UTF8);                     // truncated to nothing
            Config gb = Config.Load(g1);
            passed += Check(fails, "empty ini loads the .bak rows", gb.Rows.Count == 2 && gb.Rows[0].Type == "contrabench");
            string g2 = System.IO.Path.Combine(guardDir, "g2.ini");
            File.WriteAllText(g2, "x", Encoding.UTF8);                    // unreadable-shaped (no sections)
            Config gf = Config.Load(g2);
            gf.Rows.Add(new Row()); gf.Rows[0].Mods.Add("locksmith");    // he re-enters something...
            gf.Save();                                                    // ...and saves
            string[] bads = Directory.GetFiles(guardDir, "g2.ini.bad-*");
            passed += Check(fails, "unreadable original is kept as .bad-<ts>", bads.Length == 1 && File.ReadAllText(bads[0]).Trim() == "x");
            passed += Check(fails, "recovered load says so", !string.IsNullOrEmpty(gf.LoadNotice));
            string g3 = System.IO.Path.Combine(guardDir, "g3.ini");
            Config h = Config.Parse(""); h.Rows.Add(new Row()); h.Path = g3;
            h.Save();                                                     // first save: file appears
            h.Rows.Add(new Row()); h.Save();                              // second save: .bak of the first
            passed += Check(fails, "save is atomic and leaves a one-generation .bak",
                Config.Parse(File.ReadAllText(g3)).Rows.Count == 5 &&
                File.Exists(g3 + ".bak") && Config.Parse(File.ReadAllText(g3 + ".bak")).Rows.Count == 4 &&
                !File.Exists(g3 + ".tmp"));
            Config hc = Config.Load(g3);
            passed += Check(fails, "healthy ini loads clean with no notice", hc.Rows.Count == 5 && string.IsNullOrEmpty(hc.LoadNotice) && !hc.PreserveOnNextSave);
            // state writes go through the same atomic path
            Clock = delegate { return new DateTime(2026, 12, 27, 23, 0, 0, DateTimeKind.Utc); };
            cfg.Path = iniPath;   // the selftest form's config normally has no path
            cfg.Rows[0].Running = false;
            StartRow(0);                                                  // state save #1 (dest exists from earlier tests)
            string st = StatePath();
            File.Delete(st); StartRow(0);                                 // fresh dest, then again for the .bak
            StartRow(0);
            passed += Check(fails, "state saves are atomic with a .bak", File.Exists(st) && File.Exists(st + ".bak") && !File.Exists(st + ".tmp"));
            // every save rotates a 20-deep trail: .bak (newest previous), .bak.1 ...
            // .bak.19 - a loss event can never again erase its own evidence
            for (int gi = 1; gi <= 4; gi++)
            {
                h.Rows.Add(new Row()); h.Save();
            }
            passed += Check(fails, "saves rotate a 20-deep generation trail",
                File.Exists(g3 + ".bak.1") && File.Exists(g3 + ".bak.2") && File.Exists(g3 + ".bak.3") &&
                Config.Parse(File.ReadAllText(g3 + ".bak.1")).Rows.Count == 7 &&
                Config.Parse(File.ReadAllText(g3 + ".bak.2")).Rows.Count == 6 &&
                Config.Parse(File.ReadAllText(g3 + ".bak.3")).Rows.Count == 5);

            // --- running timers are keyed by WHO the row is, not where it sits ---
            // (2026-12-27: he removed + re-added the wipe row; the add inserted it at
            // index 0, every index shifted, and each running timer landed on a row of
            // the wrong type and was silently dropped - "timers keep wiping")
            string[] stLines = File.ReadAllLines(st);
            bool nameKeyed = false, indexKeyed = false;
            foreach (string ln in stLines)
                if (ln.StartsWith("end.n.")) nameKeyed = true;
                else if (ln.StartsWith("end.")) indexKeyed = true;
            passed += Check(fails, "state ends are name-keyed, never index-keyed", nameKeyed && !indexKeyed);
            // a reorder must not cost a running timer its countdown: shift the rows
            // under the saved ends and reload
            DateTime before = cfg.Rows[0].EndsUtc;
            Row moved = cfg.Rows[0]; cfg.Rows.RemoveAt(0); cfg.Rows.Insert(cfg.Rows.Count, moved);
            LoadState();
            passed += Check(fails, "a running timer survives its row moving", cfg.Rows[cfg.Rows.Count - 1].Running && cfg.Rows[cfg.Rows.Count - 1].EndsUtc == before);
            // legacy index-keyed state (from every version before tonight) still restores
            File.WriteAllLines(st, new string[] { "pos=1,1", "end.1." + cfg.Rows[1].Type + "=" + before.Ticks });
            foreach (Row r2 in cfg.Rows) { r2.Running = false; r2.Ready = false; }
            LoadState();
            passed += Check(fails, "legacy index-keyed ends still restore", cfg.Rows[1].Running);
            // a transient read failure retries before ever touching the .bak
            Config.ReadTries = 0;
            Config.Load(g3);
            passed += Check(fails, "a healthy file reads in one try", Config.ReadTries == 1);

            // --- mod math (subtractive: time x (1 - sum)) ---
            Row w = new Row();
            passed += Check(fails, "workbench base 30", w.EffectiveMinutes == 30 && w.TotalSeconds == 1800);
            w.Mods.Add("locksmith");
            passed += Check(fails, "locksmith alone = the classic 24", w.EffectiveMinutes == 24 && w.TotalSeconds == 1440);
            w.Mods.Add("saw");
            passed += Check(fails, "two 20% tools = 18", w.EffectiveMinutes == 18);
            w.Mods.Add("plasma");
            passed += Check(fails, "full tool kit = 10:30 (30 x 0.65)", w.EffectiveMinutes == 10.5 && w.TotalSeconds == 630);
            Row fzOld = new Row(); fzOld.Type = "freezer"; fzOld.Minutes = 45; fzOld.Mods.Add("evaporator"); fzOld.Mods.Add("refrigerant");
            passed += Check(fails, "freezer 45 both modules = 33:53 (45 x 0.753)", fzOld.TotalSeconds == 2033);
            Row grw = new Row(); grw.Type = "grow"; grw.Minutes = 60; grw.Mods.Add("fan"); grw.Mods.Add("pump"); grw.Mods.Add("uv");
            passed += Check(fails, "grow all three boosters = 30 (measured)", grw.EffectiveMinutes == 30);
            Row cb2 = new Row(); cb2.Type = "contrabench"; cb2.Minutes = 30; cb2.Mods.Add("printer15");
            passed += Check(fails, "basic printer = 25:30 (play-measured, not the rounded 26)", cb2.EffectiveMinutes == 25.5 && cb2.TotalSeconds == 1530);
            Row sf2 = new Row(); sf2.Type = "safe"; sf2.Minutes = 60; sf2.Mods.Add("locksmith"); sf2.Mods.Add("saw"); sf2.Mods.Add("plasma");
            passed += Check(fails, "tooled safe = 21", sf2.EffectiveMinutes == 21);
            Row wBase = new Row();
            passed += Check(fails, "duration label stays whole minutes", wBase.DurationLabel == "30 minutes");
            passed += Check(fails, "duration label shows half minutes as m:ss", cb2.DurationLabel == "25:30 \u00b7 Printer 15%");

            // --- mods parse: valid ids only, one per slot group, legacy upgraded= maps ---
            Config mp = Config.Parse("[timer]\ntype=workbench\nmods=locksmith, bogus, locksmith\n[timer]\ntype=contrabench\nmods=printer15,printer25\n[timer]\ntype=freezer\nupgraded=on\n[timer]\ntype=workbench\nupgraded=on\n");
            // sorted by group: workbench(junk-mods), workbench(legacy), contrabench, freezer
            passed += Check(fails, "mod junk and duplicates filtered", mp.Rows[0].Mods.Count == 1 && mp.Rows[0].Mods[0] == "locksmith");
            passed += Check(fails, "legacy upgraded=on workbench = locksmith", mp.Rows[1].Mods.Count == 1 && mp.Rows[1].EffectiveMinutes == 24);
            passed += Check(fails, "printer grades are exclusive (first wins)", mp.Rows[2].Mods.Count == 1 && mp.Rows[2].Mods[0] == "printer15");
            passed += Check(fails, "legacy upgraded=on freezer = both modules (60 x 0.753 = 45:11)", mp.Rows[3].Mods.Count == 2 && mp.Rows[3].TotalSeconds == 2711);
            passed += Check(fails, "mod list round-trips", Config.Parse(mp.BuildIni()).Rows[2].Mods.Contains("printer15"));

            // --- custom rows: any duration, grouped last, no mods ---
            Config cu = Config.Parse("[timer]\ntype=custom\nminutes=17\n");
            passed += Check(fails, "custom row parses with its minutes", cu.Rows[0].Type == "custom" && cu.Rows[0].Minutes == 17 && cu.Rows[0].Name == "Custom");
            passed += Check(fails, "custom has no mod slots", Row.ModsFor("custom").Length == 0 && cu.Rows[0].EffectiveMinutes == 17);
            Config cgr = Config.Parse("[timer]\ntype=meth\n[timer]\ntype=custom\n[timer]\ntype=workbench\n");
            passed += Check(fails, "custom rows group last", cgr.Rows[0].Type == "workbench" && cgr.Rows[1].Type == "meth" && cgr.Rows[2].Type == "custom");

            // --- the state file is named after the ini, so a self-test beside the real one cannot clobber it ---
            passed += Check(fails, "state file is named after the ini", StateFileFor(System.IO.Path.Combine(outDir, "RRTimers.ini")).EndsWith("RRTimers.state") && StateFileFor(System.IO.Path.Combine(outDir, "selftest.ini")).EndsWith("selftest.state"));

            // --- set remaining: what the player types re-syncs a running countdown ---
            passed += Check(fails, "remaining 10:01 parses to 601 s", ParseRemaining("10:01") == 601.0);
            passed += Check(fails, "remaining 90 parses to 90 minutes", ParseRemaining("90") == 5400.0);
            passed += Check(fails, "remaining 1:00:30 parses to 3630 s", ParseRemaining("1:00:30") == 3630.0);
            passed += Check(fails, "remaining 75 in the minutes slot is rejected", ParseRemaining("75:00") == null);
            passed += Check(fails, "remaining junk and empty are rejected", ParseRemaining("abc") == null && ParseRemaining("") == null);
            Row mt = new Row(); mt.Type = "meth"; mt.Minutes = 60;
            passed += Check(fails, "meth 60", mt.EffectiveMinutes == 60 && mt.TotalSeconds == 3600);

            // --- contrabench: 30 base, printer grades ---
            Row cb = new Row(); cb.Type = "contrabench";
            passed += Check(fails, "contrabench base 30", cb.EffectiveMinutes == 30);
            cb.Mods.Add("printer15");
            passed += Check(fails, "basic printer = 25:30", cb.EffectiveMinutes == 25.5 && cb.TotalSeconds == 1530);
            Row cb45 = new Row(); cb45.Type = "contrabench"; cb45.Minutes = 45; cb45.Mods.Add("printer25");
            passed += Check(fails, "good printer scales with minutes (45 -> 33:45)", cb45.TotalSeconds == 2025);

            // --- engine: end detection + remind schedule, with a hand-turned clock ---
            DateTime t0 = new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc);
            Config ec = Config.Parse("");
            ec.Path = iniPath;
            OverlayForm ef = new OverlayForm(ec, true);
            Clock = delegate { return t0; };
            try
            {
                ef.cfg.Rows[0].Mods.Add("locksmith");
                ef.StartRow(0);
                passed += Check(fails, "start sets ends at +24 min for tooled workbench", ef.cfg.Rows[0].Running && ef.cfg.Rows[0].EndsUtc == t0.AddMinutes(24));

                Clock = delegate { return t0.AddMinutes(24).AddSeconds(1); };
                ef.OnTick();
                passed += Check(fails, "tick flips to ready and fires the first alert", ef.cfg.Rows[0].Ready && ef.AlertsFired == 1);
                DateTime remind1 = ef.cfg.Rows[0].NextRemindUtc;
                passed += Check(fails, "first remind is +120 s", remind1 == t0.AddMinutes(24).AddSeconds(121));

                Clock = delegate { return remind1; };
                ef.OnTick();
                passed += Check(fails, "remind fires again and re-arms", ef.AlertsFired == 2 && ef.cfg.Rows[0].NextRemindUtc == remind1.AddSeconds(120));

                Clock = delegate { return remind1.AddSeconds(250); };
                ef.OnTick();
                // one more remind fell due (at +120 s); the next sits at +370 s, so the total is 3
                passed += Check(fails, "remind keeps the 120 s spacing", ef.AlertsFired == 3 && ef.cfg.Rows[0].NextRemindUtc == remind1.AddSeconds(370));

                // once mode
                Config oc = Config.Parse("[settings]\nremind_every_seconds=0\n");
                oc.Path = iniPath;
                OverlayForm of2 = new OverlayForm(oc, true);
                Clock = delegate { return t0; };
                of2.StartRow(0);
                Clock = delegate { return t0.AddMinutes(30).AddSeconds(1); };
                of2.OnTick();
                Clock = delegate { return t0.AddHours(2); };
                of2.OnTick();
                passed += Check(fails, "remind 0 alerts once", of2.AlertsFired == 1);
                int of2count = of2.AlertsFired;

                // remind floor: remind=10 still waits at least 15 s between repeats
                Config fc = Config.Parse("[settings]\nremind_every_seconds=10\n");
                fc.Path = iniPath;
                OverlayForm ff = new OverlayForm(fc, true);
                Clock = delegate { return t0; };
                ff.StartRow(0);
                Clock = delegate { return t0.AddMinutes(45).AddSeconds(1); };
                ff.OnTick();
                DateTime fr = ff.cfg.Rows[0].NextRemindUtc;
                // the first remind waits the full setting (10 s); the 15 s floor is for re-arms
                passed += Check(fails, "first remind waits the setting (got " + fr.ToString("O") + ", want " + t0.AddMinutes(45).AddSeconds(11).ToString("O") + ")", fr == t0.AddMinutes(45).AddSeconds(11));
                Clock = delegate { return fr; };
                ff.OnTick();
                DateTime fr2 = ff.cfg.Rows[0].NextRemindUtc;
                passed += Check(fails, "re-arms respect the 15 s floor (got " + fr2.ToString("O") + ", want " + fr.AddSeconds(15).ToString("O") + ")", fr2 == fr.AddSeconds(15));
                int ffcount = ff.AlertsFired;

                // --- state round-trip ---
                DateTime t1 = t0.AddMinutes(10);
                Clock = delegate { return t1; };
                ef.cfg.Rows[1].Running = true;
                ef.cfg.Rows[1].EndsUtc = t1.AddMinutes(45);
                ef.SaveState();
                Config lc = Config.Parse(Config.DefaultText);
                lc.Path = iniPath;
                OverlayForm lf = new OverlayForm(lc, true);
                lf.LoadState();
                passed += Check(fails, "state restores a running freezer", lf.cfg.Rows[1].Running && lf.cfg.Rows[1].EndsUtc == t1.AddMinutes(45));
                // the load clock sits at t1, before row 0's end: the loader correctly
                // restores it as still running, with the exact saved instant
                passed += Check(fails, "state restores the running workbench with its end", lf.cfg.Rows[0].Running && lf.cfg.Rows[0].EndsUtc == t0.AddMinutes(24));

                // --- geometry ---
                passed += Check(fails, "RowAt finds each row", ef.RowAt(new Point(10, PxOf(ef, PAD))) == 0 && ef.RowAt(new Point(10, PxOf(ef, PAD + ROW - 1))) == 0 && ef.RowAt(new Point(10, PxOf(ef, PAD + ROW))) == 1);
                passed += Check(fails, "RowAt past the last row is -1", ef.RowAt(new Point(10, PxOf(ef, PAD + 3 * ROW))) == -1);
                string k1 = ef.PaintKey(t0), k2 = ef.PaintKey(t0.AddSeconds(30));
                passed += Check(fails, "paint key changes as time moves", k1 != k2);

                // --- rows stay grouped: workbenches, contrabenches, freezers, meths ---
                Config gr = Config.Parse("[timer]\ntype=freezer\nname=FZ1\n[timer]\ntype=workbench\nname=WB1\n[timer]\ntype=contrabench\nname=CB1\n[timer]\ntype=meth\n[timer]\ntype=workbench\nname=WB2\n");
                passed += Check(fails, "parse groups rows by type", gr.Rows.Count == 5 && gr.Rows[0].Name == "WB1" && gr.Rows[1].Name == "WB2" && gr.Rows[2].Name == "CB1" && gr.Rows[3].Type == "freezer" && gr.Rows[4].Type == "meth");
                ef.AddRow("workbench");
                passed += Check(fails, "added row joins the workbench group", ef.cfg.Rows.Count == 4 && ef.cfg.Rows[1].Name == "Workbench 2" && ef.cfg.Rows[2].Type == "freezer");
                ef.AddRow("meth");
                // [WB, WB2, FZ, Meth, Meth 2]: the new meth joins the old one at the bottom
                passed += Check(fails, "added meth row joins the bottom group", ef.cfg.Rows.Count == 5 && ef.cfg.Rows[2].Type == "freezer" && ef.cfg.Rows[3].Type == "meth" && ef.cfg.Rows[4].Type == "meth");
                ef.RemoveRow(1);
                ef.RemoveRow(3);
                passed += Check(fails, "rows removed back to three", ef.cfg.Rows.Count == 3);

                // --- duplicate: the clone carries mods + minutes, never the identity ---
                ef.cfg.Rows[1].Mods = new List<string>(new string[] { "evaporator", "refrigerant", "labdist" });
                ef.cfg.Rows[1].Count = 4;
                ef.cfg.Rows[1].Running = true;
                ef.cfg.Rows[1].EndsUtc = t1.AddMinutes(5);
                ef.DuplicateRow(1);
                passed += Check(fails, "duplicate lands under the original with its mods",
                    ef.cfg.Rows.Count == 4 && ef.cfg.Rows[2].Type == "freezer" && ef.cfg.Rows[2].Name == "Freezer 2" &&
                    ef.cfg.Rows[2].Mods.Count == 3 && ef.cfg.Rows[2].Mods.Contains("labdist"));
                passed += Check(fails, "duplicate starts idle, counters at zero",
                    !ef.cfg.Rows[2].Running && ef.cfg.Rows[2].EndsUtc == default(DateTime) && ef.cfg.Rows[2].Count == 0 && !ef.cfg.Rows[2].Silenced);
                passed += Check(fails, "duplicate carries minutes (the meth tier)", Math.Abs(ef.cfg.Rows[2].Minutes - ef.cfg.Rows[1].Minutes) < 0.01);
                ef.DuplicateRow(2);
                passed += Check(fails, "duplicate names never collide", ef.cfg.Rows.Count == 5 && ef.cfg.Rows[3].Name == "Freezer 3");
                // put the fixture back the way the later render checks expect it
                ef.RemoveRow(3);
                ef.RemoveRow(2);
                passed += Check(fails, "duplicates removed, back to the original three", ef.cfg.Rows.Count == 3);

                // --- freezer: the game-data number and its mods ---
                Row fz = new Row(); fz.Type = "freezer"; fz.Minutes = 60; fz.Mods.Add("evaporator"); fz.Mods.Add("refrigerant");
                passed += Check(fails, "freezer with both modules runs 45:11 (60 x 0.753)", fz.TotalSeconds == 2711);
                passed += Check(fails, "freezer modded label names them", fz.DurationLabel == "45:11 \u00b7 Evaporator, Refrigerant");
                Row fz2 = new Row(); fz2.Type = "freezer"; fz2.Minutes = 60;
                passed += Check(fails, "freezer plain runs 60", fz2.EffectiveMinutes == 60 && !fz2.DurationLabel.Contains("\u00b7"));

                // --- the six researched rows ---
                passed += Check(fails, "grow defaults 60 Grow table", Row.DefaultMinutes("grow") == 60 && Row.DefaultName("grow") == "Grow table");
                passed += Check(fails, "crate defaults 15 Crate open", Row.DefaultMinutes("crate") == 15 && Row.DefaultName("crate") == "Crate open");
                passed += Check(fails, "safe defaults 60 Safe open", Row.DefaultMinutes("safe") == 60 && Row.DefaultName("safe") == "Safe open");
                passed += Check(fails, "city defaults 35 Looty Bay", Row.DefaultMinutes("city") == 35 && Row.DefaultName("city") == "Looty Bay");
                passed += Check(fails, "tax defaults 60 Tax batch", Row.DefaultMinutes("tax") == 60 && Row.DefaultName("tax") == "Tax batch");
                passed += Check(fails, "wipe defaults 10080 Wipe raid", Row.DefaultMinutes("wipe") == 10080 && Row.DefaultName("wipe") == "Wipe raid");
                passed += Check(fails, "types with no mod registry stay bare",
                    Row.ModsFor("city").Length == 0 && Row.ModsFor("tax").Length == 0 && Row.ModsFor("wipe").Length == 0 &&
                    Row.ModsFor("custom").Length == 0);
                passed += Check(fails, "open tools fit every open timer",
                    Row.ModsFor("workbench").Length == 3 && Row.ModsFor("crate").Length == 3 && Row.ModsFor("safe").Length == 3 &&
                    Row.ModsFor("grow").Length == 3 && Row.ModsFor("freezer").Length == 3 && Row.ModsFor("contrabench").Length == 2 &&
                    Row.ModsFor("meth").Length == 1);
                Config rt6 = Config.Parse("[timer]\ntype=workbench\n[timer]\ntype=wipe\nminutes=10080\n[timer]\ntype=grow\nminutes=52.8\n[timer]\ntype=city\n");
                // sorted by group: workbench, grow, city, wipe
                passed += Check(fails, "wipe 7-day minutes round-trip", rt6.Rows[3].Type == "wipe" && rt6.Rows[3].Minutes == 10080);
                passed += Check(fails, "odd grow minutes round-trip", rt6.Rows[1].Type == "grow" && rt6.Rows[1].Minutes == 52.8);
                passed += Check(fails, "city default fills when minutes omitted", rt6.Rows[2].Type == "city" && rt6.Rows[2].Minutes == 35);
                Config cap6 = Config.Parse("[timer]\ntype=wipe\nminutes=999999\n");
                passed += Check(fails, "minutes cap at 31 days", cap6.Rows[0].Minutes == 44640);
                Config ord6 = Config.Parse("[timer]\ntype=custom\n[timer]\ntype=wipe\n[timer]\ntype=meth\n[timer]\ntype=grow\n[timer]\ntype=city\n[timer]\ntype=workbench\n");
                passed += Check(fails, "researched rows group after meth, custom still last",
                    ord6.Rows[0].Type == "workbench" && ord6.Rows[1].Type == "meth" && ord6.Rows[2].Type == "grow" &&
                    ord6.Rows[3].Type == "city" && ord6.Rows[4].Type == "wipe" && ord6.Rows[5].Type == "custom");
                Row dl1 = new Row(); dl1.Type = "wipe"; dl1.Minutes = 10080;
                Row dl2 = new Row(); dl2.Type = "tax"; dl2.Minutes = 1440;
                Row dl3 = new Row(); dl3.Type = "city"; dl3.Minutes = 35;
                passed += Check(fails, "wipe label says 7 days", dl1.DurationLabel == "7 days");
                passed += Check(fails, "1440 label says 1 day", dl2.DurationLabel == "1 day");
                passed += Check(fails, "35 label says 35 minutes", dl3.DurationLabel == "35 minutes");
                passed += Check(fails, "minutes text plain", OverlayForm.ParseMinutesText("40") == 40);
                passed += Check(fails, "minutes text decimal", OverlayForm.ParseMinutesText("52.8") == 52.8);
                passed += Check(fails, "minutes text week", OverlayForm.ParseMinutesText("10080") == 10080);
                passed += Check(fails, "minutes text junk is null",
                    OverlayForm.ParseMinutesText("soon") == null && OverlayForm.ParseMinutesText("") == null &&
                    OverlayForm.ParseMinutesText("0") == null && OverlayForm.ParseMinutesText("-5") == null &&
                    OverlayForm.ParseMinutesText("999999") == null);

                // --- click steps: idle starts, READY silences then stops, running needs a double ---
                Config ckc = Config.Parse(Config.DefaultText);
                ckc.Path = iniPath;
                OverlayForm cf = new OverlayForm(ckc, true);
                Clock = delegate { return t0; };
                cf.ClickRow(0, 1);
                passed += Check(fails, "click starts an idle row", cf.cfg.Rows[0].Running && !cf.cfg.Rows[0].Ready);
                Clock = delegate { return t0.AddMinutes(24).AddSeconds(1); };
                cf.OnTick();
                int firedAtReady = cf.AlertsFired;
                passed += Check(fails, "row runs to READY alerting", cf.cfg.Rows[0].Ready && !cf.cfg.Rows[0].Running && !cf.cfg.Rows[0].Silenced && firedAtReady == 1);
                cf.ClickRow(0, 1);
                passed += Check(fails, "first click on READY silences it, row stays READY",
                    cf.cfg.Rows[0].Ready && cf.cfg.Rows[0].Silenced && !cf.cfg.Rows[0].Running && cf.cfg.Rows[0].NextRemindUtc == DateTime.MaxValue);
                Clock = delegate { return t0.AddMinutes(24).AddSeconds(201); };   // past the +120 s remind slot
                cf.OnTick();
                passed += Check(fails, "a silenced row never repeats the alert", cf.AlertsFired == firedAtReady);
                cf.ClickRow(0, 1);
                passed += Check(fails, "second click stops it", !cf.cfg.Rows[0].Ready && !cf.cfg.Rows[0].Running && !cf.cfg.Rows[0].Silenced);
                cf.ClickRow(0, 1);
                DateTime cfEnd = cf.cfg.Rows[0].EndsUtc;
                passed += Check(fails, "click after the stop starts it again", cf.cfg.Rows[0].Running && !cf.cfg.Rows[0].Ready);
                cf.ClickRow(0, 1);
                passed += Check(fails, "stray click on a running row changes nothing", cf.cfg.Rows[0].Running && cf.cfg.Rows[0].EndsUtc == cfEnd);
                Clock = delegate { return t0.AddMinutes(24).AddSeconds(211); };   // so the restart's new end differs
                cf.ClickRow(0, 2);
                passed += Check(fails, "double-click restarts a running row", cf.cfg.Rows[0].Running && cf.cfg.Rows[0].EndsUtc == cfEnd.AddSeconds(10));

                // --- meth tray milestones: one per quarter of the run ---
                passed += Check(fails, "no trays at the start", Row.MethTraysOut(3600, 3600) == 0 && Row.MethTraysOut(3599, 3600) == 0);
                passed += Check(fails, "first tray at 45 min left", Row.MethTraysOut(2700, 3600) == 1 && Row.MethTraysOut(2701, 3600) == 0);
                passed += Check(fails, "second tray at 30 min left", Row.MethTraysOut(1800, 3600) == 2);
                passed += Check(fails, "third tray at 15 min left", Row.MethTraysOut(900, 3600) == 3);
                passed += Check(fails, "the fourth tray is the READY chime, not a tag", Row.MethTraysOut(0, 3600) == 3);
                // tier 2: 6 ticks x 530 s = 3180 s; tier 3: 8 x 337 s = 2696 s
                passed += Check(fails, "tier 2 tray at each 8:50 mark", Row.MethTraysOut(3180 - 530, 3180) == 1 && Row.MethTraysOut(3180 - 2 * 530, 3180) == 2);
                passed += Check(fails, "tier 2 tops out at 5 tags", Row.MethTraysOut(3180 - 6 * 530, 3180) == 5 && Row.MethTraysOut(0, 3180) == 5);
                passed += Check(fails, "tier 3 tray at each 5:37 mark", Row.MethTraysOut(2696 - 337, 2696) == 1 && Row.MethTraysOut(2696 - 5 * 337, 2696) == 5);
                passed += Check(fails, "tier 3 tops out at 7 tags", Row.MethTraysOut(0, 2696) == 7);

                // --- lab district: the settlement Laboratory building speeds the whole
                // cooking cycle by 20% (reactor, freezer, lab table - the game's Location
                // Benefits). Reservoir is extra-harvest CHANCE, not time, so grow rows
                // never get it. The tray ticks are the cycle cut by its tick count, so
                // they shrink with it: t1 720 s, t2 424 s, t3 269.6 s.
                Row ml1 = new Row(); ml1.Type = "meth"; ml1.Minutes = 60; ml1.Mods.Add("labdist");
                passed += Check(fails, "lab district meth t1 = 48:00", ml1.TotalSeconds == 2880);
                passed += Check(fails, "lab district t1 tray every 12:00", Row.MethTraysOut(2880 - 720, 2880) == 1 && Row.MethTraysOut(2880 - 2 * 720, 2880) == 2);
                passed += Check(fails, "lab district t1 tops out at 3 tags", Row.MethTraysOut(0, 2880) == 3);
                Row ml2 = new Row(); ml2.Type = "meth"; ml2.Minutes = 53; ml2.Mods.Add("labdist");
                passed += Check(fails, "lab district meth t2 = 42:24", ml2.TotalSeconds == 2544);
                passed += Check(fails, "lab district t2 tray every 7:04", Row.MethTraysOut(2544 - 424, 2544) == 1 && Row.MethTraysOut(2544 - 5 * 424, 2544) == 5);
                passed += Check(fails, "lab district t2 tops out at 5 tags", Row.MethTraysOut(0, 2544) == 5);
                Row ml3 = new Row(); ml3.Type = "meth"; ml3.Minutes = 2696.0 / 60.0; ml3.Mods.Add("labdist");
                passed += Check(fails, "lab district meth t3 = 35:57", ml3.TotalSeconds == 2157);
                passed += Check(fails, "lab district t3 tray every 4:30", Row.MethTraysOut(2157 - 1.5 * 269.6, 2157) == 1 && Row.MethTraysOut(2157 - 7.5 * 269.6, 2157) == 7);
                passed += Check(fails, "lab district t3 tops out at 7 tags", Row.MethTraysOut(0, 2157) == 7);
                Row fl1 = new Row(); fl1.Type = "freezer"; fl1.Minutes = 60; fl1.Mods.Add("labdist");
                passed += Check(fails, "lab district freezer = 48:00", fl1.TotalSeconds == 2880);
                Row fl3 = new Row(); fl3.Type = "freezer"; fl3.Minutes = 60; fl3.Mods.Add("evaporator"); fl3.Mods.Add("refrigerant"); fl3.Mods.Add("labdist");
                passed += Check(fails, "freezer full kit + lab = 33:11 (stacking stays subtractive)", fl3.TotalSeconds == 1991);
                passed += Check(fails, "lab district parses from the ini and round-trips",
                    Config.Parse("[timer]\ntype=meth\nmods=labdist\n").Rows[0].Mods.Count == 1 &&
                    Config.Parse(Config.Parse("[timer]\ntype=freezer\nmods=labdist\n").BuildIni()).Rows[0].Mods.Contains("labdist"));
                passed += Check(fails, "grow refuses the lab mod (Reservoir is harvest chance, not time)",
                    Config.Parse("[timer]\ntype=grow\nmods=labdist\n").Rows[0].Mods.Count == 0);

                // --- day-scale countdowns read as days, and parse back ---
                passed += Check(fails, "wipe countdown reads 6d 23h", OverlayForm.Fmt(6 * 86400.0 + 23 * 3600.0 + 59 * 60.0 + 51.0) == "6d 23h");
                passed += Check(fails, "exactly one day reads 1d 0h", OverlayForm.Fmt(86400.0) == "1d 0h");
                passed += Check(fails, "just under a day still reads clock", OverlayForm.Fmt(86399.0) == "23:59:59");
                passed += Check(fails, "6d 23h parses back", OverlayForm.ParseRemaining("6d 23h") == 6 * 86400.0 + 23 * 3600.0);
                passed += Check(fails, "bare 6d parses to six days", OverlayForm.ParseRemaining("6d") == 6 * 86400.0);
                passed += Check(fails, "mixed units parse", OverlayForm.ParseRemaining("2h 30m") == 9000.0);
                passed += Check(fails, "units with minutes still parse", OverlayForm.ParseRemaining("6d 23h 45m") == 6 * 86400.0 + 23 * 3600.0 + 2700.0);
                passed += Check(fails, "junk unit is null", OverlayForm.ParseRemaining("6x") == null && OverlayForm.ParseRemaining("d") == null);

                // --- server wipe: parse metaforge's list, anchor the raid ---
                const string srvJson = "{\"region\":{\"closed\":[{\"id\":2568,\"name\":\"Decoy Closed\",\"startTs\":111}]}," +
                    "\"servers\":[{\"id\":1234,\"name\":\"Other Place\",\"occupancy\":0,\"startTs\":1797000000000,\"fullAt\":null}," +
                    "{\"id\":2568,\"name\":\"Coastal Desierto\",\"occupancy\":1,\"startTs\":1797438930000,\"scheduled\":false,\"peak\":0,\"fullAt\":null,\"wipes\":0}]}";
                long srvTs;
                string srvNm = OverlayForm.ParseServerStart(srvJson, 2568, out srvTs);
                passed += Check(fails, "server parse finds the live entry, not the closed decoy", srvNm == "Coastal Desierto" && srvTs == 1797438930000);
                long srvTs2;
                passed += Check(fails, "server parse finds the other server", OverlayForm.ParseServerStart(srvJson, 1234, out srvTs2) == "Other Place" && srvTs2 == 1797000000000);
                long srvTs3;
                passed += Check(fails, "unknown server id misses cleanly", OverlayForm.ParseServerStart(srvJson, 9999, out srvTs3) == null && srvTs3 == 0);
                passed += Check(fails, "raid is seven days after open", OverlayForm.RaidUtcFromStartMs(1797438930000) == new DateTime(2026, 12, 23, 16, 35, 30, DateTimeKind.Utc));

                // --- unknown settings survive the app's row rewrite ---
                File.WriteAllText(iniPath, "[settings]\nvolume=80\nmy_note=hello world\n; a note line\n[timer]\ntype=workbench\n", Encoding.UTF8);
                Config sv = Config.Parse(File.ReadAllText(iniPath, Encoding.UTF8));
                sv.Path = iniPath;
                sv.Rows[0].Mods.Add("locksmith");
                sv.Save();
                string savedIni = File.ReadAllText(iniPath, Encoding.UTF8);
                passed += Check(fails, "unknown settings keys survive the rewrite", savedIni.Contains("my_note=hello world") && savedIni.Contains("; a note line"));
                passed += Check(fails, "owned keys still rewritten", savedIni.Contains("volume=80") && savedIni.Contains("mods=locksmith") && savedIni.Contains("server_region="));
                Config sv2 = Config.Parse(savedIni);
                passed += Check(fails, "rewritten file still parses with its rows", sv2.Rows.Count == 1 && sv2.Rows[0].Mods.Contains("locksmith") && sv2.Volume == 80 && sv2.ServerRegion == "na");

                // --- counters: reagent backlog and the single grow-table card ---
                Config cc = Config.Parse("[timer]\ntype=reagents\ncount=4\n[timer]\ntype=plants\nname=Grow table 1\ncount=6\n[timer]\ntype=plants\nname=Grow table 2\ncount=2\n[timer]\ntype=workbench\n");
                // sorted, and the two per-table rows fold into one frontier card (6+2=8)
                passed += Check(fails, "per-table rows fold into one frontier card", cc.Rows.Count == 3 && cc.Rows[2].Type == "plants" && cc.Rows[2].Count == 8);
                int gt, gx;
                Row.PlantsSplit(8, out gt, out gx);
                passed += Check(fails, "frontier 8 shows table 2, 2/6", gt == 2 && gx == 2);
                Row.PlantsSplit(0, out gt, out gx);
                passed += Check(fails, "zero shows table 1, 0/6", gt == 1 && gx == 0);
                Row.PlantsSplit(6, out gt, out gx);
                passed += Check(fails, "six shows table 1 full", gt == 1 && gx == 6);
                Row.PlantsSplit(36, out gt, out gx);
                passed += Check(fails, "thirty-six is table 6 full", gt == 6 && gx == 6);
                OverlayForm cf2 = new OverlayForm(cc, true);
                cf2.cfg.Path = iniPath;
                cf2.ClickRow(2, 1);
                cf2.ClickRow(2, 1);
                cf2.ClickRow(2, 1);
                cf2.ClickRow(2, 1);
                passed += Check(fails, "clicking a full table advances to the next", cf2.cfg.Rows[2].Count == 12);
                Row.PlantsSplit(cf2.cfg.Rows[2].Count, out gt, out gx);
                passed += Check(fails, "twelve reads table 2 full", gt == 2 && gx == 6);
                for (int k = 0; k < 30; k++) cf2.ClickRow(2, 1);
                passed += Check(fails, "the card tops out at six tables", cf2.cfg.Rows[2].Count == 36);
                cf2.BumpCounter(2, -1);
                passed += Check(fails, "right-click un-winds across a table boundary", cf2.cfg.Rows[2].Count == 35);
                Config ccRt = Config.Parse(cf2.cfg.BuildIni());
                passed += Check(fails, "packed count survives the ini round-trip", ccRt.Rows[2].Type == "plants" && ccRt.Rows[2].Count == 35);
                passed += Check(fails, "count above the cap clamps on parse", Config.Parse("[timer]\ntype=plants\ncount=99\n").Rows[0].Count == 36);
                cf2.AddRow("plants");
                int plantRows = 0; foreach (Row pr in cf2.cfg.Rows) if (pr.Type == "plants") plantRows++;
                passed += Check(fails, "only one grow card exists", plantRows == 1);

                // --- a counter's right-click: minus while it can go down, menu at zero or with Shift ---
                Row ctr = new Row(); ctr.Type = "reagents"; ctr.Count = 5;
                passed += Check(fails, "counter right-click counts down", CounterRightClickIsMinus(ctr, false));
                passed += Check(fails, "shift opens the menu, not the minus", !CounterRightClickIsMinus(ctr, true));
                ctr.Count = 0;
                passed += Check(fails, "right-click at zero opens the menu", !CounterRightClickIsMinus(ctr, false));
                passed += Check(fails, "a timer row never routes to the minus", !CounterRightClickIsMinus(new Row(), false));
                passed += Check(fails, "a null row never routes to the minus", !CounterRightClickIsMinus(null, false));

                // --- render sample states to PNGs ---
                Clock = delegate { return t0; };
                ef.cfg.Rows[0].Running = false; ef.cfg.Rows[0].Ready = false;
                ef.cfg.Rows[0].Mods.Add("locksmith");
                ef.cfg.Rows[1].Running = true; ef.cfg.Rows[1].Ready = false; ef.cfg.Rows[1].EndsUtc = t0.AddSeconds(44 * 60 + 30);
                ef.cfg.Rows[2].Running = false; ef.cfg.Rows[2].Ready = true; ef.cfg.Rows[2].EndsUtc = t0.AddSeconds(-75);
                ef.blink = true;
                Shot(ef, System.IO.Path.Combine(outDir, "overlay_mixed.png"), t0);

                ef.cfg.Rows[1].Running = false; ef.cfg.Rows[2].Ready = false;
                Shot(ef, System.IO.Path.Combine(outDir, "overlay_idle_upgraded.png"), t0);

                ef.cfg.Rows[0].Running = true; ef.cfg.Rows[0].EndsUtc = t0.AddMinutes(24);
                ef.cfg.Rows[1].Running = true; ef.cfg.Rows[1].EndsUtc = t0.AddMinutes(44);
                ef.cfg.Rows[2].Running = true; ef.cfg.Rows[2].EndsUtc = t0.AddSeconds(3599);
                Shot(ef, System.IO.Path.Combine(outDir, "overlay_running.png"), t0);

                logLines.Add("checks passed: " + passed);
                logLines.Add("alerts fired during engine tests: " + (ef.AlertsFired + of2count + ffcount));
                logLines.Add("failures: " + fails.Count);
                foreach (string fl in fails) logLines.Add("FAIL " + fl);
                File.WriteAllLines(System.IO.Path.Combine(outDir, "selftest.txt"), logLines.ToArray());
            }
            finally
            {
                Clock = delegate { return DateTime.UtcNow; };
            }

            Console.WriteLine(fails.Count == 0 ? "SELFTEST OK " + passed : "SELFTEST FAILED " + fails.Count);
            foreach (string fl in fails) Console.WriteLine("FAIL " + fl);
            return fails.Count == 0 ? 0 : 1;
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length >= 2 && args[0] == "--selftest")
            {
                int rc;
                using (OverlayForm f = new OverlayForm(Config.Parse(Config.DefaultText), true))
                {
                    rc = f.SelfTest(args[1]);
                }
                Environment.Exit(rc);
                return;
            }

            bool isNew;
            using (Mutex mx = new Mutex(true, "RRTimers_SingleInstance", out isNew))
            {
                if (!isNew) return; // already running
                Application.Run(new OverlayForm(Config.Load(Config.FindPath())));
            }
        }
    }
}
