using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Library;
using MediaBrowser.Model.Logging;

namespace Emby.Oppo.TvPage
{
    /// <summary>
    /// The page's data read from Emby's library in the plugin's own process (no API key): the views of the page's user
    /// (movies, collections, concerts), their items with the user's resume points and play history. Rebuilt at most every
    /// 45 s, in the background (a key or a scene never waits for it). First version: films, concerts and collections only.
    /// </summary>
    internal sealed class EmbyCatalog : ITvCatalog
    {
        private readonly ILibraryManager _library;
        private readonly IUserManager _users;
        private readonly IUserDataManager _userData;
        private readonly IUserViewManager _views;
        private readonly ILogger _logger;
        private readonly SnapshotCache _cache;
        private static MediaBrowser.Controller.Entities.User _user;

        /// <summary>The account the page shows (and plays for); null before the first snapshot.</summary>
        internal static MediaBrowser.Controller.Entities.User PageUser => _user;

        public EmbyCatalog(ILibraryManager library, IUserManager users, IUserDataManager userData, IUserViewManager views, ILogger logger)
        {
            _library = library; _users = users; _userData = userData; _views = views; _logger = logger;
            _cache = new SnapshotCache(Build, null, ex => _logger.ErrorException("OPPO TV page: could not read the library", ex));
        }

        public string ImageUrl(string filmId, string kind, string tag, int width, int height, int blur) => TvPageUrls.Image(filmId, kind, tag, width, height, blur);

        public TvSnapshot Snapshot() => _cache.Get();

        /// <summary>
        /// The account of the page: the one that last started a film on the OPPO, else the only enabled account, else the
        /// first enabled one that is not hidden (the page has no account choice).
        /// </summary>
        private MediaBrowser.Controller.Entities.User ResolveUser()
        {
            var last = OppoEntryPoint.Current?.LastUser();
            if (last != null) return last;
            #pragma warning disable CS0618
            var all = _users.Users.Where(u => u.Policy == null || !u.Policy.IsDisabled).ToList();
#pragma warning restore CS0618
            return all.Count == 1 ? all[0] : all.FirstOrDefault(u => u.Policy == null || !u.Policy.IsHidden) ?? all.FirstOrDefault();
        }

        private static string Lang(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            try { var c = new CultureInfo(code.Length == 3 ? ThreeToTwo(code) : code); return c.EnglishName.Split(' ')[0]; }
            catch (Exception) { return code; }
        }

        private static string ThreeToTwo(string three)
        {
            foreach (var c in CultureInfo.GetCultures(CultureTypes.NeutralCultures))
                if (string.Equals(c.ThreeLetterISOLanguageName, three, StringComparison.OrdinalIgnoreCase)) return c.TwoLetterISOLanguageName;
            return three;
        }

        /// <summary>The track's Profile and Title (Emby's codec alone says "dts" or "truehd"; the plugin writes "DTS:X" / "TrueHD Atmos" there, see AudioExtras), for the Atmos / DTS:X filters.</summary>
        private static string AudioTag(MediaStream a) => ((a.Profile ?? "") + " " + (a.Title ?? "")).Trim();

        private static string Layout(int? channels) => channels == null ? "" : channels >= 8 ? "7.1" : channels >= 6 ? "5.1" : channels == 2 ? "stereo" : channels == 1 ? "mono" : "";

        private TvSnapshot Build()
        {
            var user = ResolveUser();
            _user = user;
            var snap = new TvSnapshot();
            if (user == null) return snap;
            var views = _views.GetUserViews(new UserViewQuery { UserId = user.InternalId });
            var everyFilm = new Dictionary<string, TvFilm>(StringComparer.Ordinal);
            var alias = new Dictionary<string, TvFilm>(StringComparer.Ordinal);   // other versions' ids → the film kept
            var played = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            var created = new Dictionary<string, DateTime>(StringComparer.Ordinal);
            foreach (var view in views)
            {
                string type = ((view as ICollectionFolder)?.CollectionType ?? "").ToLowerInvariant();
                string embyType = type == "movies" ? "Movie" : type == "musicvideos" ? "MusicVideo" : type == "boxsets" ? "BoxSet" : null;
                if (embyType == null) continue;       // first version: films, concerts, collections
                var lib = new TvLibrary { Name = view.Name, Type = type };
                // Collections are not under their library's folder (no parent, no ancestor in Emby 4.10): the user's
                // collections are read by type alone, as Emby's own Collections view does.
                var items = embyType == "BoxSet"
                    ? _library.GetItemList(new InternalItemsQuery(user) { IncludeItemTypes = new[] { embyType }, Recursive = true })
                    : _library.GetItemList(new InternalItemsQuery(user) { ParentIds = new[] { view.InternalId }, IncludeItemTypes = new[] { embyType }, Recursive = true });
                // Emby keeps each version of a film (and each disc it took for a version) as its own item with the same
                // PresentationUniqueKey: one entry per film, its versions are read from it (FillVersions).
                var seen = new Dictionary<string, TvFilm>(StringComparer.Ordinal);
                foreach (var item in items.OrderBy(i => i.SortName ?? i.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(i => i.InternalId))
                {
                    string key = embyType != "BoxSet" ? item.PresentationUniqueKey : null;
                    if (!string.IsNullOrEmpty(key) && seen.TryGetValue(key, out var kept))
                    {
                        alias[item.InternalId.ToString(CultureInfo.InvariantCulture)] = kept;   // a collection may name this version
                        continue;
                    }
                    var film = Map(item, user);
                    if (!string.IsNullOrEmpty(key)) seen[key] = film;
                    lib.Items.Add(film);
                    if (embyType != "BoxSet")
                    {
                        everyFilm[film.Id] = film;
                        var ud = UserData(user, item);
                        if (ud?.LastPlayedDate != null) played[film.Id] = ud.LastPlayedDate.Value.UtcDateTime;
                        created[film.Id] = item.DateCreated.UtcDateTime;
                    }
                }
                lib.Count = lib.Items.Count;
                snap.Libraries.Add(lib);
            }
            // a collection's members are the films of its libraries (their data is already read)
            foreach (var lib in snap.Libraries.Where(l => l.Type == "boxsets"))
                foreach (var coll in lib.Items)
                {
                    var boxset = _library.GetItemById(long.Parse(coll.Id, CultureInfo.InvariantCulture)) as Folder;
                    if (boxset == null) continue;
                    foreach (var child in boxset.GetChildren(new InternalItemsQuery(user) { Recursive = false }))
                    {
                        string cid = child.InternalId.ToString(CultureInfo.InvariantCulture);
                        if ((everyFilm.TryGetValue(cid, out var f) || alias.TryGetValue(cid, out f)) && !coll.Members.Contains(f)) coll.Members.Add(f);
                    }
                    coll.Disc = coll.Members.Any(m => m.Disc);
                    if (coll.Members.Any(m => m.Range.IndexOf("Dolby", StringComparison.OrdinalIgnoreCase) >= 0)) coll.Range = "DolbyVision";
                    if (coll.Members.Any(m => !string.IsNullOrEmpty(m.Audio) && m.Audio.IndexOf("TRUEHD", StringComparison.OrdinalIgnoreCase) >= 0)) coll.Audio = "TRUEHD";
                    if (coll.PosterTag == null) { var first = coll.Members.FirstOrDefault(m => m.PosterTag != null); if (first != null) { coll.PosterTag = first.PosterTag; } }
                }
            var films = everyFilm.Values.ToList();
            snap.MovieCount = films.Count;
            snap.Resume = films.Where(f => f.PositionTicks > 0 && played.ContainsKey(f.Id)).OrderByDescending(f => played[f.Id]).Take(7).ToList();
            snap.Latest = films.OrderByDescending(f => created[f.Id]).Take(7).ToList();
            snap.Rated = films.Where(f => f.Rating.HasValue && f.Rating.Value >= 7.8).OrderByDescending(f => f.Rating).Take(7).ToList();
            snap.History = films.Where(f => played.ContainsKey(f.Id)).OrderByDescending(f => played[f.Id]).Take(42).ToList();
            var colls = snap.Libraries.Where(l => l.Type == "boxsets").SelectMany(l => l.Items).ToList();
            _logger.Debug("OPPO TV page: library read for {0}: {1} films ({2} with versions, {3} with discs), {4} libraries, {5} collections ({6} with films)",
                user.Name, films.Count, films.Count(f => f.Versions.Count > 1), films.Count(f => f.Parts.Count > 1), snap.Libraries.Count, colls.Count, colls.Count(c => c.Members.Count > 0));
            return snap;
        }

        // Called through reflection: the other GetUserData overloads take ReadOnlySpan, which netstandard2.0 lacks without System.Memory.
        private static readonly System.Reflection.MethodInfo GetUserDataMethod = typeof(IUserDataManager).GetMethod("GetUserData",
            new[] { typeof(MediaBrowser.Controller.Entities.User), typeof(BaseItem) }) ?? throw new MissingMethodException("IUserDataManager.GetUserData(User, BaseItem)");

        private UserItemData UserData(MediaBrowser.Controller.Entities.User user, BaseItem item) =>
            GetUserDataMethod.Invoke(_userData, new object[] { user, item }) as UserItemData;

        private static readonly Dictionary<long, (long Stamp, TvFilm Film)> Derived = new Dictionary<long, (long, TvFilm)>();

        private TvFilm Map(BaseItem item, MediaBrowser.Controller.Entities.User user)
        {
            var f = new TvFilm
            {
                Id = item.InternalId.ToString(CultureInfo.InvariantCulture),
                Title = item.Name ?? "",
                Year = item.ProductionYear,
                Minutes = item.RunTimeTicks.HasValue ? (int)(item.RunTimeTicks.Value / TimeSpan.TicksPerMinute) : 0,
                Rating = item.CommunityRating,
                Cert = item.OfficialRating,
                Overview = item.Overview ?? "",
                IsCollection = item is BoxSet
            };
            if (item.Genres != null) f.Genres.AddRange(item.Genres.Take(4));
            var poster = item.GetImageInfo(ImageType.Primary, 0);
            if (poster != null) f.PosterTag = poster.DateModified.Ticks.ToString("x", CultureInfo.InvariantCulture);
            var backdrop = item.GetImageInfo(ImageType.Backdrop, 0);
            if (backdrop != null) f.BackdropTag = backdrop.DateModified.Ticks.ToString("x", CultureInfo.InvariantCulture);
            var ud = UserData(user, item);
            if (ud != null && !ud.Played) f.PositionTicks = ud.PlaybackPositionTicks;
            if (item is Video video)
            {
                string path = video.Path ?? "";
                f.Container = (video.Container ?? System.IO.Path.GetExtension(path).TrimStart('.')).ToLowerInvariant();
                f.Disc = f.Container == "iso" || path.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) || (path.Length > 0 && !System.IO.Path.HasExtension(path));
                if (video.Size > 0) f.SizeGb = Math.Round(video.Size / 1073741824.0, 1);
                FillStreams(f, video);
                try { FillVersions(f, video); }
                catch (Exception ex) { _logger.ErrorException("OPPO TV page: could not read the versions of " + f.Title, ex); f.Versions.Clear(); f.Parts.Clear(); }
            }
            return f;
        }

        /// <summary>
        /// Several versions (Emby MediaSources, "Version : 4K Remux"...) and several discs (PartCount, AdditionalParts: "Disc 1",
        /// "Disc 2"): read only for the movies that have them, as the web remote does (it asks MediaSources and AdditionalParts).
        /// </summary>
        private void FillVersions(TvFilm f, Video video)
        {
            if ((video.GetAlternateVersionIds()?.Count ?? 0) > 0)
            {
                var sources = video.GetMediaSources(true, false, _library.GetLibraryOptions(video));   // true: the other versions too
                if (sources != null && sources.Count > 1)
                    foreach (var src in sources)
                    {
                        var v = new TvVersion { Id = src.Id ?? "", Name = (src.Name ?? "").Trim(), Container = (src.Container ?? "").ToLowerInvariant() };
                        if (src.Size > 0) v.SizeGb = Math.Round(src.Size.Value / 1073741824.0, 1);
                        if (src.RunTimeTicks.HasValue) v.Minutes = (int)(src.RunTimeTicks.Value / TimeSpan.TicksPerMinute);
                        string path = src.Path ?? "";
                        v.Disc = v.Container == "iso" || path.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) || (path.Length > 0 && !System.IO.Path.HasExtension(path));
                        var streams = src.MediaStreams ?? new List<MediaStream>();
                        var vs = streams.FirstOrDefault(s => s.Type == MediaStreamType.Video && !s.IsExternal);
                        if (vs != null)
                        {
                            int w = vs.Width ?? 0, h = vs.Height ?? 0;
                            string res = w >= 3800 || h >= 2100 ? "4K" : w >= 1900 || h >= 1000 ? "1080p" : w >= 1200 || h >= 700 ? "720p" : "";
                            v.Video = (res + " " + (vs.Codec ?? "").ToUpperInvariant()).Trim();
                            switch (vs.ExtendedVideoType)
                            {
                                case ExtendedVideoTypes.DolbyVision: v.Range = "DolbyVision"; break;
                                case ExtendedVideoTypes.Hdr10Plus: v.Range = "HDR 10+"; break;
                                case ExtendedVideoTypes.Hdr10: v.Range = "HDR 10"; break;
                                case ExtendedVideoTypes.HyperLogGamma: v.Range = "HLG"; break;
                            }
                            if (v.Disc) v.FormatLabel = res == "4K" ? "UHD Blu-ray" : h > 0 && h < 700 ? "DVD" : "Blu-ray";
                        }
                        foreach (var a in streams.Where(s => s.Type == MediaStreamType.Audio))
                        {
                            v.Audios.Add((Lang(a.Language) + " " + (a.Codec ?? "").ToUpperInvariant() + " " + Layout(a.Channels)).Trim());
                            v.AudioTags.Add(AudioTag(a));
                        }
                        f.Versions.Add(v);
                    }
            }
            var partIds = video.GetAdditionalPartIds() ?? Array.Empty<long>();   // AdditionalPartCount is not filled on list items
            if (partIds.Length > 0)
            {
                f.Parts.Add(new TvPart { Id = f.Id, Minutes = f.Minutes, RunTicks = video.RunTimeTicks ?? 0 });
                foreach (var id in partIds)
                {
                    var part = _library.GetItemById(id);
                    if (part == null) continue;
                    f.Parts.Add(new TvPart { Id = id.ToString(CultureInfo.InvariantCulture), RunTicks = part.RunTimeTicks ?? 0, Minutes = part.RunTimeTicks.HasValue ? (int)(part.RunTimeTicks.Value / TimeSpan.TicksPerMinute) : 0 });
                }
                if (f.Parts.Count < 2) f.Parts.Clear();
            }
        }

        private void FillStreams(TvFilm f, Video video)
        {
            long stamp = video.DateModified.Ticks;
            lock (Derived)
                if (Derived.TryGetValue(video.InternalId, out var hit) && hit.Stamp == stamp)
                {
                    f.Video = hit.Film.Video; f.Range = hit.Film.Range; f.Audio = hit.Film.Audio; f.Audios = hit.Film.Audios; f.AudioTags = hit.Film.AudioTags; f.Subs = hit.Film.Subs; f.FormatLabel = hit.Film.FormatLabel;
                    return;
                }
            var streams = video.GetMediaStreams() ?? new List<MediaStream>();
            var v = streams.FirstOrDefault(s => s.Type == MediaStreamType.Video && !s.IsExternal);
            if (v != null)
            {
                int w = v.Width ?? 0, h = v.Height ?? 0;
                string res = w >= 3800 || h >= 2100 ? "4K" : w >= 1900 || h >= 1000 ? "1080p" : w >= 1200 || h >= 700 ? "720p" : "";
                f.Video = (res + " " + (v.Codec ?? "").ToUpperInvariant()).Trim();
                switch (v.ExtendedVideoType)
                {
                    case ExtendedVideoTypes.DolbyVision: f.Range = "DolbyVision"; break;
                    case ExtendedVideoTypes.Hdr10Plus: f.Range = "HDR 10+"; break;
                    case ExtendedVideoTypes.Hdr10: f.Range = "HDR 10"; break;
                    case ExtendedVideoTypes.HyperLogGamma: f.Range = "HLG"; break;
                }
                if (f.Disc) f.FormatLabel = res == "4K" ? "UHD Blu-ray" : h > 0 && h < 700 ? "DVD" : "Blu-ray";
            }
            foreach (var a in streams.Where(s => s.Type == MediaStreamType.Audio))
            {
                f.Audios.Add((Lang(a.Language) + " " + (a.Codec ?? "").ToUpperInvariant() + " " + Layout(a.Channels)).Trim());
                f.AudioTags.Add(AudioTag(a));
            }
            f.Audio = f.Audios.FirstOrDefault() ?? "";
            foreach (var s in streams.Where(s => s.Type == MediaStreamType.Subtitle)) { string l = Lang(s.Language); if (l.Length > 0) f.Subs.Add(l); }
            lock (Derived) Derived[video.InternalId] = (stamp, f);
        }

    }
}
