using System;
using System.Collections.Generic;

namespace Emby.Oppo.TvPage
{
    // ---- Data the TV page shows. No Emby type here: the Emby adapter (EmbyCatalog) fills it, the bench fills it from
    // sample data, and the scene generator only reads it.

    /// <summary>One movie, concert or collection as the TV page needs it.</summary>
    internal sealed class TvFilm
    {
        public string Id = "";
        public string Title = "";
        public int? Year;
        /// <summary>Running time in minutes (0 unknown).</summary>
        public int Minutes;
        public double? Rating;
        public string Cert;
        public List<string> Genres = new List<string>();
        public string Overview = "";
        /// <summary>Emby's image tag of the poster (null: no poster).</summary>
        public string PosterTag;
        /// <summary>Emby's image tag of the first backdrop (null: none).</summary>
        public string BackdropTag;
        /// <summary>Resume position in Emby ticks (0: nothing to resume).</summary>
        public long PositionTicks;
        public int PositionMinutes => (int)(PositionTicks / TimeSpan.TicksPerMinute);
        /// <summary>"iso", "mkv", "mp4"... (lower case).</summary>
        public string Container = "";
        public double SizeGb;
        /// <summary>e.g. "4K Dolby Vision HEVC".</summary>
        public string Video = "";
        /// <summary>"DolbyVision", "HDR 10", "HDR 10+", "HLG" or empty.</summary>
        public string Range = "";
        /// <summary>Main audio track, e.g. "English TRUEHD 7.1".</summary>
        public string Audio = "";
        public List<string> Audios = new List<string>();
        /// <summary>What Emby knows of each audio track beyond its codec (Profile "DTS:X", "TrueHD Atmos"; Title "Dolby Atmos"): only for the Atmos / DTS:X filters, never shown.</summary>
        public List<string> AudioTags = new List<string>();
        public List<string> Subs = new List<string>();
        /// <summary>A disc (Blu-ray / DVD image or folder): it has menus, "Film seul" makes sense.</summary>
        public bool Disc;
        /// <summary>"UHD Blu-ray", "Blu-ray", "DVD" for a disc when known (else empty).</summary>
        public string FormatLabel = "";
        /// <summary>A collection: opens its movies instead of playing.</summary>
        public bool IsCollection;
        public List<TvFilm> Members = new List<TvFilm>();
        /// <summary>The versions of the movie (Emby MediaSources) when there are several; empty for a single one.</summary>
        public List<TvVersion> Versions = new List<TvVersion>();
        /// <summary>The discs / parts of the movie (itself then AdditionalParts) when there are several; empty otherwise.</summary>
        public List<TvPart> Parts = new List<TvPart>();

        /// <summary>The film as the chosen version shows (its format, size, range, disc): same data when there is one version.</summary>
        public TvFilm WithVersion(int version)
        {
            if (Versions.Count < 2) return this;
            var v = Versions[Math.Max(0, Math.Min(Versions.Count - 1, version))];
            var c = (TvFilm)MemberwiseClone();
            if (v.Video.Length > 0) c.Video = v.Video;
            c.Range = v.Range; c.Container = v.Container; c.SizeGb = v.SizeGb; c.Disc = v.Disc; c.FormatLabel = v.FormatLabel;
            if (v.Minutes > 0) c.Minutes = v.Minutes;
            if (v.Audios.Count > 0) { c.Audios = v.Audios; c.Audio = v.Audios[0]; c.AudioTags = v.AudioTags; }
            return c;
        }
    }

    /// <summary>One version of a movie (an Emby MediaSource): what "Version : ..." offers.</summary>
    internal sealed class TvVersion
    {
        /// <summary>Emby's MediaSourceId (sent as the play request's MediaSourceId).</summary>
        public string Id = "";
        public string Name = "";
        public string Video = "";
        public string Range = "";
        public string Container = "";
        public double SizeGb;
        public int Minutes;
        public bool Disc;
        public string FormatLabel = "";
        public List<string> Audios = new List<string>();
        public List<string> AudioTags = new List<string>();
    }

    /// <summary>One disc of a multi-disc movie.</summary>
    internal sealed class TvPart
    {
        public string Id = "";
        public int Minutes;
        public long RunTicks;
    }

    /// <summary>One Emby library (one tab).</summary>
    internal sealed class TvLibrary
    {
        public string Name = "";
        /// <summary>Emby's collection type: "movies", "boxsets", "musicvideos"...</summary>
        public string Type = "";
        public int Count;
        public List<TvFilm> Items = new List<TvFilm>();
    }

    /// <summary>Everything the pages show at one moment (a cached snapshot of the library).</summary>
    internal sealed class TvSnapshot
    {
        public int MovieCount;
        public List<TvFilm> Resume = new List<TvFilm>();
        public List<TvFilm> Latest = new List<TvFilm>();
        public List<TvFilm> Rated = new List<TvFilm>();
        public List<TvFilm> History = new List<TvFilm>();
        public List<TvLibrary> Libraries = new List<TvLibrary>();

        public TvFilm Find(string id)
        {
            if (id == null) return null;
            foreach (var list in new[] { Resume, Latest, Rated, History })
                foreach (var f in list) if (f.Id == id) return f;
            foreach (var l in Libraries)
                foreach (var f in l.Items)
                {
                    if (f.Id == id) return f;
                    foreach (var m in f.Members) if (m.Id == id) return m;
                }
            return null;
        }
    }

    /// <summary>Where the pages' data and picture URLs come from (Emby's library, or the bench's samples).</summary>
    internal interface ITvCatalog
    {
        TvSnapshot Snapshot();
        /// <summary>
        /// Path (from Emby's root, e.g. "/Items/12/Images/Primary?maxWidth=230...") of a picture, resized by Emby to the slot:
        /// the player decodes it at its own size and never scales. The page puts the server's address in front (the one the
        /// player used to reach us). <paramref name="kind"/> "Primary" or "Backdrop".
        /// </summary>
        string ImageUrl(string filmId, string kind, string tag, int width, int height, int blur);
    }

    internal enum LaunchMode
    {
        /// <summary>Play (a disc with its menus, a file from the start).</summary>
        Play,
        /// <summary>Play from the resume position.</summary>
        Resume,
        /// <summary>The main movie only, without the disc's menus.</summary>
        MainMovie
    }

    /// <summary>Starts a movie on a player. The real one goes through the plugin's session controller; the bench's is a fake.</summary>
    internal interface ITvLauncher
    {
        /// <summary>True if the request was handed over (the page then shows "playback started").</summary>
        /// <param name="mediaSourceId">The chosen version (null: Emby's first one).</param>
        /// <param name="part">The chosen disc (0 = first) for a fresh start of a multi-disc movie; null: the resume point decides.</param>
        bool Launch(string playerAddress, string filmId, LaunchMode mode, long startTicks, string mediaSourceId = null, int? part = null);
    }
}
