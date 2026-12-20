using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Emby.Oppo.TvPage
{
    internal sealed class TvButton
    {
        public string Label, Sub;
        public LaunchMode Mode;
        public bool Main;
    }

    /// <summary>
    /// The pages' scenes (1920 x 1080): home, a library's grid with its filters, a collection, a film's page, history, and
    /// "playback started". One writer per scene: its slots (24 images, 16 boxes, 64 texts, 64 items) are never passed.
    /// Layout: the grid shows two rows of seven 230 x 345 posters and moves by a row when the focus leaves them.
    /// </summary>
    internal static class TvPageViews
    {
        public const int Columns = 7, VisibleRows = 2, PosterW = 230, PosterH = 345, Pitch = 264, X0 = 56;

        private const uint White = 0xffffffff, Dim = 0xb3ffffff, Faint = 0x80ffffff, Green = 0xff52b54b, ButtonRest = 0xff2b2f36, ButtonFocus = 0xff2f8f3d, Ink = 0xff0c0e12, ChoiceOn = 0xff566070;

        private static string T(bool fr, string en, string frText) => L10n.T(fr, en, frText);

        // ---------------------------------------------------------------- rows

        internal sealed class Row
        {
            public string Heading;
            public List<TvFilm> Items;
            /// <summary>The "continue watching" row: its subtitles say where each film resumes.</summary>
            public bool Resume;
        }

        /// <summary>The filters of a library type: key and label.</summary>
        internal static List<KeyValuePair<string, string>> Filters(string type, bool fr)
        {
            var all = new KeyValuePair<string, string>("all", T(fr, "All", "Tout"));
            var dv = new KeyValuePair<string, string>("dv", "Dolby Vision");
            var disc = new KeyValuePair<string, string>("disc", T(fr, "Discs", "Disques"));
            switch ((type ?? "").ToLowerInvariant())
            {
                case "movies": return new List<KeyValuePair<string, string>> { all, dv, new KeyValuePair<string, string>("hdr10", "HDR10"),
                    new KeyValuePair<string, string>("atmos", "Atmos"), new KeyValuePair<string, string>("dtsx", "DTS:X"), new KeyValuePair<string, string>("truehd", "TrueHD"), disc,
                    new KeyValuePair<string, string>("genre", "Genre"), new KeyValuePair<string, string>("decade", T(fr, "Decade", "Décennie")) };
                case "boxsets": return new List<KeyValuePair<string, string>> { all, dv, new KeyValuePair<string, string>("hdr10", "HDR10"), disc };
                case "musicvideos": return new List<KeyValuePair<string, string>> { all, new KeyValuePair<string, string>("disc", "Blu-ray"), new KeyValuePair<string, string>("files", T(fr, "Files", "Fichiers")) };
                default: return new List<KeyValuePair<string, string>> { all };
            }
        }

        private static readonly Regex Hd = new Regex("TRUEHD|DTS:X|ATMOS", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static bool AudioHas(TvFilm f, string pattern)
        {
            var re = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return re.IsMatch(f.Audio ?? "") || (f.Audios != null && f.Audios.Any(a => re.IsMatch(a ?? "")))
                || (f.AudioTags != null && f.AudioTags.Any(a => re.IsMatch(a ?? "")));
        }

        internal static bool Match(TvFilm f, string key, TvFrame root = null)
        {
            switch (key)
            {
                case "genre": return string.IsNullOrEmpty(root?.Genre) || (f.Genres != null && f.Genres.Any(g => string.Equals((g ?? "").Trim(), root.Genre, StringComparison.OrdinalIgnoreCase)));
                case "decade": return root == null || root.Decade == 0 || (f.Year.HasValue && f.Year.Value / 10 * 10 == root.Decade);
                case "dv": return Regex.IsMatch(f.Range ?? "", "Dolby", RegexOptions.IgnoreCase);
                case "hd": return Hd.IsMatch(f.Audio ?? "") || (f.Audios != null && f.Audios.Any(a => Hd.IsMatch(a ?? "")));
                case "hdr10": return Regex.IsMatch(f.Range ?? "", "HDR", RegexOptions.IgnoreCase) && !Regex.IsMatch(f.Range ?? "", "Dolby", RegexOptions.IgnoreCase);
                case "atmos": return AudioHas(f, "ATMOS");
                case "dtsx": return AudioHas(f, @"DTS[:\- ]?X");
                case "truehd": return AudioHas(f, "TRUEHD");
                case "disc": return f.Disc;
                case "files": return !f.Disc;
                default: return true;
            }
        }

        private static int LastTab(TvSnapshot snap) => snap.Libraries.Count + 1;

        internal static TvLibrary LibraryOfRoot(TvFrame root, TvSnapshot snap) => LibraryOf(root, snap);

        internal const int FPickRows = 7;

        /// <summary>The choices of a genre / decade list: (value, label with the number of films); the first one is "all".</summary>
        internal static List<KeyValuePair<string, string>> FilterOptions(TvLibrary lib, string pick, bool fr)
        {
            var films = lib.Items.Where(f => !f.IsCollection).ToList();
            var res = new List<KeyValuePair<string, string>>();
            string n(int c) => c.ToString("N0", CultureInfo.GetCultureInfo(fr ? "fr-FR" : "en-US"));
            if (pick == "gen")
            {
                var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in films) foreach (var g in (f.Genres ?? new List<string>()).Select(x => (x ?? "").Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
                    counts[g] = counts.TryGetValue(g, out int c0) ? c0 + 1 : 1;
                res.Add(new KeyValuePair<string, string>("", T(fr, "All genres", "Tous les genres") + "  ·  " + n(films.Count)));
                foreach (var kv in counts.OrderByDescending(k => k.Value).ThenBy(k => k.Key, StringComparer.CurrentCultureIgnoreCase))
                    res.Add(new KeyValuePair<string, string>(kv.Key, kv.Key + "  ·  " + n(kv.Value)));
            }
            else
            {
                res.Add(new KeyValuePair<string, string>("0", T(fr, "All decades", "Toutes les décennies") + "  ·  " + n(films.Count)));
                foreach (var g in films.Where(f => f.Year.HasValue).GroupBy(f => f.Year.Value / 10 * 10).OrderByDescending(g => g.Key))
                    res.Add(new KeyValuePair<string, string>(g.Key.ToString(CultureInfo.InvariantCulture), DecadeLabel(g.Key, fr) + "  ·  " + n(g.Count())));
            }
            return res;
        }

        internal static string DecadeLabel(int decade, bool fr) => fr ? "Années " + (decade >= 2000 ? decade.ToString(CultureInfo.InvariantCulture) : (decade % 100).ToString(CultureInfo.InvariantCulture))
                                                                      : decade.ToString(CultureInfo.InvariantCulture) + "s";

        /// <summary>A chip's label: the Genre / Decade chips show their choice once one is made.</summary>
        private static string ChipLabel(KeyValuePair<string, string> chip, TvFrame root, bool fr)
        {
            if (chip.Key == "genre" && !string.IsNullOrEmpty(root.Genre)) return TvText.Fit(root.Genre, "s1", 280);
            if (chip.Key == "decade" && root.Decade != 0) return DecadeLabel(root.Decade, fr);
            return chip.Value;
        }

        /// <summary>The library of a list page's tab, or null (home, history).</summary>
        private static TvLibrary LibraryOf(TvFrame list, TvSnapshot snap) =>
            list.Tab >= 1 && list.Tab <= snap.Libraries.Count ? snap.Libraries[list.Tab - 1] : null;

        private static List<Row> HomeRows(TvSnapshot snap, bool fr)
        {
            var rows = new List<Row>();
            void Add(string h, List<TvFilm> l, bool resume = false) { if (l != null && l.Count > 0) rows.Add(new Row { Heading = h, Items = l.Take(Columns).ToList(), Resume = resume }); }
            Add(T(fr, "Continue watching", "Reprendre"), snap.Resume, true);
            Add(T(fr, "Recently added", "Ajoutés récemment"), snap.Latest);
            Add(T(fr, "Top rated", "Les mieux notés"), snap.Rated);
            return rows;
        }

        private static List<Row> Chunks(IEnumerable<TvFilm> films)
        {
            var rows = new List<Row>();
            var list = films.ToList();
            for (int i = 0; i < list.Count; i += Columns) rows.Add(new Row { Items = list.Skip(i).Take(Columns).ToList() });
            return rows;
        }

        // The page's rows for what is on top (home, a library with its filter, history, a collection).
        private static List<Row> RowsOf(TvPlayerState s, TvSnapshot snap, bool fr)
        {
            var top = s.Top;
            if (top.Kind == "coll")
            {
                var coll = snap.Find(top.Id);
                return Chunks(coll?.Members ?? new List<TvFilm>());
            }
            var root = s.Root;
            if (root.Tab == 0) return HomeRows(snap, fr);
            var lib = LibraryOf(root, snap);
            if (lib == null) return Chunks(snap.History);
            var filters = Filters(lib.Type, fr);
            string key = root.Filter >= 0 && root.Filter < filters.Count ? filters[root.Filter].Key : "all";
            return Chunks(lib.Items.Where(f => Match(f, key, root)));
        }

        internal static int RowCount(TvPlayerState s, TvSnapshot snap) => RowsOf(s, snap, false).Count;
        internal static List<TvFilm> RowItems(TvPlayerState s, TvSnapshot snap, int row)
        {
            var rows = RowsOf(s, snap, false);
            return row >= 0 && row < rows.Count ? rows[row].Items : null;
        }

        internal static bool ParseCard(string item, out int row, out int col)
        {
            row = col = 0;
            var m = Regex.Match(item ?? "", @"^r(\d+)c(\d+)$");
            if (!m.Success) return false;
            row = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            col = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            return true;
        }

        internal static TvFilm CardFilm(TvPlayerState s, TvSnapshot snap, int visibleRow, int col)
        {
            var items = RowItems(s, snap, s.Top.Off + visibleRow);
            return items != null && col >= 0 && col < items.Count ? items[col] : null;
        }

        // ---------------------------------------------------------------- shared bits

        private static string Hm(int minutes) => (minutes / 60).ToString(CultureInfo.InvariantCulture) + " h " + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        private static string HmColon(long ticks)
        {
            long m = ticks / TimeSpan.TicksPerMinute;
            return (m / 60).ToString(CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private static string RangeBadge(TvFilm f)
        {
            string r = f.Range ?? "";
            if (Regex.IsMatch(r, "Dolby", RegexOptions.IgnoreCase)) return "Dolby Vision";
            if (r.IndexOf("10+", StringComparison.Ordinal) >= 0) return "HDR10+";
            if (Regex.IsMatch(r, "HDR", RegexOptions.IgnoreCase)) return "HDR10";
            if (Regex.IsMatch(r, "HLG", RegexOptions.IgnoreCase)) return "HLG";
            return "";
        }

        private static string AudioShort(TvFilm f)
        {
            string a = f.Audio ?? "";
            if (Regex.IsMatch(a, "TRUEHD", RegexOptions.IgnoreCase)) return Regex.IsMatch(a, @"7\.1") ? "TrueHD 7.1" : "TrueHD";
            if (a.IndexOf("DTS:X", StringComparison.OrdinalIgnoreCase) >= 0) return "DTS:X";
            if (Regex.IsMatch(a, "DTS-HD", RegexOptions.IgnoreCase)) return "DTS-HD MA";
            return Regex.Replace(a, "^[^ ]+ ", "");
        }

        private static string Tag6(string tag)
        {
            uint h = 2166136261;
            foreach (char c in tag ?? "") h = (h ^ c) * 16777619;
            return h.ToString("x8", CultureInfo.InvariantCulture).Substring(0, 6);
        }

        private static string FileFor(string prefix, string id, int w, string tag) =>
            SceneWriter.SafeFile(prefix + "-" + id + "-" + w.ToString(CultureInfo.InvariantCulture) + "-" + Tag6(tag) + ".jpg");

        private static void Poster(SceneWriter w, TvPlayerState s, ITvCatalog cat, TvFilm f, int x, int y, int pw, int ph)
        {
            if (f.PosterTag == null) return;
            string url = s.ImageBase + cat.ImageUrl(f.Id, "Primary", f.PosterTag, pw, ph, 0);
            w.Img(x, y, pw, ph, FileFor("p", f.Id, pw, f.PosterTag), url);
        }

        // ---------------------------------------------------------------- the pages

        public static void Build(SceneWriter w, TvPlayerState s, TvSnapshot snap, ITvCatalog cat, bool fr, DateTime now)
        {
            // a library that disappeared: back to the home page
            if (s.Root.Tab > LastTab(snap)) { s.Root = new TvFrame { Focus = "r0c0" }; s.Stack.Clear(); }
            var top = s.Top;
            if (s.PlayingTitle != null) { Playing(w, s, fr); return; }
            if (top.Kind == "film")
            {
                var film = snap.Find(top.Id);
                if (film == null) { s.Stack.RemoveAt(s.Stack.Count - 1); Build(w, s, snap, cat, fr, now); return; }
                FilmPage(w, s, film, cat, fr);
                return;
            }
            if (top.Kind == "fpick")
            {
                var libp = LibraryOf(s.Root, snap);
                if (libp == null) { s.Stack.RemoveAt(s.Stack.Count - 1); Build(w, s, snap, cat, fr, now); return; }
                FilterPickPage(w, s, libp, fr);
                return;
            }
            if (top.Kind == "coll" && snap.Find(top.Id) == null) { s.Stack.RemoveAt(s.Stack.Count - 1); Build(w, s, snap, cat, fr, now); return; }
            ListPage(w, s, snap, cat, fr);
        }

        private static void Page(SceneWriter w, string section, bool returnServer)
        {
            w.Section = section;
            w.ReturnServer = returnServer;
        }

        private static void Legend(SceneWriter w, string text) => w.Txt(60, 1052, 1800, 24, "s0", Faint, text, 'c');

        // ---- top bar and tabs (lists)
        /// <summary>
        /// The player moves the focus to the "nearest" item whose centre lies that way (along + 2 x across), so a pill's left
        /// neighbour can lose against a tab that sits a little to its left. On the root list page the scene therefore holds
        /// only the focused row's items ("tab", "flt" or "grid"); up and down between the rows go through the server
        /// (TvPageEngine.Vertical), left and right can never leave the row. "" = not isolated (collections).
        /// </summary>
        internal static string Group(TvPlayerState s)
        {
            if (s.Stack.Count > 0 || s.Root.Kind != "list") return "";
            string f = s.Root.Focus ?? "";
            return f.StartsWith("tab-", StringComparison.Ordinal) ? "tab" : f.StartsWith("flt-", StringComparison.Ordinal) ? "flt" : "grid";
        }

        /// <summary>The root list's filter chips shown (more than one).</summary>
        internal static bool HasPills(TvPlayerState s, TvSnapshot snap)
        {
            var lib = LibraryOf(s.Root, snap);
            return lib != null && s.Root.Kind == "list" && Filters(lib.Type, false).Count > 1;
        }

        private static void TopBar(SceneWriter w, TvPlayerState s, TvSnapshot snap, bool fr)
        {
            var labels = new List<string> { T(fr, "Home", "Accueil") };
            labels.AddRange(snap.Libraries.Select(l => l.Name));
            labels.Add(T(fr, "History", "Historique"));
            w.Box(56, 34, 64, 64, Green, 14);
            w.Txt(56, 34, 64, 64, "b1", Ink, "E", 'c');
            int x = 160;
            var spans = new List<int[]>();
            int reserve = TvText.Width(labels[labels.Count - 1], "s2") + 44 + 12;      // History keeps its place
            for (int i = 0; i < labels.Count; i++)
            {
                bool last = i == labels.Count - 1;
                string label = TvText.Fit(labels[i], "s2", 360);
                int tw = TvText.Width(label, "s2") + 44;
                if (!last && x + tw + reserve > 1860) continue;       // too many libraries: the first ones that fit
                if (x + tw > 1860) break;
                spans.Add(new[] { i, x, tw });
                labels[i] = label;
                x += tw + 12;
            }
            int cur = s.Root.Tab;
            foreach (var sp in spans)
            {
                int tabNo = sp[0];
                if (tabNo == cur) w.Box(sp[1], 40, sp[2], 56, 0x24ffffff, 28);
                w.Txt(sp[1], 40, sp[2], 56, "s2", tabNo == cur ? White : 0xb4ffffff, labels[tabNo], 'c');
            }
            // the tabs are reachable only from the grid's top (with the window shifted down they are not items: "up" scrolls)
            if (s.Top.Off == 0 && Group(s) != "flt" && Group(s) != "grid")
                foreach (var sp in spans) w.Item(sp[1], 40, sp[2], 56, "tab-" + sp[0].ToString(CultureInfo.InvariantCulture), "o");
        }

        private static void ListPage(SceneWriter w, TvPlayerState s, TvSnapshot snap, ITvCatalog cat, bool fr)
        {
            var top = s.Top;
            bool home = top.Kind == "list" && s.Root.Tab == 0;
            bool hist = top.Kind == "list" && s.Root.Tab == LastTab(snap);
            Page(w, home ? "home" : hist ? "history" : top.Kind == "coll" ? "coll" : "lib", true);   // RETURN: to the tab bar, then out
            w.ExitToken = s.ExitToken;
            TopBar(w, s, snap, fr);

            var rows = RowsOf(s, snap, fr);
            int maxOff = Math.Max(0, rows.Count - VisibleRows);
            if (top.Off > maxOff) top.Off = maxOff;

            // ---- header line of the grid pages: filters (library), "History", or the collection's name
            int firstPosterY = home ? 168 : 190;
            int pitchY = home ? 472 : 450;
            var lib = LibraryOf(s.Root, snap);
            if (top.Kind == "coll")
            {
                var coll = snap.Find(top.Id);
                w.Txt(56, 112, 1500, 56, "d1", White, coll?.Title ?? "", 'l');
            }
            else if (hist)
            {
                w.Txt(56, 112, 1000, 56, "d1", White, T(fr, "History", "Historique"), 'l');
                w.Txt(900, 118, 960, 40, "s1", Dim, T(fr, "last films played on the OPPO", "derniers films lus sur l'OPPO"), 'r');
            }
            else if (lib != null)
            {
                var filters = Filters(lib.Type, fr);
                int fx = 56;
                int fi = Math.Min(Math.Max(0, s.Root.Filter), filters.Count - 1);
                for (int i = 0; i < filters.Count && filters.Count > 1; i++)
                {
                    string chipText = ChipLabel(filters[i], s.Root, fr);
                    int fw = TvText.Width(chipText, "s1") + 44;
                    if (i == fi) w.Box(fx, 116, fw, 52, 0x38ffffff, 26);
                    w.Txt(fx, 116, fw, 52, "s1", i == fi ? White : Dim, chipText, 'c');
                    if (s.Top.Off == 0 && Group(s) != "tab" && Group(s) != "grid") w.Item(fx, 116, fw, 52, "flt-" + i.ToString(CultureInfo.InvariantCulture), "f");
                    fx += fw + 14;
                }
                int n = RowsOf(s, snap, fr).Sum(r => r.Items.Count);
                string unit = lib.Type == "musicvideos" ? T(fr, "concerts", "concerts") : T(fr, "titles", "titres");
                w.Txt(1260, 120, 604, 40, "s1", Dim, n.ToString("N0", CultureInfo.GetCultureInfo(fr ? "fr-FR" : "en-US")) + " " + unit, 'r');
            }

            if (rows.Count == 0)
            {
                w.Txt(56, 400, 1808, 60, "d1", Dim, T(fr, "Nothing to show here.", "Rien à afficher ici."), 'c');
                Legend(w, Legends(fr));
                Finish(w, s);
                return;
            }

            var bars = new List<int[]>();       // progress bars and empty posters: boxes added last (the slots go to what matters first)
            var empties = new List<int[]>();
            for (int vr = 0; vr < VisibleRows; vr++)
            {
                int abs = top.Off + vr;
                if (abs >= rows.Count) break;
                var row = rows[abs];
                int py = firstPosterY + vr * pitchY;
                if (home && row.Heading != null) w.Txt(56, py - 56, 1500, 52, "d1", White, row.Heading, 'l');
                for (int c = 0; c < row.Items.Count; c++)
                {
                    var f = row.Items[c];
                    int px = X0 + c * Pitch;
                    Poster(w, s, cat, f, px, py, PosterW, PosterH);
                    if (f.PosterTag == null) empties.Add(new[] { px, py });
                    if (f.PositionTicks > 0 && f.Minutes > 0) bars.Add(new[] { px, py + PosterH - 9, (int)Math.Min(PosterW, PosterW * (double)f.PositionMinutes / f.Minutes) });
                    w.Txt(px, py + PosterH + 6, PosterW, 34, "s1", White, TvText.Fit(f.Title + (f.IsCollection && f.Members.Count > 0 ? "" : ""), "s1", PosterW), 'l');
                    w.Txt(px, py + PosterH + 40, PosterW, 26, "s0", Dim, TvText.Fit(Sub(f, fr, row.Resume && f.PositionTicks > 0), "s0", PosterW), 'l');
                    if (Group(s) != "tab" && Group(s) != "flt") w.Item(px, py, PosterW, PosterH, "r" + vr.ToString(CultureInfo.InvariantCulture) + "c" + c.ToString(CultureInfo.InvariantCulture));
                }
            }
            foreach (var e in empties) w.Box(e[0], e[1], PosterW, PosterH, 0x26ffffff, 18);
            foreach (var b in bars) if (b[2] > 0) w.Box(b[0], b[1], b[2], 9, Green);
            Legend(w, Legends(fr));
            Finish(w, s);
        }

        private static string Legends(bool fr) => T(fr, "Red: Home · Green: Libraries · Yellow: History · OK: open", "Rouge : Accueil · Vert : Bibliothèques · Jaune : Historique · OK : ouvrir");

        // the scene's first fill and the focus
        private static void Finish(SceneWriter w, TvPlayerState s)
        {
            string focus = s.Top.Focus;
            if (!w.HasItem(focus))
            {
                focus = w.HasItem("r0c0") ? "r0c0" : w.HasItem("tab-" + s.Root.Tab.ToString(CultureInfo.InvariantCulture)) ? "tab-" + s.Root.Tab.ToString(CultureInfo.InvariantCulture) : w.FirstItem;
                // (the state keeps the player's own focus; this one is only for this scene)
            }
            w.Focus = focus;
        }

        private static string Sub(TvFilm f, bool fr, bool resume)
        {
            if (resume) return T(fr, "resume at ", "reprise à ") + HmColon(f.PositionTicks);
            var parts = new List<string>();
            if (f.IsCollection) { if (f.Members.Count > 0) parts.Add(f.Members.Count.ToString(CultureInfo.InvariantCulture) + " " + T(fr, "titles", "films")); }
            else
            {
                if (f.Year.HasValue) parts.Add(f.Year.Value.ToString(CultureInfo.InvariantCulture));
                if (f.Minutes > 0) parts.Add(Hm(f.Minutes));
            }
            string rb = RangeBadge(f);
            if (rb == "Dolby Vision") rb = "DV";
            if (rb.Length > 0) parts.Add(rb);
            return string.Join(" · ", parts);
        }

        // ---- a film's page
        internal static int Clamp(int i, int count) => count < 1 ? 0 : Math.Max(0, Math.Min(count - 1, i));

        /// <summary>Disc and position inside it where Resume lands (the plugin's computation: each disc's runtime is subtracted).</summary>
        internal static (int Part, long Inner) ResumePoint(TvFilm f)
        {
            int part = 0; long offset = 0;
            for (int i = 0; i < f.Parts.Count - 1; i++)
            {
                long d = f.Parts[i].RunTicks;
                if (d <= 0 || f.PositionTicks < offset + d) break;
                offset += d; part = i + 1;
            }
            return (part, f.PositionTicks - offset);
        }

        /// <param name="f">The film as the chosen version shows it.</param>
        /// <param name="parts">Number of discs (the main-movie-only button is not offered over several discs, as in the web remote).</param>
        internal static List<TvButton> Buttons(TvFilm f, int parts = 0)
        {
            var b = new List<TvButton>();
            bool dv = RangeBadge(f) == "Dolby Vision";
            if (f.PositionTicks > 0 && !f.IsCollection) b.Add(new TvButton { Label = "\u0001resume", Sub = parts > 1 ? HmColon(ResumePoint(f).Inner) + "\u0002" + (ResumePoint(f).Part + 1).ToString(CultureInfo.InvariantCulture) : HmColon(f.PositionTicks), Mode = LaunchMode.Resume, Main = true });
            b.Add(new TvButton { Label = f.Disc ? "\u0001disc" : "\u0001play", Sub = f.Disc ? "\u0001menus" : "", Mode = LaunchMode.Play, Main = f.PositionTicks <= 0 });
            if (f.Disc && parts < 2) b.Add(new TvButton { Label = "\u0001main", Sub = dv ? "\u0001nomenus-dv" : "\u0001nomenus", Mode = LaunchMode.MainMovie });
            return b;
        }

        private static string ButtonText(string code, bool fr, string tail)
        {
            switch (code)
            {
                case "\u0001resume": return T(fr, "Resume", "Reprendre");
                case "\u0001disc": return T(fr, "Play the disc", "Lire le disque");
                case "\u0001play": return T(fr, "Play", "Lire");
                case "\u0001main": return T(fr, "Main movie only", "Film seul");
                case "\u0001menus": return T(fr, "with its menus", "avec ses menus");
                case "\u0001nomenus": return T(fr, "no menus", "sans menus");
                case "\u0001nomenus-dv": return T(fr, "no menus · Dolby Vision", "sans menus · Dolby Vision");
                default: return code;
            }
        }

        private static string Size(double gb, bool fr) => gb.ToString("0.#", CultureInfo.GetCultureInfo(fr ? "fr-FR" : "en-US")) + " " + T(fr, "GB", "Go");

        private static string VersionName(TvFilm f, int i, bool fr) => string.IsNullOrWhiteSpace(f.Versions[i].Name) ? T(fr, "Version ", "Version ") + (i + 1).ToString(CultureInfo.InvariantCulture) : f.Versions[i].Name;

        /// <summary>The film page's focused row: "v" (versions), "d" (discs) or "b" (the action buttons).</summary>
        internal static string FilmGroup(string focus, bool versions, bool discs)
        {
            focus = focus ?? "";
            if (versions && focus.StartsWith("v-", StringComparison.Ordinal)) return "v";
            if (discs && focus.StartsWith("d-", StringComparison.Ordinal)) return "d";
            return "b";
        }

        private static void FilmPage(SceneWriter w, TvPlayerState s, TvFilm f, ITvCatalog cat, bool fr)
        {
            Page(w, "film", true);
            int ver = Clamp(s.Top.Ver, f.Versions.Count), part = Clamp(s.Top.Part, f.Parts.Count);
            bool pickVer = f.Versions.Count > 1, pickDisc = f.Parts.Count > 1, picks = pickVer || pickDisc;
            f = f.WithVersion(ver);
            // background: the film's backdrop, darkened (a box over it); without one, a plain fill
            bool bg = false;
            if (f.BackdropTag != null)
                bg = w.Img(0, 0, 1920, 1080, FileFor("bg", f.Id, 1920, f.BackdropTag), s.ImageBase + cat.ImageUrl(f.Id, "Backdrop", f.BackdropTag, 1920, 1080, 25));
            w.Box(0, 0, 1920, 1080, bg ? 0xb8101114u : 0xff101114u);
            if (f.PosterTag != null) Poster(w, s, cat, f, 90, 150, 470, 705);
            else w.Box(90, 150, 470, 705, 0x26ffffff, 26);

            const int x = 620, cw = 1210;
            var titleLines = TvText.Wrap(f.Title, "b2", cw, 1);
            string tfont = "b2";
            if (TvText.Width(f.Title, "b2") > cw) { tfont = "b1"; titleLines = TvText.Wrap(f.Title, "b1", cw, 2); }
            int y = 140;
            foreach (var l in titleLines) { w.Txt(x, y, cw, tfont == "b2" ? 84 : 62, tfont, White, l); y += tfont == "b2" ? 84 : 62; }
            y += 6;
            var meta = new List<string>();
            if (f.Year.HasValue) meta.Add(f.Year.Value.ToString(CultureInfo.InvariantCulture));
            if (pickDisc) meta.Add(f.Parts.Count.ToString(CultureInfo.InvariantCulture) + " " + T(fr, "discs", "disques"));
            else if (f.Minutes > 0) meta.Add(Hm(f.Minutes));
            if (!string.IsNullOrEmpty(f.Cert)) meta.Add(Regex.Replace(f.Cert.Split('/')[0].Trim(), "^[A-Z]{2}:", ""));
            if (f.Rating.HasValue) meta.Add("★ " + f.Rating.Value.ToString("0.0", CultureInfo.GetCultureInfo(fr ? "fr-FR" : "en-US")));
            if (f.IsCollection && f.Members.Count > 0) meta.Add(f.Members.Count + " " + T(fr, "titles", "films"));
            w.Txt(x, y, cw, 44, "s2", 0xc0ffffff, string.Join("  ·  ", meta));
            y += 62;

            // chips: range, audio, format, genres (five at most: boxes are scarce)
            var chips = new List<string>();
            string rb = RangeBadge(f); if (rb.Length > 0) chips.Add(rb);
            if (pickVer && !string.IsNullOrEmpty(f.Video)) chips.Add(f.Video);      // the versions differ by it: the page follows the chosen one
            string au = AudioShort(f); if (au.Length > 0) chips.Add(au);
            if (f.Disc) chips.Add((string.IsNullOrEmpty(f.FormatLabel) ? "Blu-ray" : f.FormatLabel) + (f.SizeGb > 0 ? " · " + f.SizeGb.ToString("0.#", CultureInfo.GetCultureInfo(fr ? "fr-FR" : "en-US")) + " " + T(fr, "GB", "Go") : ""));
            else if (!string.IsNullOrEmpty(f.Container)) chips.Add(f.Container.ToUpperInvariant() + (pickVer && f.SizeGb > 0 ? " · " + Size(f.SizeGb, fr) : ""));
            foreach (var g in f.Genres ?? new List<string>()) chips.Add(g);
            int cx = x;
            int shown = 0;
            foreach (var c in chips)
            {
                if (shown >= 5) break;
                string label = TvText.Fit(c, "s1", 400);
                int cwid = TvText.Width(label, "s1") + 30;
                if (cx + cwid > x + cw) break;
                w.Box(cx, y, cwid, 44, c == rb && rb.Length > 0 ? 0x33ffaae6u : 0x1fffffffu, 14);
                w.Txt(cx, y, cwid, 44, "s1", White, label, 'c');
                cx += cwid + 12;
                shown++;
            }
            y += 66;

            // overview
            int ovLines = picks ? 4 : 5;
            foreach (var l in TvText.Wrap(string.IsNullOrWhiteSpace(f.Overview) ? T(fr, "No summary.", "Pas de résumé.") : f.Overview, "s1", cw, ovLines))
            { w.Txt(x, y, cw, 36, "s1", 0xe0ffffff, l); y += 38; }
            y += 14;

            // information only (the player's own banner changes tracks during the film)
            if (!f.IsCollection)
            {
                var audios = (f.Audios != null && f.Audios.Count > 0 ? f.Audios : new List<string> { f.Audio }).Where(a => !string.IsNullOrWhiteSpace(a)).Distinct().ToList();
                if (audios.Count > 0) foreach (var l in TvText.Wrap(T(fr, "Audio: ", "Audio : ") + string.Join(" · ", audios.Take(4)), "s0", cw, picks ? 1 : 2)) { w.Txt(x, y, cw, 26, "s0", Dim, l); y += 28; }
                var subs = (f.Subs ?? new List<string>()).Where(a => !string.IsNullOrWhiteSpace(a)).Distinct().ToList();
                if (subs.Count > 0) foreach (var l in TvText.Wrap(T(fr, "Subtitles: ", "Sous-titres : ") + string.Join(", ", subs), "s0", cw, picks ? 1 : 2)) { w.Txt(x, y, cw, 26, "s0", Dim, l); y += 28; }
            }

            // The player moves the focus to the nearest item that way (see Group): with all the rows' items in the scene, left at the
            // start of a row would jump to a button below. The scene holds the focused row's items only; up / down between the
            // rows (versions, discs, buttons) go through the server (TvPageEngine.Vertical).
            string grp = FilmGroup(s.Top.Focus, pickVer, pickDisc);
            // the choice of version / disc, in place: a row of pills each (moving along it chooses; the page above follows)
            if (picks)
            {
                int rows = (pickVer ? 1 : 0) + (pickDisc ? 1 : 0), ry = 800 - 64 * rows + 2;
                if (pickVer)
                {
                    var names = new List<string>();
                    for (int i = 0; i < f.Versions.Count; i++) names.Add(VersionName(f, i, fr));
                    ChoiceRow(w, ry, x, cw, 'v', T(fr, "Version", "Version"), names, ver, ref s.Top.VerOff, grp == "v");
                    ry += 64;
                }
                if (pickDisc)
                {
                    var names = new List<string>();
                    for (int i = 0; i < f.Parts.Count; i++)
                        names.Add(T(fr, "Disc ", "Disque ") + (i + 1).ToString(CultureInfo.InvariantCulture) + (f.Parts[i].Minutes > 0 ? " · " + Hm(f.Parts[i].Minutes) : ""));
                    ChoiceRow(w, ry, x, cw, 'd', T(fr, "Disc", "Disque"), names, part, ref s.Top.DiscOff, grp == "d");
                }
            }

            // buttons
            int by = 820, bx = x;
            var buttons = f.IsCollection ? new List<TvButton>() : Buttons(f, f.Parts.Count);
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                string label = ButtonText(b.Label, fr, ""), sub = ButtonText(b.Sub, fr, "");
                if (b.Mode == LaunchMode.Resume)
                {
                    var cut = b.Sub.Split('\u0002');
                    sub = T(fr, "at ", "à ") + cut[0] + (cut.Length > 1 ? " · " + T(fr, "disc ", "disque ") + cut[1] : "");
                }
                int bw = Math.Max(TvText.Width(label, "s2"), TvText.Width(sub, "s0")) + 70;
                // every button rests as the same opaque dark pill (3 px inside its place); the focused one is covered by the
                // player's own opaque green fill (hlfill), so exactly one button is green and nothing is blended (no alpha:
                // a translucent fill over a translucent box showed a moire on the TV)
                w.Box(bx + 3, by + 3, bw - 6, 92, ButtonRest, 46);
                // a button without a second line has its label in the middle of the pill (3 + (92 - 44) / 2), not left at the top
                w.Txt(bx, sub.Length > 0 ? by + 10 : by + 27, bw, 44, "s2", White, label, 'c');
                if (sub.Length > 0) w.Txt(bx, by + 56, bw, 28, "s0", 0xffd0d4da, sub, 'c');
                if (grp == "b") w.Item(bx, by, bw, 98, "b-" + i.ToString(CultureInfo.InvariantCulture), "f");
                bx += bw + 18;
            }
            w.HlFill = ButtonFocus; w.HlRound = 49;
            Legend(w, T(fr, "OK: start on the OPPO · Left / Right: move along the row · Return: back", "OK : lancer sur l'OPPO · Gauche / Droite : parcourir la ligne · Retour : revenir")
                + (picks ? T(fr, " · Up / Down: version, disc, buttons", " · Haut / Bas : version, disque, boutons") : ""));
            if (!w.HasItem(s.Top.Focus)) s.Top.Focus = "";
            w.Focus = w.HasItem(s.Top.Focus) ? s.Top.Focus : (w.HasItem("b-0") ? "b-0" : grp == "v" ? "v-" + ver.ToString(CultureInfo.InvariantCulture) : grp == "d" ? "d-" + part.ToString(CultureInfo.InvariantCulture) : null);
        }

        /// <summary>
        /// One row of choices on the film page (versions "v-n" or discs "d-n"): a label, then the pills that fit from
        /// <paramref name="off"/> (slid so the chosen one shows), the chosen one on a filled capsule, a position count when the row
        /// does not show everything. At most one box per row (the scene has 16).
        /// </summary>
        private static void ChoiceRow(SceneWriter w, int y, int x, int cw, char kind, string label, List<string> names, int chosen, ref int off, bool items)
        {
            const int labelW = 130, countW = 120, gap = 10, pad = 44;
            int avail = cw - labelW - countW, n = names.Count;
            int maxPill = n <= 2 ? Math.Min(560, avail) : 290;
            var shownNames = new List<string>(); var widths = new List<int>();
            for (int i = 0; i < n; i++)
            {
                string l = TvText.Fit(names[i], "s2", maxPill - pad);
                shownNames.Add(l);
                widths.Add(Math.Min(maxPill, TvText.Width(l, "s2") + pad));
            }
            off = Math.Max(0, Math.Min(off, chosen));
            int last;
            while (true)
            {
                int used = 0; last = off - 1;
                for (int i = off; i < n; i++)
                {
                    int need = widths[i] + (i > off ? gap : 0);
                    if (used + need > avail && i > off) break;
                    used += need; last = i;
                }
                if (chosen > last && off < chosen) off++; else break;
            }
            w.Txt(x, y + 6, labelW, 44, "s1", Dim, label);
            int px = x + labelW;
            for (int i = off; i <= last; i++)
            {
                bool cur = i == chosen;
                if (cur) w.Box(px + 2, y, widths[i] - 4, 56, ChoiceOn, 28);
                w.Txt(px, y + 6, widths[i], 44, "s2", cur ? White : 0xb4ffffff, shownNames[i], 'c');
                if (items) w.Item(px, y - 4, widths[i], 64, kind + "-" + i.ToString(CultureInfo.InvariantCulture), "f");
                px += widths[i] + gap;
            }
            if (off > 0 || last < n - 1)
                w.Txt(x + cw - countW, y + 12, countW, 32, "s1", Faint, (off > 0 ? "‹ " : "") + (chosen + 1).ToString(CultureInfo.InvariantCulture) + " / " + n.ToString(CultureInfo.InvariantCulture) + (last < n - 1 ? " ›" : ""), 'r');
        }

        // ---- the Genre / Decade choice lists (opened by OK on their chip)
        private static void FilterPickPage(SceneWriter w, TvPlayerState s, TvLibrary lib, bool fr)
        {
            Page(w, "pick", true);
            var top = s.Top;
            bool gen = top.Pick == "gen";
            var options = FilterOptions(lib, top.Pick, fr);
            string current = gen ? (s.Root.Genre ?? "") : s.Root.Decade.ToString(CultureInfo.InvariantCulture);
            int cur = Math.Max(0, options.FindIndex(o => string.Equals(o.Key, current, StringComparison.OrdinalIgnoreCase)));
            int shown = Math.Min(options.Count, FPickRows);
            if (top.Off > options.Count - shown) top.Off = Math.Max(0, options.Count - shown);
            if (top.Off < 0) top.Off = 0;
            w.Box(0, 0, 1920, 1080, 0xff101114);
            w.Txt(160, 70, 1600, 62, "b1", White, gen ? T(fr, "Choose a genre", "Choisir un genre") : T(fr, "Choose a decade", "Choisir une décennie"));
            w.Txt(160, 140, 1600, 40, "s2", Dim, TvText.Fit(lib.Name ?? "", "s2", 1600));
            int y = 215;
            for (int k = 0; k < shown; k++)
            {
                int i = top.Off + k;
                bool isCur = i == cur;
                int right = isCur ? 250 : 0;
                w.Txt(190, y + 24, 1540 - right, 44, "s2", White, TvText.Fit(options[i].Value, "s2", 1540 - right));
                if (isCur) w.Txt(1480, y + 24, 250, 44, "s2", 0xff7fd67a, T(fr, "Current", "Actuel"), 'r');
                w.Item(160, y, 1600, 92, "o-" + k.ToString(CultureInfo.InvariantCulture), "f");
                y += 104;
            }
            w.HlFill = ButtonFocus; w.HlRound = 24;
            if (options.Count > shown) w.Txt(160, y + 4, 1600, 30, "s0", Faint, (top.Off + 1).ToString(CultureInfo.InvariantCulture) + "–" + (top.Off + shown).ToString(CultureInfo.InvariantCulture) + " / " + options.Count.ToString(CultureInfo.InvariantCulture), 'r');
            Legend(w, T(fr, "OK: choose · Up / Down: move · Return: back without changing", "OK : choisir · Haut / Bas : parcourir · Retour : revenir sans changer"));
            string want = "o-" + Math.Max(0, Math.Min(shown - 1, cur - top.Off)).ToString(CultureInfo.InvariantCulture);
            if (!w.HasItem(top.Focus)) top.Focus = "";
            w.Focus = w.HasItem(top.Focus) ? top.Focus : want;
        }

        // ---- "playback started": a few seconds, then the film's page is back
        private static void Playing(SceneWriter w, TvPlayerState s, bool fr)
        {
            Page(w, "play", true);
            w.Box(0, 0, 1920, 1080, 0xff101114);
            bool failed = s.PlayingNote == "failed";
            w.Txt(160, 300, 1600, 40, "s2", Dim, failed ? T(fr, "The OPPO did not take the request", "L'OPPO n'a pas pris la demande") : T(fr, "Playback started on the OPPO", "Lecture lancée sur l'OPPO"), 'c');
            var lines = TvText.Wrap(s.PlayingTitle ?? "", "b2", 1600, 2);
            int y = 380;
            foreach (var l in lines) { w.Txt(160, y, 1600, 84, "b2", White, l, 'c'); y += 84; }
            string note = s.PlayingNote == "resume" ? T(fr, "Resuming where you left off", "Reprise là où vous en étiez")
                : s.PlayingNote == "main" ? T(fr, "Main movie only, without the disc's menus", "Film seul, sans les menus du disque")
                : s.PlayingNote == "play" ? T(fr, "From the start", "Depuis le début") : "";
            w.Txt(160, y + 20, 1600, 44, "s2", 0xccffffff, note, 'c');
            foreach (var l in TvText.Wrap(T(fr, "From here on, the picture and the menus are the player's own; this page comes back when the film stops.",
                "À partir d'ici, l'image et les menus sont ceux du lecteur ; cette page revient à l'arrêt du film."), "s1", 1300, 2).Select((t, i) => new { t, i }))
                w.Txt(310, y + 110 + l.i * 40, 1300, 36, "s1", Dim, l.t, 'c');
            Legend(w, T(fr, "Return: back to the film's page", "Retour : revenir à la fiche"));
            w.Focus = null;
        }
    }
}
