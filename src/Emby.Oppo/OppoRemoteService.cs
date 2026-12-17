using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Emby.Oppo.Oppo;
using System.Globalization;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Persistence;
using MediaBrowser.Controller.Net;
using MediaBrowser.Controller.Session;
using MediaBrowser.Model.Entities;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Services;

namespace Emby.Oppo
{
    // ------------------------------------------------------------------ Page and files (public)

    [Route("/Oppo/Remote", "GET", Summary = "OPPO web remote")]
    [Unauthenticated]
    public sealed class RemotePage { }

    [Route("/Oppo/Remote/app.webmanifest", "GET")]  // not ".json": Emby would treat it as a response format
    [Unauthenticated]
    public sealed class RemoteManifest { }

    [Route("/Oppo/Remote/icon192.png", "GET")]
    [Unauthenticated]
    public sealed class RemoteIcon192 { }

    [Route("/Oppo/Remote/sw.js", "GET")]
    [Unauthenticated]
    public sealed class RemoteServiceWorker { }

    [Route("/Oppo/Remote/oppo.apk", "GET", Summary = "Android app for the remote")]
    [Unauthenticated]
    public sealed class RemoteApk { }

    [Route("/Oppo/Remote/oppo-home.apk", "GET", Summary = "Android app for the remote, home-automation edition")]
    [Unauthenticated]
    public sealed class RemoteHomeApk { }

    [Route("/Oppo/Remote/icon512.png", "GET")]
    [Unauthenticated]
    public sealed class RemoteIcon512 { }

    [Route("/Oppo/Remote/fonts/{Name}", "GET", Summary = "Font of the remote (Onest; SIL Open Font License)")]
    [Unauthenticated]
    public sealed class RemoteFont
    {
        public string Name { get; set; }
    }

    // ------------------------------------------------------------------ API (signed-in Emby user)

    [Route("/Oppo/Remote/State", "GET", Summary = "OPPO state for the remote")]
    public sealed class RemoteState : IReturn<RemoteStateResult>
    {
        /// <summary>Include the audio and subtitle track lists (slower).</summary>
        public bool Tracks { get; set; }
    }

    [Route("/Oppo/Remote/Key", "POST", Summary = "Sends a remote-control key to the OPPO")]
    public sealed class RemoteKey : IReturn<RemoteActionResult>
    {
        public string Code { get; set; }
    }

    [Route("/Oppo/Remote/Audio", "POST", Summary = "Selects an audio track in the OPPO menu")]
    public sealed class RemoteAudio : IReturn<RemoteActionResult>
    {
        public int Index { get; set; }
    }

    [Route("/Oppo/Remote/Subtitle", "POST", Summary = "Selects subtitles in the OPPO menu (0 = none)")]
    public sealed class RemoteSubtitle : IReturn<RemoteActionResult>
    {
        public int Index { get; set; }
    }

    [Route("/Oppo/Remote/Format", "GET", Summary = "Format of a movie: UHD Blu-ray, Blu-ray, DVD or file type")]
    public sealed class RemoteFormat : IReturn<FormatInfo>
    {
        /// <summary>Emby ID of the movie (or of one of its discs).</summary>
        public string Id { get; set; }
        /// <summary>Selected version ("mediasource_…"), optional.</summary>
        public string MediaSourceId { get; set; }
    }

    [Route("/Oppo/Remote/Badges", "GET", Summary = "Resolution, HDR and 3D of a list of movies (poster badges)")]
    public sealed class RemoteBadges : IReturn<RemoteBadge[]>
    {
        /// <summary>Comma-separated Emby IDs.</summary>
        public string Ids { get; set; }
    }

    public sealed class RemoteBadge
    {
        public string Id { get; set; }
        /// <summary>4K, 1080p… (empty if unknown).</summary>
        public string Resolution { get; set; }
        /// <summary>DV, HDR10+, HDR10, HLG or empty.</summary>
        public string Hdr { get; set; }
        /// <summary>Stereoscopic 3D movie (Emby's 3D format is set).</summary>
        public bool Is3D { get; set; }
    }

    [Route("/Oppo/Remote/Seance", "POST", Summary = "Start or end of a movie session: OPPO + home-automation webhook (TV, amplifier)")]
    public sealed class RemoteSeance : IReturn<RemoteActionResult>
    {
        public bool On { get; set; }
    }

    [Route("/Oppo/Remote/Chapters", "GET", Summary = "Chapters of a movie (real Blu-ray marks)")]
    public sealed class RemoteChapters : IReturn<ChapterEntry[]>
    {
        public string Id { get; set; }
        public string MediaSourceId { get; set; }
    }

    [Route("/Oppo/Remote/AudioExtras", "GET", Summary = "Dolby Atmos / DTS:X of each audio track (analysed once, then cached)")]
    public sealed class RemoteAudioExtras : IReturn<AudioExtra[]>
    {
        public string Id { get; set; }
        public string MediaSourceId { get; set; }
    }

    [Route("/Oppo/Remote/AudioFilter", "GET", Summary = "IDs of the titles that have an audio track of a kind (atmos, dtsx, immersive, truehd, dtshdma, 71)")]
    public sealed class RemoteAudioFilter : IReturn<string[]>
    {
        public string Kind { get; set; }
    }

    [Route("/Oppo/Remote/Restart", "POST", Summary = "Restarts a jailbroken OPPO over SSH (sync; reboot -f), as unplugging it would")]
    public sealed class RemoteRestart : IReturn<RemoteActionResult>
    {
    }

    [Route("/Oppo/Remote/MainMovie", "POST", Summary = "The next play of this item starts its main movie directly, without the disc menus")]
    public sealed class RemoteMainMovie : IReturn<RemoteActionResult>
    {
        public string Id { get; set; }
        public string MediaSourceId { get; set; }
    }

    [Route("/Oppo/Remote/ChapterImage", "GET", Summary = "Chapter thumbnail (JPEG)")]
    [Unauthenticated]   // like Emby's posters: an <img> tag cannot send a token
    public sealed class RemoteChapterImage
    {
        public string Id { get; set; }
        public string MediaSourceId { get; set; }
        public int Index { get; set; }
        public string Token { get; set; }
    }

    [Route("/Oppo/Remote/Sleep", "POST", Summary = "Sleep timer: minutes (0 = cancel, -1 = at the end of the movie)")]
    public sealed class RemoteSleep : IReturn<RemoteActionResult>
    {
        public int Minutes { get; set; }
    }

    [Route("/Oppo/Remote/Amp", "GET", Summary = "Amplifier volume and mute (Home Assistant)")]
    public sealed class RemoteAmp : IReturn<AmpState> { }

    [Route("/Oppo/Remote/Amp", "POST", Summary = "Amplifier: Action = up, down (Steps 1-10), mute (toggle) or set (Level 0-1)")]
    public sealed class RemoteAmpAction : IReturn<AmpState>
    {
        public string Action { get; set; }
        public double? Level { get; set; }
        /// <summary>up / down: number of steps (volume key held down), 1 by default.</summary>
        public int Steps { get; set; }
    }

    [Route("/Oppo/Remote/Source", "GET", Summary = "The OPPO's input (#QIS): 0 its own player, 1 HDMI in, 2 TV (ARC), 3 optical, 4 coaxial, 5 USB DAC, 6 HDMI bypass")]
    public sealed class RemoteSource : IReturn<SourceState> { }

    [Route("/Oppo/Remote/Source", "POST", Summary = "Switches the OPPO's input (#SIS); what plays is stopped first")]
    public sealed class RemoteSourceSet : IReturn<SourceState>
    {
        public int Id { get; set; }
    }

    public sealed class SourceState
    {
        public bool Ok { get; set; }
        public bool Standby { get; set; }
        public int? Id { get; set; }
        public string Name { get; set; }
        public string Message { get; set; }
    }

    [Route("/Oppo/Remote/Trailers", "GET", Summary = "French trailers of a title from TheMovieDb (the API key of the settings page)")]
    public sealed class RemoteTrailers : IReturn<TrailerEntry[]>
    {
        public string Id { get; set; }
    }

    [Route("/Oppo/Remote/Picture", "GET", Summary = "The OPPO's picture settings: active picture mode, the adjustments of each mode, HDR rows")]
    public sealed class RemotePicture : IReturn<PictureResult>
    {
    }

    [Route("/Oppo/Remote/Picture", "POST", Summary = "Changes one picture setting: Kind = mode (Value 0-2), adjust (Profile 0-2, Item 0-5, Value), hdr, luminance, sdr or dv (Value = option)")]
    public sealed class RemotePictureSet : IReturn<RemoteActionResult>
    {
        public string Kind { get; set; }
        public int Profile { get; set; }
        public int Item { get; set; }
        public int Value { get; set; }
    }

    public sealed class PictureResult
    {
        public bool Ok { get; set; }
        public string Message { get; set; }
        public PictureState Picture { get; set; }
        public PictureAutoResult Auto { get; set; }
        /// <summary>Kind of picture of the film playing on the main player: dv, hdr, sdr, or null.</summary>
        public string NowKind { get; set; }
    }

    [Route("/Oppo/Remote/PictureAuto", "GET", Summary = "Automatic picture mode: on/off and the mode (0-2, -1 = leave it) for Dolby Vision, HDR and the other films")]
    public sealed class RemotePictureAuto : IReturn<PictureAutoResult>
    {
    }

    [Route("/Oppo/Remote/PictureAuto", "POST", Summary = "Saves the automatic picture mode (Room page)")]
    public sealed class RemotePictureAutoSet : IReturn<PictureAutoResult>
    {
        public bool Enabled { get; set; }
        public int Dv { get; set; }
        public int Hdr { get; set; }
        public int Sdr { get; set; }
    }

    public sealed class PictureAutoResult
    {
        /// <summary>The caller is an Emby administrator (only they can save this).</summary>
        public bool IsAdmin { get; set; }
        /// <summary>Set when the save was refused.</summary>
        public string Message { get; set; }
        public bool Enabled { get; set; }
        public int Dv { get; set; }
        public int Hdr { get; set; }
        public int Sdr { get; set; }
    }

    [Route("/Oppo/Remote/Seek", "POST", Summary = "Seeks to a time in the current title")]
    public sealed class RemoteSeek : IReturn<RemoteActionResult>
    {
        public double Seconds { get; set; }
    }

    public sealed class RemoteTrack
    {
        public int Index { get; set; }
        public string Name { get; set; }
        public bool Selected { get; set; }
    }

    public sealed class RemoteStateResult
    {
        internal RemoteStateResult Clone() => (RemoteStateResult)MemberwiseClone();
        /// <summary>Emby session of the OPPO (to start a movie on it), empty if the OPPO is not configured.</summary>
        public string SessionId { get; set; }
        public string DeviceName { get; set; }
        public bool Reachable { get; set; }
        /// <summary>#QPL state: PLAY, PAUSE, STOP, DISC MENU, HOME MENU…</summary>
        public string State { get; set; }
        public string Title { get; set; }
        public string ItemId { get; set; }
        public string ImageTag { get; set; }
        public double Position { get; set; }
        public double Duration { get; set; }
        public string Chapter { get; set; }
        public RemoteTrack[] Audio { get; set; }
        public RemoteTrack[] Subtitles { get; set; }
        /// <summary>What the OPPO actually outputs: picture (HDR + resolution), decoded audio, subtitles.</summary>
        public string OutputVideo { get; set; }
        /// <summary>The same picture, in parts, for the web remote's coloured labels (oppo-dv-mkv's vidinfo only), or null.</summary>
        public VidInfo.PictureParts OutputPicture { get; set; }
        /// <summary>The OPPO's picture mode (0-2) as last set or read by the plugin, or null if not known yet.</summary>
        public int? PictureMode { get; set; }
        public string OutputAudio { get; set; }
        public string OutputSubtitle { get; set; }
        /// <summary>Scheduled power-off time (UTC, ISO 8601), or null.</summary>
        public string SleepAt { get; set; }
        public bool SleepEndOfFilm { get; set; }
        /// <summary>True if home automation is set up (webhook, Unfolded Circle remote or Home Assistant).</summary>
        public bool HomeAutomation { get; set; }
        /// <summary>Amplifier volume and mute, or null if no amplifier is configured.</summary>
        public AmpState Amp { get; set; }
        /// <summary>"Movie without menus" plays the disc reduced to its main movie (DLNA with the mod): Dolby Vision kept.</summary>
        public bool MovieDisc { get; set; }
        /// <summary>The player's address is not set in the plugin's settings yet.</summary>
        public bool NotConfigured { get; set; }
        /// <summary>"203", "205" or null (unknown): read from the player (getmainfirmwareversion), cached for standby.</summary>
        public string Model { get; set; }
        /// <summary>The remote may offer "Restart the OPPO" (jailbroken player, restart over SSH allowed in the settings).</summary>
        public bool CanRestart { get; set; }
        /// <summary>The caller is an Emby administrator (restart and settings saves are for them only).</summary>
        public bool IsAdmin { get; set; }
        /// <summary>The film's sound goes to the TV (HDMI 1) instead of the amplifier (oppo-dv-mkv's vidinfo), or null.</summary>
        public SoundWatch.Alert SoundAlert { get; set; }
    }

    public sealed class RemoteActionResult
    {
        public bool Ok { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Web remote: a page (public, no data) and a small API restricted to signed-in Emby users,
    /// which drives the OPPO directly (port 23 and port 436). Texts returned to the client follow the
    /// request's Accept-Language (English by default, French).
    /// </summary>
    public sealed class OppoRemoteService : IService, IRequiresRequest
    {
        /// <summary>Allowed keys: only those of the remote control (OPPO IP protocol).</summary>
        private static readonly HashSet<string> AllowedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PON", "POF", "POW",
            "PLA", "PAU", "STP", "PRE", "NXT", "REV", "FWD",
            "NUP", "NDN", "NLT", "NRT", "SEL", "RET",
            "HOM", "OSD", "TTL", "MNU", "OPT", "PUP", "PDN",
            "RED", "GRN", "BLU", "YLW",
            "AUD", "SUB", "ANG", "ZOM", "RPT"
        };

        private static readonly HashSet<string> PlayingStates = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PLAY", "PAUSE", "FFWD", "FREV", "SFWD", "SREV", "STEP"
        };

        private readonly IJsonSerializer _json;
        private readonly ILogger _logger;
        private readonly IHttpResultFactory _resultFactory;
        private readonly ISessionManager _sessionManager;
        private readonly ILibraryManager _libraryManager;
        private readonly IItemRepository _itemRepository;

        private readonly IMediaEncoder _mediaEncoder;
        private readonly IApplicationPaths _paths;
        private readonly IAuthorizationContext _authContext;
        private readonly IUserManager _userManager;

        private bool IsAdmin => AdminAccess.IsAdmin(_authContext, _userManager, Request);

        public OppoRemoteService(IJsonSerializer json, ILogManager logManager, IHttpResultFactory resultFactory,
            ISessionManager sessionManager, ILibraryManager libraryManager, IItemRepository itemRepository,
            IMediaEncoder mediaEncoder, IApplicationPaths paths,
            IAuthorizationContext authContext, IUserManager userManager)
        {
            _authContext = authContext;
            _userManager = userManager;
            _mediaEncoder = mediaEncoder;
            _paths = paths;
            _itemRepository = itemRepository;
            _json = json;
            _logger = logManager.GetLogger("Oppo");
            _resultFactory = resultFactory;
            _sessionManager = sessionManager;
            _libraryManager = libraryManager;
        }

        public IRequest Request { get; set; }

        /// <summary>True if the client asked for French (Accept-Language).</summary>
        private bool Fr => L10n.IsFrench(Request);

        private OppoClient Oppo
        {
            get
            {
                string host = Plugin.Instance.Configuration.OppoAddress;
                if (string.IsNullOrWhiteSpace(host)) throw new ArgumentException(L10n.T(Fr, "OPPO address not set (OPPO page of the dashboard).", "Adresse de l'OPPO non renseignée (page OPPO du tableau de bord)."));
                return new OppoClient(host.Trim(), _json, _logger);
            }
        }

        // ---------------------------------------------------------------- Files

        private static readonly MethodInfo StreamResult = typeof(IHttpResultFactory).GetMethod("GetResult",
            new[] { typeof(IRequest), typeof(Stream), typeof(string), typeof(IDictionary<string, string>) })
            ?? throw new MissingMethodException("IHttpResultFactory.GetResult(IRequest, Stream, string, IDictionary)");

        private object Embedded(string name, string contentType) => Embedded(name, contentType, null);

        private object Embedded(string name, string contentType, Dictionary<string, string> extraHeaders)
        {
            var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Emby.Oppo.Remote." + name);
            if (stream == null) throw new FileNotFoundException(name);
            // Called through reflection: the other GetResult overloads use ReadOnlySpan/ReadOnlyMemory,
            // which netstandard2.0 lacks without the System.Memory package.
            return StreamResult.Invoke(_resultFactory, new object[] { Request, stream, contentType, Headers(extraHeaders) });
        }

        private static Dictionary<string, string> Headers(Dictionary<string, string> extra)
        {
            var headers = new Dictionary<string, string> { ["Cache-Control"] = "no-cache" };
            if (extra != null) foreach (var kv in extra) headers[kv.Key] = kv.Value;
            return headers;
        }

        // The service worker is served under …/Oppo/Remote/ but must cover the page …/Oppo/Remote.
        public object Get(RemoteServiceWorker request) => Embedded("sw.js", "application/javascript; charset=utf-8",
            new Dictionary<string, string> { ["Service-Worker-Allowed"] = "/" });

        public object Get(RemoteApk request) => Embedded("oppo.apk", "application/vnd.android.package-archive",
            new Dictionary<string, string> { ["Content-Disposition"] = "attachment; filename=\"OPPO.apk\"" });

        public object Get(RemoteHomeApk request) => Embedded("oppo-home.apk", "application/vnd.android.package-archive",
            new Dictionary<string, string> { ["Content-Disposition"] = "attachment; filename=\"OPPO-Home.apk\"" });

        public object Get(RemotePage request) => Embedded("remote.html", "text/html; charset=utf-8");

        public object Get(RemoteManifest request) => Embedded("manifest.json", "application/manifest+json");

        public object Get(RemoteIcon192 request) => Embedded("icon192.png", "image/png");

        public object Get(RemoteIcon512 request) => Embedded("icon512.png", "image/png");

        private static readonly HashSet<string> Fonts = new HashSet<string>(StringComparer.Ordinal)
            { "onest.woff2" };

        // Fonts change only with the plugin: cached for a year by the phone.
        public object Get(RemoteFont request)
        {
            if (request.Name == null || !Fonts.Contains(request.Name)) throw new FileNotFoundException(request.Name);
            return Embedded("fonts." + request.Name, "font/woff2", new Dictionary<string, string> { ["Cache-Control"] = "public, max-age=31536000, immutable" });
        }

        // ---------------------------------------------------------------- API

        // ---- One State computation shared by every open remote (0.29.0-beta5). Each remote polls every ~2 s and a
        // computation asks the player several things, some over IP control (one client at a time, through the
        // multiplexer): callers share the one in flight, and its result is reused for a short time.
        internal static readonly TimeSpan StateReuse = TimeSpan.FromMilliseconds(1500);
        internal static readonly TimeSpan SlowRefresh = TimeSpan.FromSeconds(10);

        /// <summary>After a command (key, seek, track, input): the next State must read the player again, not reuse a computation that began before it.</summary>
        internal static void InvalidateState()
        {
            lock (StateLock) StateEntries.Clear();
            SlowOutputs = null;
        }

        private static long NowMs() => System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency;

        private sealed class StateEntry { public Task<RemoteStateResult> Task; public long DoneAt = long.MaxValue; }
        private static readonly object StateLock = new object();
        private static readonly Dictionary<string, StateEntry> StateEntries = new Dictionary<string, StateEntry>();

        private sealed class SlowOutput { public string Key, Hdr, Qat, Qst; public DateTime At; }
        private static volatile SlowOutput SlowOutputsValue;
        private static SlowOutput SlowOutputs { get { return SlowOutputsValue; } set { SlowOutputsValue = value; } }

        public async Task<object> Get(RemoteState request)
        {
            bool tracks = request.Tracks, fr = Fr;
            string key = (tracks ? "t" : "n") + (fr ? "f" : "e");
            StateEntry entry;
            lock (StateLock)
            {
                if (!StateEntries.TryGetValue(key, out entry) || (entry.DoneAt != long.MaxValue && NowMs() - entry.DoneAt > (long)StateReuse.TotalMilliseconds))
                {
                    var fresh = new StateEntry();
                    fresh.Task = RunState(fresh, tracks);
                    StateEntries[key] = entry = fresh;
                }
            }
            var shared = await entry.Task.ConfigureAwait(false);
            var mine = shared.Clone();
            mine.IsAdmin = IsAdmin;
            return mine;
        }

        private async Task<RemoteStateResult> RunState(StateEntry entry, bool tracks)
        {
            try { return await Task.Run(() => ComputeState(tracks)).ConfigureAwait(false); }
            finally { entry.DoneAt = NowMs(); }
        }

        private async Task<RemoteStateResult> ComputeState(bool tracks)
        {
            int pictureMode = PictureSettings.CurrentMode;
            var result = new RemoteStateResult { CanRestart = Plugin.Instance.Configuration.SshRestart, PictureMode = pictureMode >= 0 ? pictureMode : (int?)null };
            // Not set up yet: the remote says where to set the player's address (it used to stay on
            // "Connecting…" with "Emby is not responding", the request failing; forum report, 2026-11-20).
            if (string.IsNullOrWhiteSpace(Plugin.Instance.Configuration.OppoAddress))
            {
                result.NotConfigured = true;
                result.DeviceName = Plugin.Instance.Configuration.DeviceName;
                return result;
            }
            var oppo = Oppo;
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
            {
                var ct = cts.Token;
                try
                {
                    result.State = await oppo.QueryPlayback(ct).ConfigureAwait(false);
                    result.Reachable = !string.IsNullOrEmpty(result.State);

                    // Emby's "OPPO" session: used to start a movie on it, and gives the current title.
                    var session = _sessionManager.Sessions.FirstOrDefault(s =>
                        string.Equals(s.Client, "OPPO", StringComparison.Ordinal) && s.SessionControllers.OfType<OppoSessionController>().Any(c => c.IsMain));
                    result.SessionId = session?.Id;
                    result.DeviceName = Plugin.Instance.Configuration.DeviceName;
                    result.SleepAt = SleepTimer.At?.ToString("o", CultureInfo.InvariantCulture);
                    result.SleepEndOfFilm = SleepTimer.EndOfFilm;
                    var config = Plugin.Instance.Configuration;
                    result.MovieDisc = config.DlnaDiscImages;
                    result.Model = result.Reachable ? await oppo.GetModel(ct).ConfigureAwait(false) : OppoClient.CachedModel(oppo.Host);
                    result.HomeAutomation = !string.IsNullOrWhiteSpace(config.WebhookUrl) || !string.IsNullOrWhiteSpace(config.RemoteAddress) || Amplifier.Configured;
                    var amp = Amplifier.GetState(_json, _logger);
                    var now = session?.NowPlayingItem;
                    if (now != null)
                    {
                        result.Title = now.Name;
                        result.ItemId = now.Id;
                        if (now.ImageTags != null && now.ImageTags.TryGetValue(ImageType.Primary, out var tag)) result.ImageTag = tag;
                    }

                    // Back on the home menu (or stopped): the next film gets its own decoder values.
                    if (result.Reachable && (result.State == "HOME MENU" || result.State == "STOP" || result.State == "NO DISC" || result.State == "MEDIA CENTER"))
                    {
                        DecoderInfo.Reset();
                        SoundWatch.Reset();
                    }
                    if (result.Reachable && PlayingStates.Contains(result.State))
                    {
                        var status = await oppo.GetStatus(ct).ConfigureAwait(false);
                        // Also when the film was not started from Emby (a disc, the player's own menus): at most every 9 s.
                        if (result.State == "PLAY" && status.Duration.TotalSeconds > 300 && status.Position.TotalSeconds > 20)
                            await SoundWatch.Check(oppo.Host, result.Title, _json, _logger, ct).ConfigureAwait(false);
                        result.SoundAlert = SoundWatch.Current;
                        result.Position = status.Position.TotalSeconds;
                        result.Duration = status.Duration.TotalSeconds;
                        result.Chapter = OppoSessionController.MainMovieChapter(status.Position.TotalSeconds) ?? await oppo.QueryChapter(ct).ConfigureAwait(false);
                        // #QHS / #QAT / #QST only during the film itself (a title of more than 5 minutes, playback
                        // started), like the Oppo driver of the remote: on a disc menu or a short title the OPPO does
                        // not answer #QHS, each unanswered query holds the oppo-multiplexer 10 s, and the player then
                        // stops answering IP control for a while (seen on a UHD ISO menu: the web remote's STOP was lost).
                        // Not in the first 90 s either: 18 s into a movie disc started without menus, #QHS got no answer
                        // and the OPPO then refused IP control until it was switched off (2026-11-20).
                        // Only what the OPPO itself reports. Picture: a file's size and frame rate from the HTTP interface
                        // (it does not hold the IP-control link); for a disc, what the decoder wrote in the player's log
                        // when the film started (SSH, jailbroken player), else an UVO announcement caught in an answer.
                        // Bit depth and the source's HDR from the decoder too; the output's HDR from #QHS after 90 s.
                        string picture = null;
                        var decoded = DecoderInfo.Current;
                        // oppo-dv-mkv's vidinfo (jailbroken player): what the player decodes and sends out, from the
                        // driver's own status, from the start of the film; the source's HDR and its conversion included.
                        string vidPicture = tracks ? VidInfo.Picture(await VidInfo.Get(oppo.Host, _json, _logger, ct).ConfigureAwait(false), Fr) : null;
                        if (vidPicture != null)
                        {
                            result.OutputVideo = vidPicture;
                            result.OutputPicture = VidInfo.Parts(await VidInfo.Get(oppo.Host, _json, _logger, ct).ConfigureAwait(false));
                        }
                        else if (tracks)
                        {
                            picture = await oppo.GetVideoFormat(Fr, ct).ConfigureAwait(false);
                            if (decoded == null) DecoderInfo.Capture(oppo.Host, _logger, true);
                            if (picture == null && decoded != null) picture = DecoderInfo.Picture(decoded, Fr);
                            if (picture == null && OppoClient.Events.TryGetValue("UVO", out var uvo)) picture = VideoOutLabel(uvo, Fr);
                            if (picture != null && decoded != null && decoded.Bits >= 10) picture += " · " + decoded.Bits + L10n.T(Fr, "-bit", " bits");
                            if (picture != null) result.OutputVideo = picture;
                        }
                        // From the start of the film, without the IP queries that a disc may leave unanswered: the
                        // sound track the OPPO's own audio menu has selected (HTTP, e.g. "1/2 Français DTS-HD MA 5.1"), and
                        // its Dolby Vision output as its decoder logged it. #QHS / #QAT / #QST after 90 s, as before.
                        List<OppoClient.TrackEntry> audioMenu = tracks ? await oppo.GetTrackMenu(true, ct).ConfigureAwait(false) : null;
                        string menuAudio = audioMenu?.FirstOrDefault(t => t.selected)?.name;
                        menuAudio = menuAudio == null ? null : System.Text.RegularExpressions.Regex.Replace(menuAudio, @"^\s*\d+/\d+\s*", "").Trim();
                        if (string.IsNullOrEmpty(menuAudio)) menuAudio = null;     // a file's tracks have no name ("2/5")
                        menuAudio = AudioFormatOnly(menuAudio);                     // the signal, not the language (user's choice)
                        if (tracks && !(status.Duration.TotalSeconds > 300 && status.Position.TotalSeconds > 90))
                        {
                            string early = decoded == null ? null : decoded.SourceHdr == "Dolby Vision" ? "Dolby Vision"
                                : decoded.ToDolbyVision ? (decoded.SourceHdr != null ? decoded.SourceHdr + " → Dolby Vision" : "Dolby Vision") : null;
                            string video = string.Join(" · ", new[] { picture, early }.Where(x => !string.IsNullOrEmpty(x)));
                            if (video.Length > 0 && vidPicture == null) result.OutputVideo = video;
                            if (menuAudio != null) result.OutputAudio = menuAudio;
                        }
                        if (tracks && status.Duration.TotalSeconds > 300 && status.Position.TotalSeconds > 90)
                        {
                            bool fr = Fr;
                            // #QHS / #QAT / #QST are IP-control queries: asked again after 10 s, or when the title or the chapter changes.
                            // The raw replies are cached (language-independent); labels are made after, in the caller's language.
                            string slowKey = oppo.Host + "|" + result.ItemId + "|" + result.Title + "|" + result.Chapter + "|" + (vidPicture == null) + "|" + (menuAudio ?? "");
                            var slow = SlowOutputs;
                            if (slow == null || slow.Key != slowKey || DateTime.UtcNow - slow.At >= SlowRefresh)
                            {
                                slow = new SlowOutput { Key = slowKey, At = DateTime.UtcNow };
                                if (vidPicture == null) slow.Hdr = Value(await oppo.Command("QHS", ct).ConfigureAwait(false), "QHS");
                                if (menuAudio == null) slow.Qat = Value(await oppo.Command("QAT", ct).ConfigureAwait(false), "QAT");
                                slow.Qst = Value(await oppo.Command("QST", ct).ConfigureAwait(false), "QST");
                                SlowOutputs = slow;
                            }
                            if (vidPicture == null)
                            {
                                string output = HdrLabel(slow.Hdr);
                                // "HDR10 → Dolby Vision" when the player converts the source (its "Dolby Vision" HDR setting).
                                // An HDR10 or SDR source sent out in Dolby Vision: the player converts it.
                                if ((decoded?.SourceHdr == "HDR10" || decoded?.SourceHdr == "SDR") && output == "Dolby Vision") output = decoded.SourceHdr + " → " + output;
                                result.OutputVideo = string.Join(" · ", new[] { picture, output }.Where(x => !string.IsNullOrEmpty(x)));
                            }
                            result.OutputAudio = menuAudio ?? TrackLabel(slow.Qat, true, fr, false);
                            result.OutputSubtitle = TrackLabel(slow.Qst, false, fr);
                        }
                        // Without vidinfo: the same coloured labels, read back from the line (0.25.0-beta6)
                        if (vidPicture == null && result.OutputVideo != null) result.OutputPicture = VidInfo.PartsFromText(result.OutputVideo);
                        if (tracks)
                        {
                            result.Audio = (audioMenu ?? new List<OppoClient.TrackEntry>())
                                .Select(t => new RemoteTrack { Index = t.index, Name = t.name, Selected = t.selected }).ToArray();
                            result.Subtitles = (await oppo.GetTrackMenu(false, ct).ConfigureAwait(false))
                                .Select(t => new RemoteTrack { Index = t.index, Name = t.name, Selected = t.selected }).ToArray();
                            // Main movie played as a file: the OPPO lists its tracks without languages ("2/5"); they
                            // are in the same order as Emby's (the disc's), so Emby's names are used.
                            if (OppoSessionController.MainMovieChapters != null && now != null)
                                NameTracksFromEmby(now.Id, result.Audio, result.Subtitles, Fr);
                        }
                    }
                    result.Amp = await amp.ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cts.IsCancellationRequested)
                {
                    // The player did not answer within 15 s: what is known so far (unreachable if #QPL got no answer).
                    _logger.Debug("OPPO: state query timed out after {0} s", 15);
                }
            }
            return result;
        }

        public async Task<object> Get(RemoteAmp request) =>
            await Amplifier.GetState(_json, _logger).ConfigureAwait(false) ?? new AmpState();

        public async Task<object> Post(RemoteAmpAction request)
        {
            if (!await Amplifier.Act(request.Action, request.Level, Math.Max(1, Math.Min(10, request.Steps)), _json, _logger).ConfigureAwait(false))
                throw new ArgumentException(L10n.T(Fr, "The amplifier did not respond (Home Assistant).", "L'ampli ne répond pas (Home Assistant)."));
            // Give the receiver a moment to apply the change before reading it back.
            await Task.Delay(250).ConfigureAwait(false);
            return await Amplifier.GetState(_json, _logger, true).ConfigureAwait(false) ?? new AmpState();
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<long, (DateTime At, RemoteBadge Badge)> BadgeCache =
            new System.Collections.Concurrent.ConcurrentDictionary<long, (DateTime, RemoteBadge)>();

        // Badge values (4K, 1080p, DV, HDR10…) are language-neutral, so the cache is shared by all languages.
        public object Get(RemoteBadges request)
        {
            var result = new List<RemoteBadge>();
            foreach (var raw in (request.Ids ?? "").Split(',').Take(200))
            {
                if (!long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id)) continue;
                if (BadgeCache.TryGetValue(id, out var hit) && DateTime.UtcNow - hit.At < TimeSpan.FromMinutes(30)) { result.Add(hit.Badge); continue; }
                var badge = new RemoteBadge { Id = raw.Trim() };
                var video = _itemRepository.GetMediaStreams(new MediaStreamQuery { ItemId = id }, CancellationToken.None)
                                           .FirstOrDefault(s => s.Type == MediaStreamType.Video && !s.IsExternal);
                if (video != null)
                {
                    int w = video.Width ?? 0, h = video.Height ?? 0;
                    badge.Resolution = w >= 3800 || h >= 2100 ? "4K" : w >= 1900 || h >= 1000 ? "1080p" : w >= 1200 || h >= 700 ? "720p" : h > 0 ? "SD" : null;
                    switch (video.ExtendedVideoType)
                    {
                        case ExtendedVideoTypes.DolbyVision: badge.Hdr = "DV"; break;
                        case ExtendedVideoTypes.Hdr10Plus: badge.Hdr = "HDR10+"; break;
                        case ExtendedVideoTypes.Hdr10: badge.Hdr = "HDR10"; break;
                        case ExtendedVideoTypes.HyperLogGamma: badge.Hdr = "HLG"; break;
                    }
                }
                badge.Is3D = _libraryManager.GetItemById(id) is Video movie && movie.Video3DFormat.HasValue;
                BadgeCache[id] = (DateTime.UtcNow, badge);
                result.Add(badge);
            }
            return result.ToArray();
        }

        /// <summary>
        /// Movie session: powers the OPPO on and notifies home automation ("seance_on": TV on the player's
        /// input, amplifier on), or the reverse ("seance_off", then the OPPO is powered off).
        /// </summary>
        public async Task<object> Post(RemoteSeance request)
        {
            try { return await DoRemoteSeance(request).ConfigureAwait(false); }
            finally { InvalidateState(); }
        }

        private async Task<object> DoRemoteSeance(RemoteSeance request)
        {
            var oppo = Oppo;
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                if (request.On) _ = TvPower.TurnOn(_logger);
                if (request.On) { try { await oppo.PowerOn(cts.Token).ConfigureAwait(false); } catch (Exception ex) { _logger.Info("OPPO: could not power on ({0})", ex.Message); } }
                bool notified = await Webhook(request.On ? "seance_on" : "seance_off").ConfigureAwait(false);
                if (!request.On) { try { await oppo.Command("POF", cts.Token).ConfigureAwait(false); } catch (Exception ex) { _logger.Info("OPPO: could not power off ({0})", ex.Message); } }
                _logger.Info("OPPO: movie session {0} (home automation {1})", request.On ? "start" : "end", notified ? "notified" : "not configured or unreachable");
                return new RemoteActionResult
                {
                    Ok = true,
                    Message = notified ? null : L10n.T(Fr,
                        "Home automation not notified (webhook address missing or unreachable): only the OPPO was controlled.",
                        "Domotique non prévenue (adresse du webhook absente ou injoignable) : seul l'OPPO a été piloté.")
                };
            }
        }

        private async Task<bool> Webhook(string evt)
        {
            string url = Plugin.Instance.Configuration.WebhookUrl;
            if (string.IsNullOrWhiteSpace(url)) return false;
            try
            {
                var request = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
                request.Method = "POST";
                request.ContentType = "application/json";
                request.Timeout = 5000;
                var body = System.Text.Encoding.UTF8.GetBytes(_json.SerializeToString(new Dictionary<string, string> { ["event"] = evt, ["title"] = "" }));
                using (var s = await request.GetRequestStreamAsync().ConfigureAwait(false))
                    await s.WriteAsync(body, 0, body.Length).ConfigureAwait(false);
                using (await request.GetResponseAsync().ConfigureAwait(false)) { }
                return true;
            }
            catch (Exception ex)
            {
                _logger.Info("OPPO: home-automation webhook unreachable ({0})", ex.Message);
                return false;
            }
        }

        private BaseItem Resolve(string idText, string mediaSourceId)
        {
            if (!long.TryParse(idText, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id)) return null;
            var item = _libraryManager.GetItemById(id);
            if (item != null && !string.IsNullOrEmpty(mediaSourceId))
                item = _libraryManager.GetItemById(item.InternalId.ToString(CultureInfo.InvariantCulture), mediaSourceId) ?? item;
            return item;
        }

        private Chapters ChapterSource => new Chapters(_itemRepository, _logger, _mediaEncoder.EncoderPath, _paths.CachePath);

        public object Get(RemoteChapters request)
        {
            var item = Resolve(request.Id, request.MediaSourceId);
            if (item == null) return Array.Empty<ChapterEntry>();
            ThumbToken.Init(_paths.CachePath);
            var list = ChapterSource.List(item, Fr);
            var now = DateTime.UtcNow;
            foreach (var c in list) c.Token = ThumbToken.Make(request.Id, c.Index, now);
            return list.ToArray();
        }

        // ---------------------------------------------------------------- Input (measured on a UDP-205, 2026-11-23:
        // "#QIS" answers "OK 0 BD-PLAYER"; "#SIS n" answers "OK n NAME" and switches at once; in standby only #QPW answers)

        private static readonly System.Text.RegularExpressions.Regex SourceAnswer =
            new System.Text.RegularExpressions.Regex(@"OK\s+(\d)\s+([A-Z0-9-]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        private async Task<SourceState> ReadSource(CancellationToken ct)
        {
            string power = await Oppo.Command("QPW", ct).ConfigureAwait(false);
            if (power.IndexOf("OFF", StringComparison.OrdinalIgnoreCase) >= 0) return new SourceState { Ok = true, Standby = true };
            var m = SourceAnswer.Match(await Oppo.Command("QIS", ct).ConfigureAwait(false));
            return m.Success ? new SourceState { Ok = true, Id = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Name = m.Groups[2].Value }
                             : new SourceState { Message = L10n.T(Fr, "The OPPO did not say its input", "L'OPPO n'a pas indiqué son entrée") };
        }

        public async Task<object> Get(RemoteSource request)
        {
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                try { return await ReadSource(cts.Token).ConfigureAwait(false); }
                catch (Exception ex) when (!(ex is OperationCanceledException)) { return new SourceState { Message = L10n.T(Fr, "The OPPO is not responding", "L'OPPO ne répond pas") }; }
            }
        }

        public async Task<object> Post(RemoteSourceSet request)
        {
            try { return await DoRemoteSourceSet(request).ConfigureAwait(false); }
            finally { InvalidateState(); }
        }

        private async Task<object> DoRemoteSourceSet(RemoteSourceSet request)
        {
            if (request.Id < 0 || request.Id > 6) return new SourceState { Message = L10n.T(Fr, "Unknown input", "Entrée inconnue") };
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
            {
                try
                {
                    var now = await ReadSource(cts.Token).ConfigureAwait(false);
                    if (now.Standby) return new SourceState { Standby = true, Message = L10n.T(Fr, "The OPPO is in standby: turn it on first.", "L'OPPO est en veille : allume-le d'abord.") };
                    if (now.Id == request.Id) return now;
                    if (now.Id == 0)
                    {
                        // Leaving its own player: what plays is stopped like the STOP key (never the DLNA renderer's Stop:
                        // a disc image served over DLNA stops normally with IP control).
                        string state = await Oppo.Command("QPL", cts.Token).ConfigureAwait(false);
                        if (System.Text.RegularExpressions.Regex.IsMatch(state, "PLAY|PAUSE|FFWD|FREV|SFWD|SREV|STEP|LOADING|DISC MENU", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                        {
                            await Oppo.Command("STP", cts.Token).ConfigureAwait(false);
                            await Task.Delay(2000, cts.Token).ConfigureAwait(false);
                        }
                    }
                    var m = SourceAnswer.Match(await Oppo.Command("SIS", cts.Token, request.Id.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false));
                    _logger.Info("OPPO: web remote, input {0}: {1}", request.Id, m.Success ? m.Groups[2].Value : "refused");
                    return m.Success ? new SourceState { Ok = true, Id = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Name = m.Groups[2].Value }
                                     : new SourceState { Message = L10n.T(Fr, "The OPPO refused the input", "L'OPPO a refusé l'entrée") };
                }
                catch (Exception ex) when (!(ex is OperationCanceledException)) { return new SourceState { Message = L10n.T(Fr, "The OPPO is not responding", "L'OPPO ne répond pas") }; }
            }
        }

        public async Task<object> Get(RemoteTrailers request) =>
            await FrenchTrailers.Get(Resolve(request.Id, null), _json, _logger).ConfigureAwait(false);

        public async Task<object> Get(RemoteAudioExtras request)
        {
            var item = Resolve(request.Id, request.MediaSourceId);
            if (item == null) return Array.Empty<AudioExtra>();
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90)))
                return await new AudioExtras(_itemRepository, _json, _logger, _mediaEncoder.EncoderPath, _paths.CachePath).Get(item, cts.Token).ConfigureAwait(false);
        }

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (DateTime At, string[] Ids)> AudioFilterCache =
            new System.Collections.Concurrent.ConcurrentDictionary<string, (DateTime, string[])>();

        /// <summary>
        /// Titles with at least one audio track of the kind, whatever its language. TrueHD, DTS-HD MA and 7.1 come
        /// from Emby's streams; Atmos and DTS:X from the plugin's analysis (title pages and the scheduled task).
        /// </summary>
        public object Get(RemoteAudioFilter request)
        {
            string kind = (request.Kind ?? "").Trim().ToLowerInvariant();
            if (AudioFilterCache.TryGetValue(kind, out var hit) && DateTime.UtcNow - hit.At < TimeSpan.FromMinutes(5)) return hit.Ids;
#pragma warning disable CS0618
            var extras = new AudioExtras(_itemRepository, _json, _logger, _mediaEncoder.EncoderPath, _paths.CachePath);
#pragma warning restore CS0618
            var ids = new List<string>();
            foreach (var video in _libraryManager.GetItemList(new InternalItemsQuery { IncludeItemTypes = new[] { "Movie", "MusicVideo" }, Recursive = true }))
            {
                var audio = _itemRepository.GetMediaStreams(new MediaStreamQuery { ItemId = video.InternalId }, CancellationToken.None)
                    .Where(x => x.Type == MediaStreamType.Audio).ToList();
                if (audio.Count == 0) continue;
                bool match;
                switch (kind)
                {
                    case "truehd": match = audio.Any(x => string.Equals(x.Codec, "truehd", StringComparison.OrdinalIgnoreCase)); break;
                    case "dtshdma": match = audio.Any(x => (x.Codec ?? "").StartsWith("dts", StringComparison.OrdinalIgnoreCase) && ((x.Profile ?? "").IndexOf("MA", StringComparison.Ordinal) >= 0 || (x.Profile ?? "").IndexOf("DTS:X", StringComparison.Ordinal) >= 0)); break;
                    case "71": match = audio.Any(x => (x.Channels ?? 0) >= 8); break;
                    default:
                        var found = extras.Peek(video);
                        match = found != null && (kind == "atmos" ? found.Any(x => x.Atmos) : kind == "dtsx" ? found.Any(x => x.DtsX) : found.Any(x => x.Atmos || x.DtsX));
                        break;
                }
                if (match) ids.Add(video.InternalId.ToString(CultureInfo.InvariantCulture));
            }
            var result = ids.ToArray();
            AudioFilterCache[kind] = (DateTime.UtcNow, result);
            return result;
        }

        public async Task<object> Post(RemoteRestart request)
        {
            if (!IsAdmin) return new RemoteActionResult { Ok = false, Message = AdminAccess.Refusal(Fr) };
            var (ok, message) = await PlayerRestart.Start(Oppo, Plugin.Instance.Configuration.OppoAddress.Trim(), _logger, Fr).ConfigureAwait(false);
            return new RemoteActionResult { Ok = ok, Message = message };
        }

        public object Post(RemoteMainMovie request)
        {
            var item = Resolve(request.Id, request.MediaSourceId);
            if (item == null) throw new FileNotFoundException("Unknown movie");
            OppoSessionController.RequestMainMovie(item.InternalId);
            if (!string.IsNullOrEmpty(request.Id) && long.TryParse(request.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) && id != item.InternalId)
                OppoSessionController.RequestMainMovie(id);   // the play request names the main item
            return new RemoteActionResult { Ok = true };
        }

        public async Task<object> Get(RemoteChapterImage request)
        {
            ThumbToken.Init(_paths.CachePath);
            if (!ThumbToken.Check(request.Token, request.Id, request.Index, DateTime.UtcNow))
                throw new UnauthorizedAccessException("Thumbnail link expired: reload the remote");
            var item = Resolve(request.Id, request.MediaSourceId);
            if (item == null) throw new FileNotFoundException("Unknown movie");
            string file;
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60)))
                file = await ChapterSource.Image(item, request.Index, cts.Token).ConfigureAwait(false);
            if (file == null) throw new FileNotFoundException("Thumbnail unavailable");
            var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            return StreamResult.Invoke(_resultFactory, new object[] { Request, stream, "image/jpeg", new Dictionary<string, string> { ["Cache-Control"] = "public, max-age=604800" } });
        }

        public object Post(RemoteSleep request)
        {
            SleepTimer.Set(request.Minutes, SeanceOff);
            _logger.Info("OPPO: sleep timer {0}", request.Minutes == 0 ? "cancelled" : request.Minutes < 0 ? "at the end of the movie" : "in " + request.Minutes + " min");
            return new RemoteActionResult { Ok = true };
        }

        /// <summary>End of the movie session: home automation (TV, amplifier), then the OPPO is powered off.</summary>
        private async Task SeanceOff()
        {
            await Webhook("seance_off").ConfigureAwait(false);
            try
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15)))
                    await Oppo.Command("POF", cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) { _logger.Info("OPPO: could not power off ({0})", ex.Message); }
            _logger.Info("OPPO: sleep timer fired ({0})", DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture));
        }

        public object Get(RemoteFormat request)
        {
            if (!long.TryParse(request.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id)) return new FormatInfo();
            var item = _libraryManager.GetItemById(id);
            if (item == null) return new FormatInfo();
            if (!string.IsNullOrEmpty(request.MediaSourceId))
                item = _libraryManager.GetItemById(item.InternalId.ToString(CultureInfo.InvariantCulture), request.MediaSourceId) ?? item;
            var format = DiscFormat.Detect(item.Path, Fr);
            if (format == null) return new FormatInfo();
            // A copy: Detect returns cached objects.
            return new FormatInfo { Kind = format.Kind, Label = format.Label, MovieDisc = Plugin.Instance.Configuration.DlnaDiscImages };
        }

        // ---------------------------------------------------------------- OPPO output information

        private static string Value(string answer, string code)
        {
            string prefix = "@" + code + " OK ";
            return answer != null && answer.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? answer.Substring(prefix.Length).Trim() : null;
        }

        private static string HdrLabel(string v)
        {
            switch ((v ?? "").ToUpperInvariant())
            {
                case "": return null;
                case "DOV": case "DV": case "DOLBY VISION": return "Dolby Vision";
                case "HDR": case "HDR10": return "HDR10";
                case "HDR10+": case "HDR10P": case "HDR10PLUS": return "HDR10+";
                case "HLG": return "HLG";
                case "SDR": return "SDR";
                default: return v;
            }
        }

        /// <summary>
        /// Output resolution from the player's UVO message, "source output" ("_1080P24 UHD24" → "4K 24 fps", "4K 24 i/s" in
        /// French); a single value is taken as the output. "OTHER": unknown.
        /// </summary>
        private static string VideoOutLabel(string v, bool fr)
        {
            if (string.IsNullOrEmpty(v)) return null;
            var tokens = v.Replace('_', ' ').Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return null;
            v = tokens[tokens.Length - 1];
            if (string.Equals(v, "OTHER", StringComparison.OrdinalIgnoreCase)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(v.ToUpperInvariant(), @"^(UHD|4K|\d{3,4}[PI]?)(\d{2,3})?$");
            if (!m.Success) return v;
            string res = m.Groups[1].Value == "UHD" || m.Groups[1].Value == "4K" ? "4K" : m.Groups[1].Value.ToLowerInvariant();
            return m.Groups[2].Success ? res + " " + m.Groups[2].Value + L10n.T(fr, " fps", " i/s") : res;
        }

        private static readonly Dictionary<string, string> Codecs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["DD"] = "Dolby Digital", ["DDP"] = "Dolby Digital Plus", ["DD+"] = "Dolby Digital Plus", ["EAC3"] = "Dolby Digital Plus",
            ["TRUEHD"] = "Dolby TrueHD", ["TRUE-HD"] = "Dolby TrueHD", ["ATMOS"] = "Dolby Atmos", ["DTS"] = "DTS", ["DTS-HD"] = "DTS-HD",
            ["DTSHD"] = "DTS-HD", ["DTS-HDMA"] = "DTS-HD MA", ["DTSHDMA"] = "DTS-HD MA", ["DTS-HRA"] = "DTS-HD HRA", ["DTSX"] = "DTS:X",
            ["DTS-X"] = "DTS:X", ["DTS:X"] = "DTS:X", ["LPCM"] = "PCM", ["PCM"] = "PCM", ["MPEG"] = "MPEG", ["AAC"] = "AAC", ["MP3"] = "MP3",
            ["FLAC"] = "FLAC"
        };

        // Keys are the language names the OPPO reports (device tokens, matched as is); values are the
        // French names. In English the OPPO's own name is shown.
        /// <summary>Replaces the OPPO track names (position only) with Emby's: "1/5 French · Dolby Digital 5.1".</summary>
        private void NameTracksFromEmby(string itemId, RemoteTrack[] audio, RemoteTrack[] subtitles, bool fr)
        {
            try
            {
                var item = Resolve(itemId, null);
                if (item == null) return;
                var streams = _itemRepository.GetMediaStreams(new MediaStreamQuery { ItemId = item.InternalId }, CancellationToken.None)
                    .Where(x => !x.IsExternal).OrderBy(x => x.Index).ToList();
                var embyAudio = streams.Where(x => x.Type == MediaStreamType.Audio).ToList();
                var embySubs = streams.Where(x => x.Type == MediaStreamType.Subtitle).ToList();
                // OPPO audio tracks are numbered from 1; subtitles have 0 = Off, then 1, 2…
                if (audio != null && audio.Length == embyAudio.Count)
                    foreach (var t in audio)
                        if (t.Index >= 1 && t.Index <= embyAudio.Count)
                            t.Name = t.Index + "/" + audio.Length + " " + StreamLabel(embyAudio[t.Index - 1], true, fr);
                int subCount = subtitles == null ? 0 : subtitles.Count(t => t.Index > 0);
                if (subtitles != null && subCount == embySubs.Count)
                    foreach (var t in subtitles)
                        if (t.Index >= 1 && t.Index <= embySubs.Count)
                            t.Name = t.Index + "/" + subCount + " " + StreamLabel(embySubs[t.Index - 1], false, fr);
            }
            catch (Exception ex)
            {
                _logger.Debug("OPPO: track names from Emby failed: {0}", ex.Message);
            }
        }

        private static string StreamLabel(MediaStream stream, bool audio, bool fr)
        {
            string lang = stream.DisplayLanguage;
            if (string.IsNullOrWhiteSpace(lang)) lang = stream.Language ?? "";
            if (fr && FrenchLanguages.TryGetValue(lang, out var l)) lang = l;
            var parts = new List<string>();
            if (lang.Length > 0) parts.Add(lang);
            if (audio)
            {
                string codec = (stream.Codec ?? "").ToLowerInvariant();
                string name = codec == "truehd" ? "Dolby TrueHD" : codec == "ac3" ? "Dolby Digital" : codec == "eac3" ? "Dolby Digital Plus"
                    : codec == "dts" ? (string.IsNullOrEmpty(stream.Profile) ? "DTS" : stream.Profile)
                    : codec.StartsWith("pcm", StringComparison.Ordinal) ? "PCM" : codec.ToUpperInvariant();
                if (!string.IsNullOrEmpty(stream.ChannelLayout)) name += " " + stream.ChannelLayout.Replace("(side)", "").Trim();
                else if (stream.Channels.HasValue) name += " " + (stream.Channels.Value >= 6 ? (stream.Channels.Value - 1) + ".1" : stream.Channels.Value + ".0");
                parts.Add(name);
            }
            else if (stream.IsForced) parts.Add(L10n.T(fr, "forced", "forcés"));
            return parts.Count > 0 ? string.Join(" · ", parts) : L10n.T(fr, "Track", "Piste");
        }

        private static readonly Dictionary<string, string> FrenchLanguages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["French"] = "Français", ["English"] = "Anglais", ["German"] = "Allemand", ["Spanish"] = "Espagnol", ["Italian"] = "Italien",
            ["Japanese"] = "Japonais", ["Dutch"] = "Néerlandais", ["Portuguese"] = "Portugais", ["Russian"] = "Russe", ["Chinese"] = "Chinois",
            ["Korean"] = "Coréen", ["Polish"] = "Polonais", ["Swedish"] = "Suédois", ["Danish"] = "Danois", ["Norwegian"] = "Norvégien",
            ["Finnish"] = "Finnois", ["Czech"] = "Tchèque", ["Hungarian"] = "Hongrois", ["Turkish"] = "Turc", ["Greek"] = "Grec",
            ["Thai"] = "Thaï", ["Hebrew"] = "Hébreu", ["Arabic"] = "Arabe", ["Other"] = "Autre", ["Unknown"] = "Inconnue"
        };

        /// <summary>
        /// "DD 3/3 French" → "Dolby Digital · French · track 3/3" (French: "Dolby Digital · Français · piste 3/3");
        /// "Subtitle off" → "None" ("Aucun").
        /// </summary>
        /// <summary>
        /// "Français Dolby Digital 5.1" → "Dolby Digital 5.1": the OPPO line shows the sound format, not the track's
        /// language (the user's choice, 2026-11-24). A name without a known format word is kept as it is.
        /// </summary>
        internal static string AudioFormatOnly(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return name;
            var m = System.Text.RegularExpressions.Regex.Match(name,
                @"\b(Dolby|DTS|TrueHD|True-HD|Atmos|LPCM|PCM|AC-?3|E-?AC-?3|DD\+?|DDP|AAC|MPEG|MP2|MP3|FLAC|DSD|Opus|Vorbis|WMA|ALAC)\b",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return m.Success && m.Index > 0 ? name.Substring(m.Index).Trim() : name.Trim();
        }

        private static string TrackLabel(string v, bool audio, bool fr, bool withLanguage = true)
        {
            if (string.IsNullOrWhiteSpace(v)) return null;
            if (v.IndexOf("off", StringComparison.OrdinalIgnoreCase) >= 0 && !audio) return L10n.T(fr, "None", "Aucun");
            var m = System.Text.RegularExpressions.Regex.Match(v, @"^(.*?)\s*(\d+/\d+)\s*(.*)$");
            if (!m.Success) return v;
            string kind = m.Groups[1].Value.Trim(), track = m.Groups[2].Value, lang = m.Groups[3].Value.Trim();
            var parts = new List<string>();
            if (audio && kind.Length > 0)
                parts.Add(string.Join(" ", kind.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(t => Codecs.TryGetValue(t, out var c) ? c : t)));
            if (lang.Length > 0 && withLanguage) parts.Add(fr && FrenchLanguages.TryGetValue(lang, out var l) ? l : lang);
            parts.Add(L10n.T(fr, "track ", "piste ") + track);
            return string.Join(" · ", parts);
        }

        public async Task<object> Post(RemoteKey request)
        {
            try { return await DoRemoteKey(request).ConfigureAwait(false); }
            finally { InvalidateState(); }
        }

        private async Task<object> DoRemoteKey(RemoteKey request)
        {
            string code = (request.Code ?? "").Trim().ToUpperInvariant();
            if (!AllowedKeys.Contains(code)) return new RemoteActionResult { Message = L10n.T(Fr, "Unknown key: ", "Touche inconnue : ") + code };
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(code == "PON" ? 15 : 10)))
            {
                if ((code == "NXT" || code == "PRE") && await OppoSessionController.JumpChapter(Oppo, code == "NXT", cts.Token).ConfigureAwait(false))
                    return new RemoteActionResult { Ok = true };   // main movie without menus: chapters by time
                string answer = await Oppo.Command(code, cts.Token).ConfigureAwait(false);
                bool ok = answer.IndexOf(" OK", StringComparison.OrdinalIgnoreCase) >= 0;
                _logger.Debug("OPPO: web remote #{0} → {1}", code, answer);
                return new RemoteActionResult { Ok = ok, Message = ok ? null : (string.IsNullOrEmpty(answer) ? L10n.T(Fr, "The OPPO is not responding", "L'OPPO ne répond pas") : answer) };
            }
        }

        public async Task<object> Post(RemoteAudio request)
        {
            try { return await DoRemoteAudio(request).ConfigureAwait(false); }
            finally { InvalidateState(); }
        }

        private async Task<object> DoRemoteAudio(RemoteAudio request)
        {
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                bool ok = await Oppo.SelectAudio(request.Index, cts.Token).ConfigureAwait(false);
                _logger.Info("OPPO: web remote, audio track #{0}: {1}", request.Index, ok ? "OK" : "refused");
                return new RemoteActionResult { Ok = ok, Message = ok ? null : L10n.T(Fr, "The OPPO refused the track", "L'OPPO a refusé la piste") };
            }
        }

        public async Task<object> Post(RemoteSubtitle request)
        {
            try { return await DoRemoteSubtitle(request).ConfigureAwait(false); }
            finally { InvalidateState(); }
        }

        private async Task<object> DoRemoteSubtitle(RemoteSubtitle request)
        {
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                bool ok = await Oppo.SelectSubtitle(request.Index, cts.Token).ConfigureAwait(false);
                _logger.Info("OPPO: web remote, subtitles #{0}: {1}", request.Index, ok ? "OK" : "refused");
                return new RemoteActionResult { Ok = ok, Message = ok ? null : L10n.T(Fr, "The OPPO refused the subtitles", "L'OPPO a refusé les sous-titres") };
            }
        }

        // HDR row of the OPPO as last read by the Image panel (options in the player's language, selected index),
        // kept to know whether the output is Dolby Vision without reading the settings file again.
        private static volatile List<string> _hdrOptions;
        private static volatile int _hdrValue = -1;

        /// <summary>
        /// Whether the OPPO outputs Dolby Vision: the film playing is Dolby Vision, or HDR is set to Dolby Vision.
        /// Unknown (panel never read) counts as Dolby Vision.
        /// </summary>
        private bool OutputsDolbyVision()
        {
            var session = _sessionManager.Sessions.FirstOrDefault(s =>
                string.Equals(s.Client, "OPPO", StringComparison.Ordinal) && s.SessionControllers.OfType<OppoSessionController>().Any(c => c.IsMain));
            if (long.TryParse(session?.NowPlayingItem?.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id)
                && PictureSettings.Kind(_itemRepository.GetMediaStreams(new MediaStreamQuery { ItemId = id }, CancellationToken.None)) == "dv")
                return true;
            var options = _hdrOptions;
            int value = _hdrValue;
            if (options == null || value < 0 || value >= options.Count) return true;
            return options[value].IndexOf("Dolby", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>Picture settings, read once when the remote's Image panel opens (about 4 s: the player builds a file).</summary>
        public async Task<object> Get(RemotePicture request)
        {
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
            {
                var picture = await Oppo.GetPictureSettings(Fr, cts.Token).ConfigureAwait(false);
                if (picture == null)
                    return new PictureResult { Message = L10n.T(Fr, "The OPPO did not give its picture settings (off or out of reach?)", "L'OPPO n'a pas donné ses réglages d'image (éteint ou injoignable ?)") };
                string kind = null;
                var session = _sessionManager.Sessions.FirstOrDefault(s =>
                    string.Equals(s.Client, "OPPO", StringComparison.Ordinal) && s.SessionControllers.OfType<OppoSessionController>().Any(c => c.IsMain));
                if (long.TryParse(session?.NowPlayingItem?.Id, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id))
                    kind = PictureSettings.Kind(_itemRepository.GetMediaStreams(new MediaStreamQuery { ItemId = id }, CancellationToken.None));
                PictureSettings.CurrentMode = picture.Mode;
                var hdr = picture.Hdr?.FirstOrDefault(h => h.Key == "hdr");
                _hdrOptions = hdr?.Options;
                _hdrValue = hdr?.Value ?? -1;
                return new PictureResult { Ok = true, Picture = picture, Auto = AutoSettings(), NowKind = kind };
            }
        }

        private PictureAutoResult AutoSettings()
        {
            var c = Plugin.Instance.Configuration;
            return new PictureAutoResult { IsAdmin = IsAdmin, Enabled = c.AutoPicture, Dv = c.AutoPictureDv, Hdr = c.AutoPictureHdr, Sdr = c.AutoPictureSdr };
        }

        public object Get(RemotePictureAuto request) => AutoSettings();

        public object Post(RemotePictureAutoSet request)
        {
            if (!IsAdmin) { var refused = AutoSettings(); refused.Message = AdminAccess.Refusal(Fr); return refused; }
            int Mode(int v) => v >= -1 && v < PictureSettings.Profiles ? v : -1;
            PluginConfiguration c;
            lock (AdminAccess.ConfigLock)
            {
                c = Plugin.Instance.Configuration;   // read inside the lock: UpdateConfiguration swaps the object
                c.AutoPicture = request.Enabled;
                c.AutoPictureDv = Mode(request.Dv);
                c.AutoPictureHdr = Mode(request.Hdr);
                c.AutoPictureSdr = Mode(request.Sdr);
                Plugin.Instance.SaveConfiguration();
            }
            _logger.Info("OPPO: automatic picture mode {0} (Dolby Vision {1}, HDR {2}, other {3})",
                c.AutoPicture ? "on" : "off", c.AutoPictureDv + 1, c.AutoPictureHdr + 1, c.AutoPictureSdr + 1);
            return AutoSettings();
        }

        public async Task<object> Post(RemotePictureSet request)
        {
            string kind = (request.Kind ?? "").Trim().ToLowerInvariant();
            int menu, parent, row, value = request.Value;
            if (kind == "mode")
            {
                if (value < 0 || value >= PictureSettings.Profiles) return Refused();
                (menu, parent, row) = (PictureSettings.ModeList, PictureSettings.ModeParent, 0);
            }
            else if (kind == "adjust")
            {
                if (request.Profile < 0 || request.Profile >= PictureSettings.Profiles || request.Item < 0 || request.Item >= PictureSettings.Items) return Refused();
                var range = PictureSettings.Adjustments[request.Item];
                if (value < range.Min || value > range.Max) return Refused();
                (menu, parent, row) = (0, PictureSettings.FirstProfileMenu + request.Profile, request.Item);
                // Noise reduction changed during playback froze the UDP-205 twice (2026-12-15), both times with a Dolby
                // Vision output: the firmware turns noise reduction off for Dolby Vision and our change turned it back on
                // while the Dolby Vision core held the video path (firmware study, map/10). Refused only then.
                if (request.Item == PictureSettings.NoiseReductionItem && OutputsDolbyVision())
                {
                    string state;
                    using (var q = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                        state = await Oppo.QueryPlayback(q.Token).ConfigureAwait(false);
                    if (PictureSettings.IsPlaying(state))
                    {
                        _logger.Info("OPPO: web remote, noise reduction not changed during Dolby Vision playback (state \"{0}\")", state);
                        return new RemoteActionResult { Message = L10n.T(Fr,
                            "Noise reduction cannot be changed during a Dolby Vision film: it freezes the OPPO.",
                            "La réduction de bruit ne se change pas pendant un film en Dolby Vision : elle bloque l'OPPO.") };
                    }
                }
            }
            else
            {
                int i = Array.FindIndex(PictureSettings.HdrRows, h => h.Key == kind);
                if (i < 0 || value < 0 || value > 15) return Refused();
                (menu, parent, row) = (PictureSettings.HdrRows[i].Menu, PictureSettings.HdrParent, PictureSettings.HdrRows[i].Row);
                if (kind == "hdr") _hdrValue = value; // the new HDR choice counts for the noise reduction check
            }
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                bool ok = await Oppo.SetSetup(menu, parent, row, value, cts.Token).ConfigureAwait(false);
                if (ok && kind == "mode") PictureSettings.CurrentMode = value;
                _logger.Info("OPPO: web remote, picture {0} (profile {1}, item {2}) = {3}: {4}", kind, request.Profile, request.Item, value, ok ? "OK" : "refused");
                return new RemoteActionResult { Ok = ok, Message = ok ? null : L10n.T(Fr, "The OPPO refused the setting", "L'OPPO a refusé le réglage") };
            }

            RemoteActionResult Refused() => new RemoteActionResult { Message = L10n.T(Fr, "Invalid picture setting", "Réglage d'image invalide") };
        }

        public async Task<object> Post(RemoteSeek request)
        {
            try { return await DoRemoteSeek(request).ConfigureAwait(false); }
            finally { InvalidateState(); }
        }

        private async Task<object> DoRemoteSeek(RemoteSeek request)
        {
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                var target = TimeSpan.FromSeconds(Math.Max(0, request.Seconds));
                string answer = await Oppo.Seek(target, cts.Token).ConfigureAwait(false);
                bool ok = answer.IndexOf(" OK", StringComparison.OrdinalIgnoreCase) >= 0;
                _logger.Info("OPPO: web remote, seek to {0} ({1})", target, answer);
                return new RemoteActionResult { Ok = ok, Message = ok ? null : (string.IsNullOrEmpty(answer) ? L10n.T(Fr, "The OPPO is not responding", "L'OPPO ne répond pas") : answer) };
            }
        }
    }
}
