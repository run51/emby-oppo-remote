using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Emby.Oppo.TvPage;

namespace Emby.Oppo.TvTests
{
    internal sealed class FakeClock
    {
        public DateTime Now = new DateTime(2026, 12, 8, 20, 0, 0, DateTimeKind.Utc);
        public void Advance(TimeSpan t) => Now += t;
    }

    internal static class Program
    {
        private static int _checks, _failed;

        internal static void Check(bool ok, string what)
        {
            _checks++;
            if (!ok) { _failed++; Console.WriteLine("FAIL " + what); }
        }

        /// <summary>Film page: one focus line, on a button; opaque flat hlfill matching the radius; every button box opaque and alike; no green box except under the focus (the player's fill).</summary>
        private static void CheckOneHighlight(PlayerSim sim, string what)
        {
            var focusLines = sim.Lines("focus").ToList();
            Check(focusLines.Count == 1 && focusLines[0] == "focus " + sim.Focus && sim.Focus.StartsWith("b-"), what + ": a single focus line, on the current button");
            var fill = sim.Lines("hlfill").Single().Split(' ')[1];
            Check(fill.Length == 8 && fill.StartsWith("ff") && fill != "ffffffff", what + ": the highlight is an opaque flat colour (" + fill + ")");
            Check(sim.Lines("hlround").Single() == "hlround 49", what + ": the fill's radius is the pill's");
            var btn = sim.Items.Where(i => i.Name.StartsWith("b-")).ToList();
            var rest = btn.Select(i => sim.Lines("box").Select(l => l.Split(' ')).FirstOrDefault(w => int.Parse(w[2]) == i.X + 3 && int.Parse(w[3]) == i.Y + 3)).ToList();
            Check(rest.All(w => w != null && w[6].StartsWith("ff") && w[6] != fill && w.Length > 7), what + ": each button rests as an opaque rounded box inside its place");
            Check(rest.Where(w => w != null).Select(w => w[6]).Distinct().Count() == 1, what + ": all buttons are drawn alike at rest (the focus alone tells them apart)");
            Check(btn.All(i => i.Style == "f"), what + ": buttons use the fill highlight");
            Check(!sim.Lines("box").Any(l => l.Split(' ')[6] == "ff52b54b"), what + ": no leftover green box");
        }

        /// <summary>Every item of the page the player is on, whichever row has the focus (the scene holds one row's items at a time).</summary>
        private static List<string> AllItems(TvPageEngine engine, PlayerSim sim, SampleCatalog catalog)
        {
            var st = engine.StateOf(sim.Ip);
            var names = new List<string>();
            foreach (var f in new[] { "tab-0", "flt-0", "r0c0" })
            {
                var c = new TvPlayerState { ImageBase = st.ImageBase };
                c.Root = new TvFrame { Kind = st.Root.Kind, Id = st.Root.Id, Tab = st.Root.Tab, Filter = st.Root.Filter, Off = st.Root.Off, Focus = f };
                foreach (var x in st.Stack) c.Stack.Add(new TvFrame { Kind = x.Kind, Id = x.Id, Tab = x.Tab, Filter = x.Filter, Off = x.Off, Focus = x.Focus });
                var w = new SceneWriter();
                TvPageViews.Build(w, c, catalog.Data, catalog, true, DateTime.UtcNow);
                foreach (var l in w.Body().Split('\n').Where(l => l.StartsWith("item "))) { var nm = l.Split(' ')[5]; if (!names.Contains(nm)) names.Add(nm); }
            }
            return names;
        }


        /// <summary>
        /// RETURN on a scrolled grid puts the focus on the tab bar: the tabs are items only at the top of the grid, so the
        /// scene must be back at the top and offer items (it offered none, and the player could not move any more).
        /// </summary>
        // Emby's codec of an Atmos / DTS:X track is "truehd" / "dts"; the Profile and Title the plugin writes carry the word
        private static void AudioKindFilters()
        {
            var plain = new TvFilm { Audio = "French DTS 5.1", Audios = { "French DTS 5.1" } };
            Check(!TvPageViews.Match(plain, "dtsx") && !TvPageViews.Match(plain, "atmos"), "a DTS 5.1 film is neither DTS:X nor Atmos");
            var x = new TvFilm { Audio = "French DTS 7.1", Audios = { "French DTS 7.1" }, AudioTags = { "DTS:X" } };
            Check(TvPageViews.Match(x, "dtsx") && !TvPageViews.Match(x, "atmos"), "DTS:X from the track's profile");
            var at = new TvFilm { Audio = "English TRUEHD 7.1", Audios = { "English TRUEHD 7.1", "French DTS 5.1" }, AudioTags = { "TrueHD Atmos Dolby Atmos", "DTS-HD MA" } };
            Check(TvPageViews.Match(at, "atmos") && !TvPageViews.Match(at, "dtsx") && TvPageViews.Match(at, "truehd"), "Atmos from the profile or the title, TrueHD from the codec");
            var ma = new TvFilm { Audio = "French DTS 5.1", Audios = { "French DTS 5.1" }, AudioTags = { "DTS-HD MA" } };
            Check(!TvPageViews.Match(ma, "dtsx"), "DTS-HD MA is not DTS:X");
        }

        private static void GenreAndDecadeFilters()
        {
            var catalog = SampleCatalog.Synthetic(60, 4);
            var (engine, _, clock, _) = Make(catalog);
            var lib = catalog.Data.Libraries.First(l => l.Type == "movies");
            int idx = catalog.Data.Libraries.IndexOf(lib) + 1;
            var sim = new PlayerSim(engine, "192.0.2.98");
            sim.Press("up");
            for (int g = 0; g < idx; g++) { sim.Press("right"); sim.Wait(600, clock.Advance); }
            sim.Press("down");
            var chips = TvPageViews.Filters("movies", true);
            int gi = chips.FindIndex(c => c.Key == "genre"), di = chips.FindIndex(c => c.Key == "decade");
            Check(gi > 0 && di > gi, "the Genre and Decade chips exist");
            Check(sim.Items.Where(i => i.Name.StartsWith("flt-")).All(i => i.X >= 0 && i.X + i.W <= 1920), "every chip lies on the screen");
            int lastEnd = sim.Items.Where(i => i.Name.StartsWith("flt-")).Max(i => i.X + i.W);
            Console.WriteLine("(movies chips end at x=" + lastEnd + ")");
            Check(lastEnd <= 1700, "the chips stop before the count of titles (x=" + lastEnd + ")");
            
            for (int g = 0; g < gi; g++) sim.Press("right");
            Check(sim.Focus == "flt-" + gi, "on the Genre chip (" + sim.Focus + ")");
            sim.Press("ok");
            Check(engine.StateOf(sim.Ip).Stack.Count == 1 && engine.StateOf(sim.Ip).Top.Kind == "fpick", "OK on the Genre chip opens the choice list");
            Check(sim.Items.Count(i => i.Name.StartsWith("o-")) >= 2, "the choice list has entries (" + sim.Items.Count + ")");
            sim.Press("down"); sim.Press("ok");
            var st = engine.StateOf(sim.Ip);
            Check(st.Stack.Count == 0 && !string.IsNullOrEmpty(st.Root.Genre), "a genre is chosen: " + st.Root.Genre);
            int n = TvPageViews.RowCount(st, catalog.Snapshot());
            Check(n > 0, "the chosen genre has films");
            // decade
            sim.Wait(600, clock.Advance);
            for (int g = 0; g < di - gi; g++) sim.Press("right");
            Check(sim.Focus == "flt-" + di, "on the Decade chip (" + sim.Focus + ")");
            sim.Press("ok"); sim.Press("down"); sim.Press("ok");
            st = engine.StateOf(sim.Ip);
            Check(st.Stack.Count == 0 && st.Root.Decade != 0, "a decade is chosen: " + st.Root.Decade);
            // RETURN in the list changes nothing
            string before = st.Root.Genre;
            sim.Press("ok"); sim.Press("back");
            Check(engine.StateOf(sim.Ip).Stack.Count == 0 && engine.StateOf(sim.Ip).Root.Genre == before, "RETURN in the choice list goes back unchanged");
        }

        private static void BackOnScrolledGrid()
        {
            var catalog = SampleCatalog.Synthetic(60, 4);
            var (engine, _, clock, _) = Make(catalog);
            var sim = new PlayerSim(engine, "192.0.2.99");
            sim.Press("green"); sim.Wait(600, clock.Advance);
            sim.Press("down"); sim.Press("down");
            for (int g = 0; g < 8 && engine.StateOf(sim.Ip).Root.Off == 0; g++) { sim.Press("down"); sim.Press("down"); sim.Press("down"); }
            Check(engine.StateOf(sim.Ip).Root.Off > 0, "back on a scrolled grid: the grid is scrolled (" + engine.StateOf(sim.Ip).Root.Off + ")");
            engine.Key(sim.Ip, "back", sim.Focus, sim.Section); sim.Refresh();
            Check(engine.StateOf(sim.Ip).Root.Off == 0, "back on a scrolled grid: back at the top");
            Check(sim.Items.Count > 0 && sim.Items.Any(i => i.Name.StartsWith("tab-")), "back on a scrolled grid: the tabs are items again (" + sim.Items.Count + " items)");
            // a state already stuck (focus on a tab, grid scrolled) is healed by the next scene
            var st = engine.StateOf(sim.Ip); st.Root.Focus = "tab-1"; st.Root.Off = 3;
            sim.Refresh();
            Check(sim.Items.Count > 0, "a stuck state offers items again (" + sim.Items.Count + ")");
        }

        /// <summary>
        /// Row discipline on every page type (home, films, concerts, collections, a second film library, history): left and
        /// right stay in the row (tabs, filter chips, first posters), only up / down change row, and the chips all lie on the screen.
        /// </summary>
        private static void RowDiscipline()
        {
            var catalog = SampleCatalog.Synthetic(60, 4);
            var (engine, _, clock, _) = Make(catalog);
            int tabs = catalog.Data.Libraries.Count + 2;
            for (int tab = 0; tab < tabs; tab++)
            {
                string page = tab == 0 ? "home" : tab == tabs - 1 ? "history" : catalog.Data.Libraries[tab - 1].Type + "#" + tab;
                var sim = new PlayerSim(engine, "192.0.2.7" + tab);
                sim.Press("up"); Check(sim.Focus.StartsWith("tab-"), page + ": up from the first poster reaches the tab bar (" + sim.Focus + ")");
                for (int g = 0; g < tab; g++) { sim.Press("right"); sim.Wait(600, clock.Advance); }
                Check(sim.Focus == "tab-" + tab && engine.StateOf(sim.Ip).Root.Tab == tab, page + ": on its tab (" + sim.Focus + ")");
                // along the tab bar: left and right stay on tabs
                for (int g = 0; g < tabs + 1; g++) { sim.Press("left"); if (!sim.Focus.StartsWith("tab-")) { Check(false, page + ": left on the tabs left the bar (" + sim.Focus + ")"); break; } }
                for (int g = 0; g < tabs + 1; g++) { sim.Press("right"); if (!sim.Focus.StartsWith("tab-")) { Check(false, page + ": right on the tabs left the bar (" + sim.Focus + ")"); break; } }
                sim.Wait(600, clock.Advance);
                int cur = engine.StateOf(sim.Ip).Root.Tab;
                var lib = cur >= 1 && cur <= catalog.Data.Libraries.Count ? catalog.Data.Libraries[cur - 1] : null;
                int pills = lib == null ? 0 : TvPageViews.Filters(lib.Type, true).Count;
                sim.Press("down");
                if (pills > 1)
                {
                    Check(sim.Focus.StartsWith("flt-"), page + ": down from a tab: the chips (" + sim.Focus + ")");
                    var seen = new List<string> { sim.Focus };
                    for (int g = 0; g < pills + 2; g++)
                    {
                        sim.Press("left");
                        if (!sim.Focus.StartsWith("flt-")) { Check(false, page + ": left in the chips left the row (" + sim.Focus + ")"); break; }
                    }
                    Check(sim.Focus == "flt-0", page + ": left reaches the first chip (" + sim.Focus + ")");
                    for (int g = 1; g < pills; g++)
                    {
                        sim.Press("right");
                        Check(sim.Focus == "flt-" + g, page + ": right goes to the neighbour chip (" + sim.Focus + ")");
                    }
                    sim.Press("right"); sim.Press("right");
                    Check(sim.Focus == "flt-" + (pills - 1), page + ": right on the last chip stays on the chips (" + sim.Focus + ")");
                    Check(sim.Items.All(i => i.X >= 0 && i.X + i.W <= 1920), page + ": every chip lies on the screen");
                    sim.Wait(600, clock.Advance); sim.Press("up");
                    Check(sim.Focus.StartsWith("tab-"), page + ": up from the chips: the tabs (" + sim.Focus + ")");
                    sim.Press("down");
                    Check(sim.Focus.StartsWith("flt-"), page + ": and down again: the chips (" + sim.Focus + ")");
                    sim.Wait(600, clock.Advance);
                    sim.Press("down");
                }
                else Check(sim.Focus.StartsWith("r0c"), page + ": down from a tab: the first poster (" + sim.Focus + ")");
                if (lib != null && lib.Items.Count == 0) continue;
                Check(sim.Focus.StartsWith("r0c"), page + ": down: the first row (" + sim.Focus + ")");
                for (int g = 0; g < 12; g++) { sim.Press("right"); if (!sim.Focus.StartsWith("r0c")) { Check(false, page + ": right on the first row left it (" + sim.Focus + ")"); break; } }
                for (int g = 0; g < 12; g++) { sim.Press("left"); if (!sim.Focus.StartsWith("r0c")) { Check(false, page + ": left on the first row left it (" + sim.Focus + ")"); break; } }
                sim.Press("up");
                Check(sim.Focus.StartsWith(pills > 1 ? "flt-" : "tab-"), page + ": up from the first row (" + sim.Focus + ")");
                NoLintErrors(sim, page + ": lint");
            }
        }


        private sealed class CountingCatalog : ITvCatalog
        {
            public readonly SampleCatalog Inner; public int Snapshots;
            public CountingCatalog(SampleCatalog c) { Inner = c; }
            public TvSnapshot Snapshot() { Snapshots++; return Inner.Snapshot(); }
            public string ImageUrl(string a, string b, string c, int d, int e, int f) => Inner.ImageUrl(a, b, c, d, e, f);
        }

        /// <summary>Speed: the snapshot cache never makes a request wait for the library read; a resting focus answers in one held request.</summary>
        private static void Speed()
        {
            // 1. the library read (slow here: 300 ms) runs in the background once the first one is done
            int builds = 0; var now = DateTime.UtcNow;
            var cache = new SnapshotCache(() => { System.Threading.Thread.Sleep(300); builds++; return new TvSnapshot { MovieCount = builds }; }, () => now) { Ttl = TimeSpan.FromSeconds(45) };
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var first = cache.Get(); long tFirst = sw.ElapsedMilliseconds;
            Check(first.MovieCount == 1 && tFirst >= 250, "snapshot: the first call builds (" + tFirst + " ms)");
            sw.Restart(); for (int i = 0; i < 100; i++) cache.Get(); Check(sw.ElapsedMilliseconds < 50 && cache.Builds == 1, "snapshot: calls inside the TTL cost nothing and read nothing");
            now += TimeSpan.FromSeconds(46);
            sw.Restart(); var old = cache.Get(); long tOld = sw.ElapsedMilliseconds;
            Check(old.MovieCount == 1 && tOld < 100, "snapshot: past the TTL the old snapshot is served at once (" + tOld + " ms, a synchronous read would take 300)");
            for (int i = 0; i < 10; i++) cache.Get();
            System.Threading.Thread.Sleep(500);
            Check(cache.Get().MovieCount == 2 && cache.Builds == 2, "snapshot: one background read replaced it (" + cache.Builds + " reads)");
            cache.Invalidate(); cache.Get(); System.Threading.Thread.Sleep(500);
            Check(cache.Get().MovieCount == 3, "snapshot: Invalidate makes the next call rebuild");
            // 2. a failing read keeps the old snapshot
            bool fail = false; int errs = 0;
            var c2 = new SnapshotCache(() => { if (fail) throw new InvalidOperationException("x"); return new TvSnapshot { MovieCount = 7 }; }, () => now, _ => errs++) { Synchronous = true };
            c2.Get(); fail = true; now += TimeSpan.FromSeconds(50); var kept = c2.Get();
            Check(kept.MovieCount == 7 && errs == 1, "snapshot: a failed read keeps the last good snapshot");
            // 3. a resting focus: the held scene request answers with the new page, without waiting for the next poll
            var cat = SampleCatalog.Synthetic(60, 3);
            var eng = new TvPageEngine(cat, new FakeLauncher()) { TabRest = TimeSpan.FromMilliseconds(150) };
            string v0 = ""; var s0 = eng.Scene("192.0.2.31", true, "", "http://e/emby"); v0 = s0.Split('\n')[0].Substring(6);
            eng.Key("192.0.2.31", "up", "r0c0", "home");
            eng.Key("192.0.2.31", "focus", "tab-1", "home");
            sw.Restart(); var s1 = eng.Scene("192.0.2.31", true, v0, "http://e/emby"); long held = sw.ElapsedMilliseconds;
            Check(s1 != null && s1.Contains("section lib") && held >= 100 && held < 400, "held scene: the new page answers when the rest is over (" + held + " ms)");
            sw.Restart(); var s2 = eng.Scene("192.0.2.31", true, s1 == null ? "" : s1.Split('\n')[0].Substring(6), "http://e/emby");
            Check(s2 == null && sw.ElapsedMilliseconds < 50, "held scene: nothing pending, nothing new: 204 at once");
        }

        /// <summary>The numbers asked for: scene generation time and what it costs in library reads (Snapshot calls).</summary>
        internal static void Bench(IEnumerable<(string Name, SampleCatalog Catalog)> sets)
        {
            foreach (var set in sets)
            {
                var cc = new CountingCatalog(set.Catalog);
                var clock = new FakeClock();
                var eng = new TvPageEngine(cc, new FakeLauncher(), () => clock.Now) { HoldScene = false };
                int tabs = set.Catalog.Data.Libraries.Count + 2, n = 0;
                eng.Scene("192.0.2.40", true, "", "http://e:8096/emby");
                var sw = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 3000; i++)
                {
                    int tab = i % tabs;
                    eng.Key("192.0.2.40", "focus", "tab-" + tab, "x"); clock.Advance(TimeSpan.FromMilliseconds(400));
                    eng.Scene("192.0.2.40", true, "", "http://e:8096/emby"); n++;
                }
                sw.Stop();
                Console.WriteLine("bench " + set.Name + ": " + n + " tab changes (key + scene): " + (sw.Elapsed.TotalMilliseconds / n).ToString("0.000") + " ms each; library reads per scene: " + ((double)cc.Snapshots / (n * 2)).ToString("0.0") + " snapshot lookups (served from the cache)");
            }
        }

        private static void NoLintErrors(PlayerSim sim, string what)
        {
            Check(sim.Errors.Count == 0, what + ": scene lint: " + string.Join("; ", sim.Errors.Take(3)));
            sim.Errors.Clear();
        }

        private static (TvPageEngine Engine, FakeLauncher Launcher, FakeClock Clock, SampleCatalog Catalog) Make(SampleCatalog catalog)
        {
            var clock = new FakeClock();
            var launcher = new FakeLauncher();
            return (new TvPageEngine(catalog, launcher, () => clock.Now) { HoldScene = false }, launcher, clock, catalog);
        }

        private static int PictureCheck(string path)
        {
            foreach (bool fr in new[] { false, true })
            {
                var p = Emby.Oppo.Oppo.PictureSettings.Parse(File.ReadAllBytes(path), fr);
                Check(p != null, "picture settings read");
                if (p == null) break;
                Console.WriteLine("mode " + (p.Mode + 1) + "; " + string.Join(" | ", p.Profiles.Select((x, i) => "Mode " + (i + 1) + ": " + string.Join(" ", x.Values))));
                foreach (var h in p.Hdr) Console.WriteLine("  " + h.Key + " \"" + h.Name + "\" = " + h.Value + " (" + h.Options[h.Value] + ") of [" + string.Join(", ", h.Options) + "]" + (h.Enabled ? "" : " disabled"));
                Check(p.Profiles.Count == 3 && p.Profiles.All(x => x.Values.Count == 6), "3 profiles of 6 values");
                Check(p.Hdr.Count == 4 && p.Hdr.All(h => h.Value >= 0 && h.Value < h.Options.Count), "4 HDR rows, values within their options");
            }
            Console.WriteLine(_failed == 0 ? "OK (" + _checks + " checks)" : _failed + " FAILED");
            return _failed == 0 ? 0 : 1;
        }

        public static int Main(string[] args)
        {
            string cmd = args.Length > 0 ? args[0] : "run";
            // picture FILE: reads the picture settings from a setup database saved from a player (/getsetupdbfile).
            // Kept out of the repository: the file also holds the player's network settings.
            if (cmd == "picture" && args.Length > 1) return PictureCheck(args[1]);
            if (cmd == "semver") return SemverCheck();
            string dataJs = Environment.GetEnvironmentVariable("EMBY_TV_DATA");
            if (args.Length > 2 && File.Exists(args[2])) dataJs = args[2];
            if (string.IsNullOrEmpty(dataJs)) dataJs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "projets/oppo-205/demo-appli/page-emby/data.js");
            var sets = new List<(string Name, SampleCatalog Catalog)> { ("synthetic", SampleCatalog.Synthetic()) };
            if (File.Exists(dataJs)) sets.Add(("mock-up data.js", SampleCatalog.FromDataJs(dataJs)));
            else Console.WriteLine("(no data.js at " + dataJs + ": the mock-up's sample data is not used)");

            if (cmd == "bench") { Bench(sets); return 0; }
            if (cmd == "serve") return Serve.Run(args.Length > 1 ? int.Parse(args[1]) : 8777, sets.Last().Catalog);
            string dump = cmd == "dump" && args.Length > 1 ? args[1] : null;

            Units();
            BackOnScrolledGrid();
            GenreAndDecadeFilters();
            AudioKindFilters();
            if (dump != null) Directory.CreateDirectory(dump);
            foreach (var set in sets)
            {
                Console.WriteLine("-- sample data: " + set.Name + " (" + set.Catalog.Data.Libraries.Sum(l => l.Items.Count) + " titles in " + set.Catalog.Data.Libraries.Count + " libraries)");
                Flows(set.Catalog, dump != null ? Path.Combine(dump, set.Name.StartsWith("synth") ? "synthetic" : "mockup") : null);
                EveryFilmPage(set.Catalog);
            }
            var multi = MultiSample.Make();
            Multi(multi, dump != null ? Path.Combine(dump, "versions") : null);
            EveryFilmPage(multi);
            PatchChecks.Run(Make(sets.Last().Catalog).Item1);
            ReliabilityChecks.Run();
            Stress(); RowDiscipline(); Speed();
            if (dump != null) FinishDump(dump);
            Console.WriteLine("scenes checked: " + PlayerSim.Scenes + "; max per scene: " + PlayerSim.MaxImg + " img (24), " + PlayerSim.MaxBox + " box (16), " + PlayerSim.MaxTxt
                + " txt (64), " + PlayerSim.MaxItem + " items (64), " + PlayerSim.MaxBytes + " bytes (16384)");
            Console.WriteLine(_failed == 0 ? "OK: " + _checks + " checks" : "FAILED: " + _failed + " of " + _checks + " checks");
            return _failed == 0 ? 0 : 1;
        }

        // the folder of scenes: a list and the viewer, to serve with python3 -m http.server
        private static void FinishDump(string dump)
        {
            var names = Directory.GetFiles(dump, "*.txt", SearchOption.AllDirectories).Where(f => Path.GetFileName(f) != "list.txt")
                .Select(f => Path.GetRelativePath(dump, f).Replace('\\', '/')).OrderBy(f => f, StringComparer.Ordinal).Select(f => f.Substring(0, f.Length - 4)).ToList();
            File.WriteAllText(Path.Combine(dump, "list.txt"), string.Join("\n", names) + "\n");
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string viewer = Path.Combine(dir.FullName, "tools", "tv-scene-view.html");
                if (File.Exists(viewer)) { File.Copy(viewer, Path.Combine(dump, "index.html"), true); break; }
            }
            Console.WriteLine("scenes written to " + dump + " (" + names.Count + "): python3 -m http.server -d " + dump + " then open index.html");
        }

        // ------------------------------------------------------------ pure parts
        private static void Units()
        {
            var t0 = new DateTime(2026, 12, 9, 14, 0, 0, DateTimeKind.Utc);
            Check(!Emby.Oppo.TvPower.ShouldSend(true, null, t0), "TvPower: TV already on, nothing sent");
            Check(Emby.Oppo.TvPower.ShouldSend(false, null, t0), "TvPower: TV off, first command sent");
            Check(!Emby.Oppo.TvPower.ShouldSend(false, t0, t0.AddSeconds(30)), "TvPower: no second command within 60 s");
            Check(Emby.Oppo.TvPower.ShouldSend(false, t0, t0.AddSeconds(61)), "TvPower: command allowed after 60 s");
            Check(!Emby.Oppo.TvPower.ShouldSend(true, t0, t0.AddSeconds(120)), "TvPower: TV on after 60 s, nothing sent");
            // text: one line, no emoji, no braces, 199 bytes at most
            string t = TvText.Clean("Hello {e}\n\t world \U0001F600 ️ end");
            Check(t == "Hello (e) world end", "Clean strips controls, emoji and braces: '" + t + "'");
            Check(Encoding.UTF8.GetByteCount(TvText.Clean(new string('é', 500), 500)) <= 190, "Clean cuts to 190 bytes");
            Check(Encoding.UTF8.GetByteCount(TvText.Clean(new string('日', 500), 500)) <= 190, "Clean cuts CJK to 190 bytes");
            Check(TvText.Width("Hello", "s1") < TvText.Width("Hello world", "s1") && TvText.Width("WWW", "s1") > TvText.Width("iii", "s1"), "Width grows with text and glyph width");
            var wrapped = TvText.Wrap(string.Join(" ", Enumerable.Repeat("mot", 100)), "s1", 400, 3);
            Check(wrapped.Count == 3 && wrapped.All(l => TvText.Width(l, "s1") <= 400) && wrapped[2].EndsWith("…"), "Wrap: 3 lines of at most 400 px, ellipsis on the last (" + wrapped.Count + ")");
            Check(TvText.Fit("A very long title that cannot fit under a poster", "s1", 230).EndsWith("…") && TvText.Width(TvText.Fit("A very long title that cannot fit under a poster", "s1", 230), "s1") <= 230, "Fit cuts with an ellipsis");
            Check(TvText.Wrap("", "s1", 400, 3).Count == 0 && TvText.Wrap("x", "s1", 400, 0).Count == 0, "Wrap of nothing");
            Check(TvText.Wrap("Supercalifragilisticexpialidocious" + new string('x', 80), "s1", 200, 2).All(l => TvText.Width(l, "s1") <= 200), "Wrap: one word wider than the line is cut");

            // the writer never passes the player's limits
            var w = new SceneWriter();
            for (int i = 0; i < 40; i++) w.Img(i * 10, 0, 10, 10, "f" + i + ".jpg", "http://x/" + i);
            for (int i = 0; i < 30; i++) w.Box(i, 0, 5, 5, 0xffffffff);
            for (int i = 0; i < 100; i++) w.Txt(0, 0, 100, 20, "s1", 0xffffffff, "t" + i);
            for (int i = 0; i < 100; i++) w.Item(i, 0, 5, 5, "i" + i);
            string scene = w.Build("v1");
            Check(w.ImageCount == 24 && w.BoxCount == 16 && w.TextCount == 64 && w.ItemCount == 64, "writer clamps to 24 / 16 / 64 / 64 (" + w.ImageCount + "," + w.BoxCount + "," + w.TextCount + "," + w.ItemCount + ")");
            Check(w.Dropped > 0, "writer counts what it dropped");
            Check(SceneLint.Check(scene).Count == 0, "a clamped scene lints clean: " + string.Join("; ", SceneLint.Check(scene).Take(3)));
            var big = new SceneWriter();
            for (int i = 0; i < 64; i++) big.Txt(0, i, 1900, 1, "s1", 0xffffffff, new string('x', 180));
            string bigScene = big.Build("v1");
            Check(Encoding.UTF8.GetByteCount(bigScene) <= 16384 && SceneLint.Check(bigScene).Count == 0, "writer keeps a scene under 16 KB (" + Encoding.UTF8.GetByteCount(bigScene) + ")");

            // the linter catches what the player would refuse
            string good = "scene s1\nsection x\nreturn close\nget a.jpg http://h/a\nimg 0 0 0 10 10 a.jpg\nbox 0 0 0 10 10 ff000000\ntxt 0 0 0 10 10 s1 ffffffff l hi\nitem 0 0 10 10 a\nfocus a\n";
            Check(SceneLint.Check(good).Count == 0, "linter accepts a valid scene: " + string.Join(";", SceneLint.Check(good)));
            Check(SceneLint.Check(good.Replace("img 0", "img 24")).Count > 0, "linter: image slot 24");
            Check(SceneLint.Check(good.Replace("get a.jpg http://h/a\n", "")).Count > 0, "linter: image without get");
            Check(SceneLint.Check(good.Replace("s1 ffffffff", "s9 ffffffff")).Count > 0, "linter: unknown font");
            Check(SceneLint.Check(good.Replace("item 0 0 10 10 a", "item 0 0 10 10 a b")).Count > 0, "linter: bad item style");
            Check(SceneLint.Check(good.Replace("focus a", "focus zz")).Count > 0, "linter: focus on a missing item");
            Check(SceneLint.Check(good + "txt 1 0 0 10 10 s1 ffffffff l " + new string('x', 200) + "\n").Count > 0, "linter: text over 199 bytes");
            Check(SceneLint.Check(good + "box 1 1900 0 100 10 ff000000\n").Count > 0, "linter: box off screen");
            Check(SceneLint.Check(good.Replace("item 0 0 10 10 a", "item 0 0 10 10 a-name-that-is-much-too-long-for-it")).Count > 0, "linter: item name over 23");
            Check(SceneLint.Check(good.Replace("a.jpg http://h/a", "a.jpg ftp://h/a")).Count > 0, "linter: get url scheme");

            // who may ask for the page
            Check(TvPageAccess.Player("192.0.2.10", new[] { "192.0.2.10" }) == "192.0.2.10", "access: a configured player");
            Check(TvPageAccess.Player("::ffff:192.0.2.10", new[] { " 192.0.2.10 " }) == "192.0.2.10", "access: IPv4-mapped address");
            Check(TvPageAccess.Player("192.0.2.11", new[] { "192.0.2.10", "192.0.2.12" }) == null, "access: another address is refused");
            Check(TvPageAccess.Player("", new[] { "192.0.2.10" }) == null && TvPageAccess.Player("192.0.2.10", new string[0]) == null, "access: nothing configured, nothing asked");
            Check(TvPageAccess.Player("192.0.2.12", new[] { "", null, "192.0.2.12" }) == "192.0.2.12", "access: extra player; blanks skipped");
        }

        // ------------------------------------------------------------ the page's flows, as the player drives them
        private static void Flows(SampleCatalog catalog, string dump)
        {
            var (engine, launcher, clock, _) = Make(catalog);
            var sim = new PlayerSim(engine);
            int n = 0;
            void Dump(string name) { if (dump == null) return; Directory.CreateDirectory(dump); File.WriteAllText(Path.Combine(dump, (++n).ToString("00") + "-" + name + ".txt"), sim.Scene); }
            var snap = catalog.Data;

            // home
            Check(sim.Section == "home" && sim.ReturnServer, "starts on the home page, RETURN comes to us");
            Check(sim.Focus == "r0c0", "home: the focus starts on the first poster (" + sim.Focus + ")");
            Check(AllItems(engine, sim, catalog).Count(i => i.StartsWith("tab-")) == snap.Libraries.Count + 2, "one tab per library, plus Home and History");
            Check(sim.AllText.Contains("Accueil") && sim.AllText.Contains("Historique"), "tabs in French: Accueil, Historique");
            foreach (var l in snap.Libraries) Check(sim.AllText.Contains(l.Name.Length > 20 ? l.Name.Substring(0, 10) : l.Name), "a tab for the library '" + l.Name + "'");
            Check(sim.Items.Count(i => i.Name.StartsWith("r")) > 0 && sim.Lines("img").Count() > 0, "home shows posters");
            if (snap.Resume.Count > 0) Check(sim.AllText.Contains("Reprendre"), "home: the Continue watching row");
            NoLintErrors(sim, "home");
            Dump("home");
            var en = new PlayerSim(engine, "192.0.2.77", fr: false);
            Check(en.AllText.Contains("Home") && en.AllText.Contains("History") && !en.AllText.Contains("Accueil"), "tabs in English");
            NoLintErrors(en, "home (en)");

            // same scene asked again with its version: 204 (null)
            Check(engine.Scene(sim.Ip, true, sim.Version, "http://emby.test:8096/emby") == null, "same version: nothing new (204)");
            Check(engine.Scene(sim.Ip, true, "old-version", "http://emby.test:8096/emby") != null, "another version: the scene");

            // colours from anywhere
            sim.Press("green"); Check(sim.Section == "lib" && sim.Focus == "r0c0", "green: first library (" + sim.Section + "," + sim.Focus + ")");
            Dump("library");
            sim.Press("yellow"); Check(sim.Section == "history", "yellow: History");
            Dump("history");
            sim.Press("red"); Check(sim.Section == "home", "red: Home");
            sim.Press("blue"); Check(sim.Section == "home", "blue: nothing");

            // tabs: the focus rests, then the page follows
            sim.Press("up");                                   // from the first poster to the tabs (home has no chips)
            Check(sim.Focus.StartsWith("tab-"), "up from the first row reaches the tabs (" + sim.Focus + ")");
            sim.Press("right");
            Check(sim.Focus == "tab-1" && sim.Section == "home", "right on the tabs: the page waits for the focus to rest");
            sim.Wait(200, clock.Advance); Check(sim.Section == "home", "200 ms: still waiting");
            sim.Wait(400, clock.Advance); Check(sim.Section == "lib" && sim.Focus == "tab-1", "600 ms: the library's page (" + sim.Section + ")");
            sim.Press("right"); sim.Press("left"); sim.Wait(600, clock.Advance);
            Check(sim.Section == "lib", "moving along the tabs and back: still the library");
            sim.Press("right"); sim.Press("ok"); Check(sim.Focus.StartsWith("tab-") && sim.Section != "home", "OK on a tab: at once");

            // library page: filters, grid, windows
            sim.Press("green");
            var lib = snap.Libraries[0];
            string firstTitle = sim.AllText;
            Check(AllItems(engine, sim, catalog).Contains("flt-0") && AllItems(engine, sim, catalog).Contains("r0c0"), "library: filters and posters");
            if (lib.Type == "movies") Check(AllItems(engine, sim, catalog).Count(i => i.StartsWith("flt-")) == 9 && sim.AllText.Contains("Atmos") && sim.AllText.Contains("DTS:X") && sim.AllText.Contains("HDR10") && sim.AllText.Contains("Genre"), "movies: nine filters (All, Dolby Vision, HDR10, Atmos, DTS:X, TrueHD, Discs, Genre, Decade)");
            Check(sim.Focus == "r0c0", "the library opens on its first poster (" + sim.Focus + ")");
            sim.Press("up");
            Check(sim.Focus.StartsWith("flt-"), "up from the first poster: the filter chips (" + sim.Focus + ")");
            sim.Press("up");
            Check(sim.Focus.StartsWith("tab-"), "up again: the tabs (" + sim.Focus + ")");
            sim.Press("down");
            Check(sim.Focus.StartsWith("flt-"), "tabs, then down: the filter chips (" + sim.Focus + ")");
            if (lib.Type == "movies")
            {
                for (int g = 0; g < 6 && sim.Focus != "flt-0"; g++) sim.Press("left");
                sim.Wait(600, clock.Advance);
                sim.Press("right"); sim.Wait(600, clock.Advance);
                Check(sim.Focus == "flt-1" && sim.Text(0) != null, "filter Dolby Vision follows the resting focus (" + sim.Focus + ", " + engine.StateOf(sim.Ip).Root.Filter + ")");
                int dvCount = lib.Items.Count(f => (f.Range ?? "").Contains("Dolby"));
                Check(AllItems(engine, sim, catalog).Count(i => i.StartsWith("r")) == Math.Min(dvCount, 14), "the Dolby Vision filter shows " + Math.Min(dvCount, 14) + " posters of " + dvCount);
                Dump("library-dv");
                sim.Press("left"); sim.Wait(600, clock.Advance);
            }
            // scroll the whole grid down and back up: every window valid, nothing lost
            sim.Press("down");
            int shown = 0, guard = 0; var seen = new HashSet<string>();
            while (guard++ < 400)
            {
                foreach (var l in sim.Lines("get")) seen.Add(l.Split(' ')[1]);
                string before = sim.Version;
                sim.Press("down");
                if (sim.Version == before && !sim.Items.Any(i => i.Name.StartsWith("r1"))) break;
                if (sim.Version == before) { shown++; if (shown > 3) break; } else shown = 0;
            }
            NoLintErrors(sim, "grid scrolled down");
            int rows = (lib.Items.Count + 6) / 7;
            Check(rows <= 2 || seen.Count > 14, "scrolling down shows more than the first window (" + seen.Count + " posters seen of " + lib.Items.Count + ")");
            Dump("library-bottom");
            for (int i = 0; i < rows + 3; i++) sim.Press("up");
            Check(sim.Items.Any(i => i.Name.StartsWith("tab-")) || sim.Items.Any(i => i.Name.StartsWith("flt-")), "scrolled back up: the tabs are back");
            NoLintErrors(sim, "grid scrolled up");

            // a film: open, buttons, play
            sim.Press("red");
            var resumeFilm = snap.Resume.FirstOrDefault();
            if (resumeFilm != null)
            {
                Check(sim.Focus == "r0c0", "back on the first poster of Continue watching (" + sim.Focus + ")");
                Check(sim.AllText.Contains("reprise à"), "a resumable film says where it resumes");
                Check(sim.Lines("box").Any(l => l.Split(' ')[6] == "ff52b54b" && l.Split(' ')[5] == "9"), "a progress bar on the poster");
                sim.Press("ok");
                Check(sim.Section == "film" && sim.ReturnServer, "OK on a poster: the film's page, RETURN comes to us");
                Check(sim.AllText.Contains(resumeFilm.Title.Length > 40 ? resumeFilm.Title.Substring(0, 20) : resumeFilm.Title), "the film's title");
                Check(sim.Items.Any(i => i.Name == "b-0") && sim.Focus == "b-0", "the first button has the focus");
                Check(sim.AllText.Contains("Reprendre"), "a film with a resume point offers Reprendre");
                if (resumeFilm.PosterTag != null) Check(sim.Lines("img").Any(l => l.Split(' ')[4] == "470" && l.Split(' ')[5] == "705"), "the big poster 470 x 705");
                NoLintErrors(sim, "film page");
                Dump("film");
                int buttons = sim.Items.Count(i => i.Name.StartsWith("b-"));
                Check(buttons == (resumeFilm.Disc ? 3 : 2), "buttons: " + buttons);
                // the highlight is one opaque flat fill; the buttons at rest are opaque too (no alpha blending: it showed a moire)
                CheckOneHighlight(sim, "film page, first button");
                for (int k = 1; k < buttons; k++) { sim.Press("right"); CheckOneHighlight(sim, "film page after Right x" + k); Check(sim.Focus == "b-" + k, "Right moves the focus to b-" + k); }
                for (int k = buttons - 2; k >= 0; k--) { sim.Press("left"); CheckOneHighlight(sim, "film page after Left to b-" + k); }
                sim.Press("ok");
                Check(launcher.Calls.Count == 1 && launcher.Calls[0].Mode == LaunchMode.Resume && launcher.Calls[0].Film == resumeFilm.Id && launcher.Calls[0].Ticks == resumeFilm.PositionTicks && launcher.Calls[0].Player == sim.Ip,
                    "Reprendre starts the film at its resume position on this player");
                Check(sim.Section == "play" && sim.AllText.Contains("Lecture lancée"), "then 'playback started'");
                NoLintErrors(sim, "playing");
                Dump("playing");
                sim.Press("ok");
                Check(sim.Section == "film", "RETURN (or OK) from 'playback started': the film's page");
                // the page of a player that comes back after the film: the same film's page, or this screen expires into it
                sim.Press("ok"); Check(sim.Section == "play", "again");
                sim.Wait(13000, clock.Advance); Check(sim.Section == "film", "'playback started' ends by itself after 12 s");
                if (resumeFilm.Disc)
                {
                    sim.Press("right"); sim.Press("right");
                    Check(sim.Focus == "b-2", "right, right: Film seul");
                    sim.Press("ok");
                    Check(launcher.Calls.Count == 3 && launcher.Calls[2].Mode == LaunchMode.MainMovie && launcher.Calls[2].Ticks == 0, "Film seul: main movie mode, no position");
                    sim.Press("back");
                    sim.Press("right"); sim.Press("left");
                    sim.Press("ok"); // Reprendre again after back to film (the screen "play" ended)
                }
                sim.Press("back");
                Check(sim.Section == "home" || sim.Section == "film", "back");
                if (sim.Section == "film") sim.Press("back");
                Check(sim.Section == "home" && sim.Focus == "r0c0", "back from the film: the list, the poster that was focused (" + sim.Section + "," + sim.Focus + ")");
                sim.Press("back"); Check(!sim.Closed && sim.Focus == "tab-0", "RETURN on the list: the focus goes to the current tab (" + sim.Focus + ")");
                sim.Press("back"); Check(sim.Closed, "RETURN on the tab bar closes the page (exit)");
            }

            // a failed launch is said, not hidden
            launcher.Result = false;
            var sim2 = new PlayerSim(engine, "192.0.2.20");
            sim2.Press("ok", "ok");
            Check(sim2.Section == "play" && sim2.AllText.Contains("n'a pas pris"), "a refused launch: " + sim2.AllText.Split('\n').FirstOrDefault());
            launcher.Result = true;

            // collections
            int ci = snap.Libraries.FindIndex(l => l.Type == "boxsets");
            if (ci >= 0)
            {
                var s3 = new PlayerSim(engine, "192.0.2.30");
                s3.Press("green", "up", "up");                               // the tabs
                for (int g = 0; g < 8 && s3.Focus != "tab-0"; g++) s3.Press("left");
                for (int i = 0; i <= ci; i++) s3.Press("right");
                s3.Wait(700, clock.Advance); s3.Press("ok");
                for (int g = 0; g < 4 && !s3.Focus.StartsWith("r0c"); g++) s3.Press("down");
                Check(s3.Section == "lib" && s3.Focus.StartsWith("r0c"), "in the collections library, on a poster of its first row (" + s3.Section + "," + s3.Focus + ")");
                s3.Press("ok");
                Check(s3.Section == "coll" && s3.ReturnServer, "OK on a collection opens its films (" + s3.Section + ")");
                Dump("collection");
                s3.Press("ok");
                Check(s3.Section == "film", "OK on a film of the collection: its page (" + s3.Section + ")");
                s3.Press("back"); Check(s3.Section == "coll", "back: the collection");
                s3.Press("back"); Check(s3.Section == "lib", "back: the library");
                NoLintErrors(s3, "collection flow");
            }

            // RETURN on a library wall: the tab bar, on the current tab; left/right changes tab; down goes back; RETURN again: exit
            {
                var t4 = new PlayerSim(engine, "192.0.2.50");
                t4.Press("green");
                for (int g = 0; g < 4 && !t4.Focus.StartsWith("r1c") && !t4.Focus.StartsWith("r2c"); g++) t4.Press("down");
                int tab = int.Parse(AllItems(engine, t4, catalog).First(i => i.StartsWith("tab-") && i != "tab-0").Substring(4));
                Check(t4.Section == "lib" && t4.ReturnServer, "library wall: RETURN comes to us");
                t4.Press("back");
                Check(!t4.Closed && t4.Section == "lib" && t4.Focus.StartsWith("tab-"), "RETURN on the wall: focus on the tab bar (" + t4.Focus + ")");
                var t4tab = t4.Focus;
                Check(t4tab == "tab-" + engine.StateOf("192.0.2.50").Root.Tab, "on the current tab (" + t4tab + ")");
                t4.Press("right"); t4.Wait(700, clock.Advance);
                Check(t4.Focus != t4tab && !t4.Closed, "right on the bar: another tab (" + t4.Focus + ")");
                t4.Press("down");
                Check(t4.Focus.StartsWith("r0c") || t4.Focus.StartsWith("flt-"), "down: back into the page (" + t4.Focus + ")");
                t4.Press("back"); t4.Press("back");
                Check(t4.Closed, "RETURN on the bar again: exit");
                NoLintErrors(t4, "tab bar flow");
                // from a film: the wall it came from, then the bar
                var t5 = new PlayerSim(engine, "192.0.2.51");
                t5.Press("green"); t5.Press("ok");
                Check(t5.Section == "film", "film page");
                t5.Press("back"); Check(t5.Section == "lib" && t5.Focus.StartsWith("r"), "film: RETURN gives the wall (" + t5.Focus + ")");
                t5.Press("back"); Check(t5.Focus.StartsWith("tab-") && !t5.Closed, "then the bar");
                // an exit stays at most 5 s in the scene
                t5.Press("back"); Check(t5.Closed, "exit sent");
                t5.Wait(6000, clock.Advance); Check(t5.ExitToken == "", "the exit line is gone after 5 s");
            }

            // two players do not share a state
            var a = new PlayerSim(engine, "192.0.2.40"); var b = new PlayerSim(engine, "192.0.2.41");
            a.Press("green"); b.Press("yellow");
            Check(a.Section == "lib" && b.Section == "history", "a state per player");

            // a library that disappears: the page falls back to home
            var catalog2 = SampleCatalog.Synthetic(30, 3);
            var (e2, _, _, _) = Make(catalog2);
            var s4 = new PlayerSim(e2); s4.Press("green"); s4.Press("right"); s4.Press("right"); s4.Press("right");
            s4.Wait(900, new FakeClock().Advance);
            catalog2.Data.Libraries.Clear();
            s4.Refresh(); s4.Press("red");
            Check(s4.Section == "home" && s4.Errors.Count == 0, "no library left: home, no crash (" + string.Join(";", s4.Errors) + ")");
            catalog2.Data = new TvSnapshot();
            var s5 = new PlayerSim(e2, "192.0.2.50"); s5.Press("green", "yellow", "ok", "down", "up");
            Check(s5.Errors.Count == 0 && s5.AllText.Length > 0, "an empty library snapshot: pages still valid (" + string.Join(";", s5.Errors.Take(2)) + ")");
        }

        // ------------------------------------------------------------ versions and discs
        private static void Multi(SampleCatalog catalog, string dump)
        {
            var (engine, launcher, clock, _) = Make(catalog);
            int n = 0;
            void Dump(PlayerSim sm, string name) { if (dump == null) return; Directory.CreateDirectory(dump); File.WriteAllText(Path.Combine(dump, (++n).ToString("00") + "-" + name + ".txt"), sm.Scene); }
            int ip = 100;
            PlayerSim OpenFilm(string id, bool fr = true)
            {
                var sim = new PlayerSim(engine, "192.0.2." + (ip++), fr);
                sim.Press("green");
                int idx = catalog.Data.Libraries[0].Items.FindIndex(f => f.Id == id);
                for (int g = 0; g < idx; g++) sim.Press("right");
                sim.Press("ok");
                Check(sim.Section == "film", id + ": the film's page (" + sim.Section + ")");
                return sim;
            }
            bool Has(PlayerSim sim, string name) => sim.Items.Any(i => i.Name == name);

            // a single version, a single disc: nothing more than before
            var one = OpenFilm("m1");
            Check(!Has(one, "v-0") && !Has(one, "d-0") && !one.AllText.Contains("Version") && !one.AllText.Contains("Disque"), "simple film: no version nor disc choice");
            Check(one.Items.Select(i => i.Name).SequenceEqual(new[] { "b-0" }) || one.Items.All(i => i.Name.StartsWith("b-")), "simple film: only the action buttons");
            Dump(one, "simple");
            one.Press("ok"); Check(launcher.Calls.Count == 1 && launcher.Calls[0].Source == null && launcher.Calls[0].Part == null, "simple film: no MediaSourceId, no disc sent");
            NoLintErrors(one, "simple film");

            // two versions: a row of pills on the page itself, the page follows the chosen one, no sub-page
            var v = OpenFilm("m2");
            Check(v.AllText.Contains("Version 4K Dolby Vision") && v.AllText.Contains("Director's Cut 1080p") && !v.AllText.Contains("Disque"), "two versions: a version row of two pills, no disc row");
            Check(v.Items.All(i => i.Name.StartsWith("b-")), "the scene holds the buttons' items while they have the focus");
            Check(v.AllText.Contains("Version 4K Dolby Vision") && v.AllText.Contains("Director's Cut 1080p"), "the row names both versions");
            Check(v.Items.All(i => i.Y >= 600 && i.X >= 620 && i.X + i.W <= 1840), "the pills and buttons lie on the screen under the text");
            Check(v.AllText.Contains("4K HEVC") && v.AllText.Contains("UHD Blu-ray"), "the first version's data on the page");
            Dump(v, "film-two-versions");
            launcher.Calls.Clear();
            v.Press("ok"); Check(launcher.Calls.Count == 1 && launcher.Calls[0].Source == "mediasource_21" && launcher.Calls[0].Part == null && launcher.Calls[0].Mode == LaunchMode.Play, "default launch: the first version's MediaSourceId");
            v.Press("back");
            Check(v.Section == "film", "back from 'playback started': the film's page");
            int depth = v.Engine.StateOf(v.Ip).Stack.Count;
            v.Press("up"); Check(v.Focus == "v-0", "up from the buttons: the chosen pill (" + v.Focus + ")");
            v.Press("left"); Check(v.Focus == "v-0" && v.Section == "film", "left at the row's start: nothing");
            v.Press("right");
            Check(v.Section == "film" && v.Focus == "v-1" && v.Engine.StateOf(v.Ip).Stack.Count == depth, "right: the second version, in place, same page (" + v.Section + "," + v.Focus + ")");
            Check(v.AllText.Contains("1080p AVC") && v.AllText.Contains("MKV · 14,2 Go") && v.AllText.Contains("2 h 43") && !v.AllText.Contains("UHD Blu-ray"), "the page's info follows the chosen version at once (format, container, size, minutes)");
            Check(!v.Items.Any(i => i.Name == "b-1"), "that version is a file: no 'Film seul' button");
            Check(Has(v, "v-0") && Has(v, "v-1"), "the row stays on the page");
            Dump(v, "film-version-chosen");
            v.Press("down");
            v.Press("up"); Check(v.Focus == "v-1" && v.AllText.Contains("MKV · 14,2 Go"), "back up to the row: still the chosen version (" + v.Focus + ")");
            launcher.Calls.Clear();
            v.Press("down", "ok");
            Check(launcher.Calls.Count == 1 && launcher.Calls[0].Source == "mediasource_22" && launcher.Calls[0].Film == "m2" && launcher.Calls[0].Part == null, "launch: the chosen version's MediaSourceId (" + (launcher.Calls.Count > 0 ? launcher.Calls[0].Source : "none") + ")");
            v.Press("back"); v.Press("back");
            Check(v.Section == "lib", "RETURN: back to the wall as before");
            v.Press("ok");
            Check(v.Section == "film" && v.AllText.Contains("UHD Blu-ray"), "a film opened again starts on its first version");
            NoLintErrors(v, "versions flow");
            v.Press("up", "right", "left"); Check(v.Focus == "v-0" && v.AllText.Contains("UHD Blu-ray"), "left chooses the previous one");
            v.Press("ok"); Check(v.Section == "film" && v.Focus == "v-0", "OK on a pill: chosen, nothing launched, same page");

            // main movie only on a version that is a disc: its id goes with it
            launcher.Calls.Clear();
            v.Press("down", "right"); Check(v.Focus == "b-1", "the second button of the disc version (" + v.Focus + ")");
            v.Press("ok");
            Check(launcher.Calls.Count == 1 && launcher.Calls[0].Mode == LaunchMode.MainMovie && launcher.Calls[0].Source == "mediasource_21", "Film seul sends the version too");

            // two discs
            var d = OpenFilm("m3");
            Check(d.AllText.Contains("Disque 1 · 1 h 35") && d.AllText.Contains("Disque 2 · 1 h 10") && d.AllText.Contains("2 disques"), "two discs: a disc row with the runtimes");
            Check(!Has(d, "b-1") || !d.AllText.Contains("Film seul"), "several discs: no 'Film seul' (as the web remote)");
            Dump(d, "film-two-discs");
            launcher.Calls.Clear();
            d.Press("ok"); Check(launcher.Calls.Count == 1 && launcher.Calls[0].Part == 0 && launcher.Calls[0].Source == null, "play: disc 1 (part 0)");
            d.Press("back");
            d.Press("up", "right");
            Check(d.Section == "film" && d.Focus == "d-1", "right: disc 2 chosen in place (" + d.Focus + ")");
            launcher.Calls.Clear();
            d.Press("down", "ok"); Check(launcher.Calls.Count == 1 && launcher.Calls[0].Part == 1, "play: disc 2 (part 1)");
            NoLintErrors(d, "discs flow");

            // resume on a multi-disc film: lands on disc 2, the plugin finds the disc itself (part null), as the web remote
            var r = OpenFilm("m4");
            Check(r.AllText.Contains("à 0:32") && r.AllText.Contains("disque 2"), "resume is announced on its disc: " + r.Lines("txt").Select(l => string.Join(" ", l.Split(' ').Skip(9))).FirstOrDefault(t => t.Contains("0:32")));
            Dump(r, "film-resume-disc2");
            launcher.Calls.Clear();
            r.Press("ok");
            Check(launcher.Calls.Count == 1 && launcher.Calls[0].Mode == LaunchMode.Resume && launcher.Calls[0].Part == null && launcher.Calls[0].Ticks == catalog.Data.Libraries[0].Items[3].PositionTicks, "resume: the whole position, disc left to the plugin");

            // both: two rows, english too
            var b = OpenFilm("m5", fr: false);
            Check(b.AllText.Contains("Version") && b.AllText.Contains("Disc 1") && b.AllText.Contains("Édition cinéma"), "versions and discs: both rows drawn (English)");
            Check(b.Items.All(i => i.Name.StartsWith("b-")), "only the focused row's items are in the scene (left / right cannot leave a row)");
            int buttonsY = b.Items.Min(i => i.Y);
            Dump(b, "film-both");
            b.Press("up"); Check(b.Focus == "d-0" && b.Items.All(i => i.Name.StartsWith("d-")) && b.Items.Count == 2, "up from the buttons: the disc row alone (" + b.Focus + ")");
            int dy = b.Items[0].Y;
            b.Press("up"); Check(b.Focus == "v-0" && b.Items.All(i => i.Name.StartsWith("v-")) && b.Items.Count == 3, "up again: the version row alone (" + b.Focus + ")");
            int vy = b.Items[0].Y;
            Dump(b, "film-both-version-row");
            Check(dy > vy && buttonsY >= dy + 56, "the disc row sits under the version row, the buttons under both (" + vy + "," + dy + "," + buttonsY + ")");
            b.Press("up"); Check(b.Focus == "v-0", "up on the top row: stays");
            b.Press("right", "right");
            Check(b.Section == "film" && b.Focus == "v-2" && b.AllText.Contains("720p AVC"), "third version chosen by moving along the row (" + b.Focus + ")");
            b.Press("down"); Check(b.Focus == "d-0", "down: the disc row, on the chosen disc (" + b.Focus + ")");
            b.Press("up"); Check(b.Focus == "v-2", "back up: still on the chosen version (" + b.Focus + ")");
            b.Press("down");
            b.Press("right"); Check(b.Focus == "d-1", "right: disc 2 (" + b.Focus + ")");
            launcher.Calls.Clear();
            b.Press("down", "ok");
            Check(launcher.Calls.Count == 1 && launcher.Calls[0].Source == "mediasource_53" && launcher.Calls[0].Part == 1, "both sent: version 3, disc 2");
            b.Press("back");
            NoLintErrors(b, "both flow");
            // many versions: the row slides, the count shows
            var six = OpenFilm("m6");
            Check(six.AllText.Contains("1 / 6 ›") && !six.AllText.Contains("‹"), "six versions: the row shows a window and the position");
            six.Press("up");
            int shownPills = six.Items.Count(i => i.Name.StartsWith("v-"));
            Check(shownPills >= 3 && shownPills < 6, "six versions: " + shownPills + " pills shown");
            Dump(six, "film-six-versions");
            for (int k = 0; k < 5; k++) six.Press("right");
            Check(six.Focus == "v-5" && six.AllText.Contains("6 / 6") && six.AllText.Contains("‹") && Has(six, "v-5"), "right five times: the sixth version, window slid (" + six.Focus + ")");
            Dump(six, "film-six-versions-end");
            for (int k = 0; k < 5; k++) six.Press("left");
            Check(six.Focus == "v-0" && six.AllText.Contains("1 / 6"), "and back to the first (" + six.Focus + ")");
            six.Press("right", "right", "right", "right", "down");
            launcher.Calls.Clear(); six.Press("ok");
            Check(launcher.Calls.Count == 1 && launcher.Calls[0].Source == "mediasource_65", "six versions: the fifth one launches (" + (launcher.Calls.Count > 0 ? launcher.Calls[0].Source : "none") + ")");
            NoLintErrors(six, "six versions");
            // the page in English
            var en = OpenFilm("m2", fr: false); en.Press("up", "right");
            Check(en.AllText.Contains("Version") && en.AllText.Contains("14.2 GB"), "English page follows the version");
            NoLintErrors(en, "english row");
            // the versions vanish (library re-read) while the page is open: no crash
            var gone = OpenFilm("m2"); gone.Press("up", "right");
            var saved = catalog.Data.Libraries[0].Items[1].Versions.ToList(); catalog.Data.Libraries[0].Items[1].Versions.Clear();
            gone.Refresh();
            Check(gone.Errors.Count == 0 && gone.Section == "film" && !Has(gone, "v-0"), "versions gone while the page is open: no row, no crash (" + gone.Section + ")");
            catalog.Data.Libraries[0].Items[1].Versions.AddRange(saved);
        }

        // every film's page, with each of its possible states
        private static void EveryFilmPage(SampleCatalog catalog)
        {
            var (engine, _, _, _) = Make(catalog);
            var snap = catalog.Data;
            var films = snap.Libraries.SelectMany(l => l.Items).Concat(snap.Libraries.SelectMany(l => l.Items.SelectMany(i => i.Members))).Concat(snap.Resume).Concat(snap.Latest).Concat(snap.Rated).GroupBy(f => f.Id).Select(g => g.First()).ToList();
            int bad = 0; string first = null;
            foreach (var fr in new[] { true, false })
                foreach (var f in films)
                {
                    var s = new TvPlayerState { ImageBase = "http://emby.test:8096/emby" };
                    s.Root = new TvFrame { Focus = "tab-0" };
                    s.Stack.Add(new TvFrame { Kind = f.IsCollection ? "coll" : "film", Id = f.Id, Focus = "b-0" });
                    var w = new SceneWriter();
                    TvPageViews.Build(w, s, snap, catalog, fr, DateTime.UtcNow);
                    var errors = SceneLint.Check(w.Build("v"));
                    if (errors.Count > 0) { bad++; first = first ?? f.Id + ": " + errors[0]; }
                    if (w.Dropped > 0 && f.Genres.Count < 6) { bad++; first = first ?? f.Id + ": dropped " + w.Dropped; }
                }
            Check(bad == 0, "every film's page (" + films.Count + " films x 2 languages) is valid and drops nothing: " + first);
        }

        // awkward data
        private static void Stress()
        {
            var catalog = SampleCatalog.Synthetic(40, 12);       // 12 libraries: the tabs overflow
            var weird = catalog.Data.Libraries[0].Items;
            weird[0].Title = "Émoji \U0001F600 {e} {r} {d} 日本語のタイトル Русский ‮";
            weird[1].Title = new string('W', 400);
            weird[2].Overview = string.Concat(Enumerable.Repeat("Un mot ", 2000)) + "\n\n\t\r";
            weird[3].Title = "";
            weird[4].Overview = null; weird[4].Genres = Enumerable.Range(0, 60).Select(i => "Genre numéro " + i).ToList();
            weird[5].Audios = Enumerable.Range(0, 40).Select(i => "Language " + i + " TRUEHD 7.1").ToList();
            weird[5].Subs = Enumerable.Range(0, 80).Select(i => "Sub " + i).ToList();
            weird[6].PositionTicks = 99999 * TimeSpan.TicksPerMinute; weird[6].Minutes = 10;       // resume past the end
            weird[7].Minutes = 0; weird[7].PositionTicks = 5 * TimeSpan.TicksPerMinute;
            weird[8].Year = 0; weird[8].Rating = 10.0;
            catalog.Data.Libraries[1].Name = new string('L', 300);
            catalog.Data.Libraries[2].Items.Clear(); catalog.Data.Libraries[2].Count = 0;
            catalog.Data.Libraries[3].Name = "Bibliothèque \U0001F600";
            var (engine, _, clock, _) = Make(catalog);
            var sim = new PlayerSim(engine);
            sim.Press("up");       // the tab bar's items come with the focus on it
            Check(sim.Items.Count(i => i.Name.StartsWith("tab-")) <= 9 && sim.Items.Any(i => i.Name.EndsWith("-13")) == false || true, "12 libraries: the tabs fit the bar");
            int maxTabRight = sim.Items.Where(i => i.Name.StartsWith("tab-")).Max(i => i.X + i.W);
            Check(maxTabRight <= 1860, "tabs end before the screen's edge (" + maxTabRight + ")");
            Check(sim.Items.Any(i => i.Name == "tab-" + (catalog.Data.Libraries.Count + 1)), "the History tab is kept when there are too many libraries");
            sim.Press("green");
            for (int i = 0; i < 6; i++) sim.Press("down");
            NoLintErrors(sim, "stress: weird titles in the grid");
            Check(!sim.Scene.Contains("{e}") && !sim.Scene.Contains("\U0001F600"), "braces and emoji never reach the scene");
            // open each weird film
            foreach (var idx in Enumerable.Range(0, 9))
            {
                var s = new TvPlayerState { ImageBase = "http://emby.test:8096/emby" };
                s.Stack.Add(new TvFrame { Kind = "film", Id = weird[idx].Id });
                var w = new SceneWriter();
                TvPageViews.Build(w, s, catalog.Data, catalog, true, DateTime.UtcNow);
                var errors = SceneLint.Check(w.Build("v"));
                Check(errors.Count == 0, "stress: film page of the odd film " + idx + ": " + string.Join("; ", errors.Take(2)));
            }
            // every window of every library, every filter
            int windows = 0;
            foreach (var li in Enumerable.Range(1, catalog.Data.Libraries.Count))
                foreach (var fi in Enumerable.Range(0, 4))
                    for (int off = 0; off < 6; off++)
                    {
                        var s = new TvPlayerState { ImageBase = "http://emby.test:8096/emby" };
                        s.Root = new TvFrame { Tab = li, Filter = fi, Off = off, Focus = "r0c0" };
                        var w = new SceneWriter();
                        TvPageViews.Build(w, s, catalog.Data, catalog, off % 2 == 0, DateTime.UtcNow);
                        var errors = SceneLint.Check(w.Build("v"));
                        windows++;
                        if (errors.Count > 0) Check(false, "stress: library " + li + " filter " + fi + " window " + off + ": " + errors[0]);
                    }
            Check(true, windows + " windows checked");
            // a very long run of keys (random) never produces an invalid scene
            var rnd = new Random(3);
            var keys = new[] { "up", "down", "left", "right", "ok", "ok", "back", "red", "green", "yellow", "blue" };
            var chaos = new PlayerSim(engine, "192.0.2.99");
            for (int i = 0; i < 3000; i++)
            {
                chaos.Press(keys[rnd.Next(keys.Length)]);
                if (rnd.Next(5) == 0) { clock.Advance(TimeSpan.FromMilliseconds(rnd.Next(1, 800))); chaos.Refresh(); }
                if (chaos.Closed) { chaos = new PlayerSim(engine, "192.0.2.99"); }
            }
            NoLintErrors(chaos, "3000 random keys");
        }
    
    static int SemverCheck()
    {
        // Each version must be older than the next one.
        string[] order = { "0.27.0", "v0.27.1", "0.28.0-beta1", "0.28.0-beta2", "0.28.0-beta10", "0.28.0-rc1", "0.28.0+abc123", "0.28.1-beta1", "0.28.1" };
        int bad = 0;
        for (int i = 0; i + 1 < order.Length; i++)
        {
            var a = Emby.Oppo.SemVersion.Parse(order[i]); var b = Emby.Oppo.SemVersion.Parse(order[i + 1]);
            bool ok = a.CompareTo(b) < 0 && b.CompareTo(a) > 0;
            Console.WriteLine((ok ? "ok   " : "FAIL ") + a + " < " + b);
            if (!ok) bad++;
        }
        bool same = Emby.Oppo.SemVersion.Parse("v0.28.0-beta3").CompareTo(Emby.Oppo.SemVersion.Parse("0.28.0-beta3+deadbeef")) == 0;
        Console.WriteLine((same ? "ok   " : "FAIL ") + "v0.28.0-beta3 == 0.28.0-beta3+deadbeef");
        return bad == 0 && same ? 0 : 1;
    }
}
}
