using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Drawing;

namespace Emby.Oppo
{
    /// <summary>Maps a folder as seen by Emby to a network share mounted by the OPPO.</summary>
    public sealed class PathMapping
    {
        /// <summary>Path prefix as Emby sees it (e.g. "/volume1/Movies").</summary>
        public string EmbyPath { get; set; }

        /// <summary>"nfs" or "smb".</summary>
        public string Protocol { get; set; } = "nfs";

        /// <summary>Address of the file server as seen by the OPPO (e.g. "192.168.1.10").</summary>
        public string Server { get; set; }

        /// <summary>
        /// NFS: exported path (e.g. "volume1/Movies"). SMB: share name, optionally followed by
        /// a subfolder (e.g. "Movies" or "Movies/HD").
        /// </summary>
        public string Share { get; set; }

        /// <summary>SMB only: user name (empty = guest).</summary>
        public string Username { get; set; }

        /// <summary>SMB only: password. Never written to the log.</summary>
        public string Password { get; set; }
    }

    /// <summary>An additional OPPO player, offered in Emby's "Play on…" menu next to the main one.</summary>
    public sealed class PlayerSettings
    {
        /// <summary>Name shown in Emby's "Play on…" menu.</summary>
        public string Name { get; set; } = "";

        /// <summary>IP address of the player.</summary>
        public string Address { get; set; } = "";

        /// <summary>Optional "host[:port]" of an oppo-multiplexer for this player's IP control. Empty: the player itself.</summary>
        public string IpControlAddress { get; set; } = "";
    }

    public sealed class PluginConfiguration : BasePluginConfiguration
    {
        /// <summary>IP address of the OPPO (UDP-203/205) or of a compatible player.</summary>
        public string OppoAddress { get; set; } = "";

        /// <summary>
        /// Optional "host[:port]" for the IP control protocol (port 23), e.g. an oppo-multiplexer shared with
        /// another controller: the player accepts a single IP control connection. Empty: the player itself,
        /// port 23. The HTTP interface (port 436) always goes to <see cref="OppoAddress"/>.
        /// </summary>
        public string IpControlAddress { get; set; } = "";

        /// <summary>Name shown in Emby's "Play on…" menu.</summary>
        public string DeviceName { get; set; } = "OPPO";

        /// <summary>
        /// Other OPPO players (e.g. in another room), each one offered in "Play on…" under its own name. They share the
        /// main player's film access (DLNA or shares); the TV, amplifier, webhook and web remote stay with the main player.
        /// </summary>
        public PlayerSettings[] ExtraPlayers { get; set; } = Array.Empty<PlayerSettings>();

        /// <summary>The main player as a <see cref="PlayerSettings"/>.</summary>
        internal PlayerSettings MainPlayer() =>
            new PlayerSettings { Name = DeviceName, Address = OppoAddress, IpControlAddress = IpControlAddress };

        /// <summary>Emby path → network share mappings.</summary>
        public PathMapping[] Mappings { get; set; } = Array.Empty<PathMapping>();

        /// <summary>URL of a webhook called at the start and end of each movie (empty = disabled). JSON body: {event, title}.</summary>
        public string WebhookUrl { get; set; } = "";

        /// <summary>
        /// Optional: Unfolded Circle remote (Remote 2/3) that turns the TV on over the network when a movie
        /// starts and on the "Showtime" (Seance route) button (useful when the server or home automation is not on the
        /// same network as the TV). Address (e.g. 192.168.1.30), API key, the TV's "media_player" entity in the remote.
        /// </summary>
        public string RemoteAddress { get; set; } = "";
        public string RemoteApiKey { get; set; } = "";
        public string RemoteTvEntity { get; set; } = "";

        /// <summary>
        /// Optional: Home Assistant (address such as http://homeassistant:8123, long-lived access token) and the
        /// amplifier's media_player entity, for the volume and mute buttons of the remote.
        /// </summary>
        public string HomeAssistantUrl { get; set; } = "";
        public string HomeAssistantToken { get; set; } = "";

        /// <summary>
        /// Optional: the user's own TheMovieDb API key (v3 key, or v4 read access token), for the French trailers of the
        /// remote's film pages. Empty: the trailers are the ones Emby already knows.
        /// </summary>
        public string TmdbApiKey { get; set; } = "";
        public string AmplifierEntity { get; set; } = "";

        /// <summary>
        /// Optional: the Home Assistant sensor giving the audio format the amplifier decodes (e.g.
        /// sensor.denon_audio_format), shown on the remote's playback screen. Empty: sensor.&lt;amplifier&gt;_audio_format
        /// when it exists, else the amplifier's sound mode.
        /// </summary>
        public string AmplifierFormatEntity { get; set; } = "";

        /// <summary>
        /// Optional (beta): LG webOS TV switched to the OPPO's input when a film starts. Address, client key given by the
        /// TV at pairing (settings page, "Pair"), MAC address read at pairing (Wake-on-LAN), the chosen input.
        /// </summary>
        public string TvAddress { get; set; } = "";
        public string TvClientKey { get; set; } = "";
        public string TvMacAddress { get; set; } = "";
        public string TvInputId { get; set; } = "";
        public string TvInputLabel { get; set; } = "";
        public bool TvSwitchOnPlay { get; set; } = false;

        /// <summary>
        /// Plays ISO files over DLNA instead of a network share. Needs the OPPO player patch 1.6.0 or later on the player
        /// (or the oppo-dv-mkv mod with "DLNA Disc Images" on); the network share is used if the player does not start within 30 s.
        /// </summary>
        public bool DlnaDiscImages { get; set; } = false;

        /// <summary>
        /// Resuming a Blu-ray (ISO or folder) plays its main movie directly from the resume point, without going through
        /// the disc's menus first (as the web remote's "No menus" button).
        /// </summary>
        public bool ResumeWithoutMenus { get; set; } = true;

        /// <summary>
        /// Picture mode applied when a film starts, by its kind of picture (web remote, Room page): the OPPO's Mode 1-3
        /// (0-2), or -1 to leave it as it is. Off by default. Defaults: Dolby Vision → Mode 1, HDR → Mode 2, the rest → Mode 3.
        /// </summary>
        public bool AutoPicture { get; set; } = false;
        public int AutoPictureDv { get; set; } = 0;
        public int AutoPictureHdr { get; set; } = 1;
        public int AutoPictureSdr { get; set; } = 2;

        /// <summary>
        /// The settings page's update check also offers beta releases (GitHub pre-releases), not only stable ones. Off by default.
        /// </summary>
        public bool BetaUpdates { get; set; } = false;

        /// <summary>Port of the plugin's disc image server (must be free on the Emby server and reachable by the OPPO).</summary>
        public int DiscServerPort { get; set; } = 8099;

        /// <summary>Maximum time for playback to start on the OPPO (mount included).</summary>
        public int StartTimeoutSeconds { get; set; } = 60;

        /// <summary>
        /// The player is jailbroken with SSH (jb_overlay): the plugin may restart it ("reboot -f" over SSH, as root),
        /// from the remote's "Restart the OPPO" button. Off by default.
        /// </summary>
        public bool SshRestart { get; set; } = false;

        /// <summary>Root password of the jailbreak's SSH (jb_overlay's ROOT_PWD, "oppo" by default). Never written to the log.</summary>
        public string SshPassword { get; set; } = "oppo";

        // ---- Legacy settings (v0.1.x), migrated automatically to Mappings / WebhookUrl ----
        public string NfsServer { get; set; }
        public string NfsShares { get; set; }
        public string HomeAssistantWebhook { get; set; }

        /// <summary>Imports settings from the first versions. Returns true if anything changed.</summary>
        internal bool MigrateLegacy()
        {
            bool changed = false;
            if ((Mappings == null || Mappings.Length == 0) && !string.IsNullOrWhiteSpace(NfsShares) && !string.IsNullOrWhiteSpace(NfsServer))
            {
                Mappings = NfsShares.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim().TrimEnd('/'))
                    .Where(s => s.Length > 1)
                    .Select(s => new PathMapping { EmbyPath = s, Protocol = "nfs", Server = NfsServer, Share = s.TrimStart('/') })
                    .ToArray();
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(WebhookUrl) && !string.IsNullOrWhiteSpace(HomeAssistantWebhook))
            {
                WebhookUrl = HomeAssistantWebhook;
                changed = true;
            }
            if (changed) { NfsShares = null; NfsServer = null; HomeAssistantWebhook = null; }
            return changed;
        }
    }

    public sealed class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages, IHasThumbImage
    {
        public static Plugin Instance { get; private set; }

        public Plugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
            : base(applicationPaths, xmlSerializer)
        {
            Instance = this;
            // No access to Configuration here: Emby has not yet provided the settings file.
            // Legacy settings are migrated when the service starts (OppoEntryPoint.Run).
        }

        /// <summary>Settings page save, serialised with the remote's own saves (<see cref="AdminAccess.ConfigLock"/>).</summary>
        public override void UpdateConfiguration(BasePluginConfiguration configuration)
        {
            lock (AdminAccess.ConfigLock) base.UpdateConfiguration(configuration);
        }

        public override string Name => "OPPO";

        public override string Description =>
            "Plays movies on an OPPO UDP-203/205 player from Emby's \"Play on…\" menu (NFS/SMB, playback tracking, tracks, webhook).";

        public override Guid Id { get; } = new Guid("8b1f4e62-6c3d-4f0a-a7e2-91d5c03b7f48");

        public IEnumerable<PluginPageInfo> GetPages() => new[]
        {
            new PluginPageInfo
            {
                Name = "oppo",
                DisplayName = "OPPO",
                EmbeddedResourcePath = GetType().Namespace + ".Configuration.oppo.html",
                EnableInMainMenu = true,
                MenuSection = "server",
                MenuIcon = "album",
                IsMainConfigPage = true
            },
            new PluginPageInfo
            {
                Name = "oppojs",
                EmbeddedResourcePath = GetType().Namespace + ".Configuration.oppo.js",
                IsMainConfigPage = false
            }
        };
        public Stream GetThumbImage()
        {
            var type = GetType();
            return type.Assembly.GetManifestResourceStream(GetType().Namespace + ".Remote.icon192.png");
        }

        public ImageFormat ThumbImageFormat
        {
            get
            {
                return ImageFormat.Png;
            }
        }
    }
}
