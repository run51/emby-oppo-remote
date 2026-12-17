using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Serialization;

namespace Emby.Oppo.Oppo
{
    /// <summary>
    /// vidinfo on the player, installed and kept up to date by this plugin. vidinfo (http://PLAYER:8436, see
    /// <see cref="VidInfo"/>) comes with the UDP-203/205 player patch of run51/oppo-udp205-usb-dac-7.1, which starts it at
    /// every start (unless another vidinfo, oppo-dv-mkv's, already serves port 8436) and updates itself at every start
    /// from the server named in its server.conf (update.sh: GET $SERVER/api/oppo-patch/manifest, bundle.tar.gz,
    /// report). This plugin installs that patch in its vidinfo-only configuration (menu.conf app=emby, menu.off,
    /// mch.off: no Setup row, no Home tile, nothing on channels 3-8, so nothing changes on the player's screen or sound;
    /// patch 1.5 or later, found by "app=emby" in its install.sh) with server.conf = this Emby server
    /// (<see cref="ServerPath"/>), and answers those update requests (PlayerPatchService).
    /// The patch is the latest release's (its zip's "2-Player-patch (USB stick)/AutoScript"), downloaded from GitHub at
    /// most once a day while its zip is unchanged and kept in the cache folder; OPPO_PATCH_DIR (an AutoScript folder)
    /// takes its place, to try a patch before its release. Installs: over SSH (the player fetches the bundle from the
    /// plugin, the same installer as the stick runs from /tmp), or with a USB stick (a zip of the settings page).
    /// What each player has is kept (last known state, the patch's reports) in the plugin configurations folder.
    /// Public, with its serialized types, as the plugin's other JSON types are.
    /// </summary>
    public static class PlayerPatch
    {
        public const string Repository = "run51/oppo-udp205-usb-dac-7.1";

        /// <summary>
        /// server.conf's SERVER is http://EMBY:PORT/emby + this: update.sh's "$SERVER/api/oppo-patch/manifest" is then
        /// the plugin route /Oppo/Patch/api/oppo-patch/manifest.
        /// </summary>
        public const string ServerPath = "/Oppo/Patch";

        /// <summary>Executable files of the bundle (as OPPO USB Music builds it).</summary>
        private static readonly HashSet<string> Exec = new HashSet<string>(StringComparer.Ordinal)
            { "install.sh", "all.sh", "mchfix.sh", "dac71.sh", "update.sh", "omenu.sh", "bdpprog", "vidinfo" };

        private static IApplicationPaths _paths;
        private static IJsonSerializer _json;
        private static ILogger _logger;
        internal static void Debug(string format, params object[] args) => _logger?.Debug(format, args);
        private static readonly SemaphoreSlim Lock = new SemaphoreSlim(1, 1);
        private static readonly object StateLock = new object();
        private static DateTime _failedAt = DateTime.MinValue;

        internal static void Configure(IApplicationPaths paths, IJsonSerializer json, ILogger logger)
        {
            _paths = paths; _json = json; _logger = logger;
        }

        private static string Dir => Path.Combine(_paths.CachePath, "oppo-patch");
        public static string BundlePath => Path.Combine(Dir, "bundle.tar.gz");
        private static string StatePath => Path.Combine(_paths.PluginConfigurationsPath, "Emby.Oppo.vidinfo.json");

        // ---------------------------------------------------------------- the patch served

#pragma warning disable IDE1006 // names as in GitHub's JSON
        public sealed class GithubRelease
        {
            public string tag_name { get; set; }
            public List<GithubAsset> assets { get; set; }
        }

        public sealed class GithubAsset
        {
            public string name { get; set; }
            public string browser_download_url { get; set; }
            public string updated_at { get; set; }
            public long size { get; set; }
        }
#pragma warning restore IDE1006

        public sealed class Meta
        {
            /// <summary>install.sh's VERSION.</summary>
            public string Version { get; set; }
            /// <summary>MD5 of bundle.tar.gz (update.sh checks it).</summary>
            public string Md5 { get; set; }
            /// <summary>The release zip's URL, or "local:" + OPPO_PATCH_DIR.</summary>
            public string Source { get; set; }
            /// <summary>The release tag.</summary>
            public string Release { get; set; }
            /// <summary>The zip's updated_at and size (a release's zip is rebuilt in place).</summary>
            public string Stamp { get; set; }
            /// <summary>Unix time of the last look at GitHub.</summary>
            public long Checked { get; set; }
            /// <summary>Its installer knows app=emby (patch 1.5 or later): it may be installed and served.</summary>
            public bool Emby { get; set; }
            /// <summary>The patch has the Home menu's Emby tile (see <see cref="HasTile"/>): emby.conf is written with it.</summary>
            public bool Tile { get; set; }
        }

        /// <summary>
        /// The patch can replace the Favourites tile by an "Emby" one (the TV page of this plugin): its icon tile-emby.png
        /// is in the bundle and its installer knows emby.conf. The files are the criterion, not the version: a patch under
        /// development carries the version of the release before it (1.6.0), and a later version could drop the tile.
        /// An older patch ignores an emby.conf it does not know, but none is written for it.
        /// </summary>
        internal static bool HasTile(IDictionary<string, byte[]> files)
        {
            if (files == null || !files.ContainsKey("oppo-dac71/tile-emby.png") || !files.TryGetValue("install.sh", out var install)) return false;
            return Encoding.UTF8.GetString(install).IndexOf("emby.conf", StringComparison.Ordinal) >= 0;
        }

        private static string LocalDir()
        {
            string local = (Environment.GetEnvironmentVariable("OPPO_PATCH_DIR") ?? "").Trim();
            return local.Length > 0 && File.Exists(Path.Combine(local, "install.sh")) ? local : null;
        }

        private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        private static Meta ReadMeta()
        {
            try
            {
                string p = Path.Combine(Dir, "meta.json");
                return File.Exists(p) && File.Exists(BundlePath) ? _json.DeserializeFromFile<Meta>(p) : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// The patch served now: from OPPO_PATCH_DIR, else the cached one, looked for again on GitHub after a day (or
        /// when <paramref name="fresh"/>; an hour after a failure). Null when there is none. Never throws.
        /// </summary>
        public static async Task<Meta> Ensure(bool fresh = false)
        {
            var old = ReadMeta();
            string local = LocalDir();
            if (local == null)
            {
                bool due = old == null || (old.Source ?? "").StartsWith("local:", StringComparison.Ordinal) || fresh || Now - old.Checked >= 24 * 3600;
                if (!due) return old;
                if (DateTime.UtcNow - _failedAt < (fresh && old == null ? TimeSpan.FromMinutes(1) : TimeSpan.FromHours(1))) return old;
            }
            await Lock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (local != null) return Build(ReadTree(local), "local:" + local, "local", null);
                var again = ReadMeta();
                if (again != null && again.Checked > (old?.Checked ?? 0)) return again;   // done meanwhile
                return await FromGithub(again).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _failedAt = DateTime.UtcNow;
                _logger.Info("OPPO: player patch (vidinfo) not refreshed from GitHub: {0}", ex.Message);
                return ReadMeta();
            }
            finally
            {
                Lock.Release();
            }
        }

        private static async Task<Meta> FromGithub(Meta old)
        {
            var request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repository + "/releases/latest");
            request.UserAgent = "Emby.Oppo-vidinfo";
            request.Accept = "application/vnd.github+json";
            request.Timeout = 20000;
            GithubRelease release;
            using (var response = await request.GetResponseAsync().ConfigureAwait(false))
            using (var stream = response.GetResponseStream())
                release = _json.DeserializeFromStream<GithubRelease>(stream);
            var asset = release?.assets?.FirstOrDefault(a => (a.name ?? "").EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("no zip in the latest release");
            string stamp = asset.updated_at + " " + asset.size.ToString(CultureInfo.InvariantCulture);
            if (old != null && old.Source == asset.browser_download_url && old.Stamp == stamp)
            {
                old.Checked = Now;
                SaveMeta(old);
                return old;
            }
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            string temp = Path.Combine(Dir, "release.zip.download");
            Directory.CreateDirectory(Dir);
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "Emby.Oppo-vidinfo";
                await client.DownloadFileTaskAsync(asset.browser_download_url, temp).ConfigureAwait(false);
            }
            try
            {
                using (var zip = ZipFile.OpenRead(temp))
                    foreach (var entry in zip.Entries)
                    {
                        int at = entry.FullName.IndexOf("/AutoScript/", StringComparison.Ordinal);
                        if (at < 0 || entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
                        string name = entry.FullName.Substring(at + "/AutoScript/".Length);
                        if (name.Length == 0 || name.Split('/').Any(part => part == ".." || part.Length == 0)) continue;
                        using (var s = entry.Open())
                        using (var m = new MemoryStream())
                        {
                            s.CopyTo(m);
                            files[name] = m.ToArray();
                        }
                    }
            }
            finally
            {
                File.Delete(temp);
            }
            // The files kept as a folder too (the USB stick is made from them).
            string staging = Path.Combine(Dir, "AutoScript.new"), tree = Path.Combine(Dir, "AutoScript");
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            foreach (var f in files)
            {
                string p = Path.Combine(staging, f.Key.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, f.Value);
            }
            var meta = Build(files, asset.browser_download_url, release.tag_name, stamp);
            if (Directory.Exists(tree)) Directory.Delete(tree, true);
            Directory.Move(staging, tree);
            _logger.Info("OPPO: player patch {0} (release {1}) ready for the players' vidinfo{2}", meta.Version, release.tag_name,
                meta.Emby ? "" : "; too old to be installed by Emby (it does not know app=emby)");
            return meta;
        }

        /// <summary>{path under AutoScript/: bytes} of a folder.</summary>
        private static SortedDictionary<string, byte[]> ReadTree(string root)
        {
            var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            foreach (var p in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
                files[p.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, '/').Replace(Path.DirectorySeparatorChar, '/')] = File.ReadAllBytes(p);
            return files;
        }

        /// <summary>The files of the patch served now (null without one): the cached folder or OPPO_PATCH_DIR.</summary>
        internal static SortedDictionary<string, byte[]> Files()
        {
            string root = LocalDir() ?? Path.Combine(Dir, "AutoScript");
            return File.Exists(Path.Combine(root, "install.sh")) ? ReadTree(root) : null;
        }

        private static Meta Build(SortedDictionary<string, byte[]> files, string source, string release, string stamp)
        {
            files.TryGetValue("install.sh", out var install);
            string text = install == null ? "" : Encoding.UTF8.GetString(install);
            var m = Regex.Match(text, @"^VERSION=([0-9][0-9.]*)\s*$", RegexOptions.Multiline);
            if (!m.Success) throw new InvalidDataException("not a player patch (no VERSION in install.sh)");
            byte[] bundle = TarGz(files);
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(BundlePath + ".tmp", bundle);
            if (File.Exists(BundlePath)) File.Delete(BundlePath);
            File.Move(BundlePath + ".tmp", BundlePath);
            var meta = new Meta
            {
                Version = m.Groups[1].Value,
                Md5 = Md5(bundle),
                Source = source,
                Release = release,
                Stamp = stamp,
                Checked = Now,
                Emby = text.IndexOf("app=emby", StringComparison.Ordinal) >= 0,
                Tile = HasTile(files),
            };
            SaveMeta(meta);
            return meta;
        }

        private static void SaveMeta(Meta meta)
        {
            Directory.CreateDirectory(Dir);
            _json.SerializeToFile(meta, Path.Combine(Dir, "meta.json"));
        }

        public static string Md5(byte[] data)
        {
            using (var md5 = MD5.Create())
                return BitConverter.ToString(md5.ComputeHash(data)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>AutoScript/… as a gzipped ustar archive (file entries only, as the player's busybox tar takes them).</summary>
        internal static byte[] TarGz(IDictionary<string, byte[]> files)
        {
            using (var output = new MemoryStream())
            {
                using (var gz = new GZipStream(output, CompressionLevel.Optimal, true))
                {
                    const long mtime = 1767225600;   // 2026-01-01, fixed: the same files give the same MD5
                    foreach (var f in files.OrderBy(k => k.Key, StringComparer.Ordinal))
                    {
                        string name = "AutoScript/" + f.Key;
                        byte[] nameBytes = Encoding.ASCII.GetBytes(name);
                        if (nameBytes.Length > 99) throw new InvalidDataException("file name too long for the archive: " + name);
                        var header = new byte[512];
                        Array.Copy(nameBytes, header, nameBytes.Length);
                        Octal(header, 100, 8, Exec.Contains(Path.GetFileName(f.Key)) ? 0x1ed : 0x1a4);   // 0755 / 0644
                        Octal(header, 108, 8, 0);
                        Octal(header, 116, 8, 0);
                        Octal(header, 124, 12, f.Value.Length);
                        Octal(header, 136, 12, mtime);
                        for (int i = 148; i < 156; i++) header[i] = (byte)' ';
                        header[156] = (byte)'0';
                        Encoding.ASCII.GetBytes("ustar\0" + "00").CopyTo(header, 257);
                        Encoding.ASCII.GetBytes("root").CopyTo(header, 265);
                        Encoding.ASCII.GetBytes("root").CopyTo(header, 297);
                        long sum = header.Sum(b => (long)b);
                        Octal(header, 148, 7, sum);   // six digits, NUL, then the space left in place
                        gz.Write(header, 0, 512);
                        gz.Write(f.Value, 0, f.Value.Length);
                        int pad = (512 - f.Value.Length % 512) % 512;
                        if (pad > 0) gz.Write(new byte[pad], 0, pad);
                    }
                    gz.Write(new byte[1024], 0, 1024);
                }
                return output.ToArray();
            }
        }

        /// <summary>A zero-padded octal number in a field of <paramref name="length"/> bytes, ending with NUL.</summary>
        private static void Octal(byte[] header, int offset, int length, long value)
        {
            string text = Convert.ToString(value, 8).PadLeft(length - 1, '0');
            Encoding.ASCII.GetBytes(text).CopyTo(header, offset);
            header[offset + length - 1] = 0;
        }

        // ---------------------------------------------------------------- the USB stick

        /// <summary>
        /// The USB stick: AutoScript/ for the root of a stick (the patch, without the all-in-one stick's all.sh), with
        /// server.conf = <paramref name="serverUrl"/>, menu.conf app=emby, menu.off and mch.off; a README.txt.
        /// </summary>
        public static byte[] StickZip(string serverUrl)
        {
            var files = StickFiles(Files() ?? throw new InvalidOperationException("no player patch"), serverUrl);
            bool tile = HasTile(files);
            using (var output = new MemoryStream())
            {
                using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
                {
                    foreach (var f in files)
                        using (var s = zip.CreateEntry("AutoScript/" + f.Key, CompressionLevel.Optimal).Open())
                            s.Write(f.Value, 0, f.Value.Length);
                    byte[] readme = Encoding.UTF8.GetBytes(StickReadme(serverUrl, tile).Replace("\n", "\r\n"));
                    using (var s = zip.CreateEntry("README.txt", CompressionLevel.Optimal).Open())
                        s.Write(readme, 0, readme.Length);
                }
                return output.ToArray();
            }
        }

        /// <summary>The stick's files: the patch without all.sh, plus the configuration files (emby.conf only if the patch has the tile).</summary>
        internal static SortedDictionary<string, byte[]> StickFiles(IDictionary<string, byte[]> patch, string serverUrl)
        {
            var files = new SortedDictionary<string, byte[]>(patch, StringComparer.Ordinal);
            files.Remove("all.sh");
            files["oppo-dac71/server.conf"] = Encoding.ASCII.GetBytes(ServerConf(serverUrl));
            files["oppo-dac71/menu.conf"] = Encoding.ASCII.GetBytes("app=emby\n");
            files["oppo-dac71/menu.off"] = new byte[0];
            files["oppo-dac71/mch.off"] = new byte[0];
            if (HasTile(files)) files["oppo-dac71/emby.conf"] = Encoding.ASCII.GetBytes(EmbyConf(serverUrl));
            return files;
        }

        /// <summary>
        /// emby.conf: the Emby tile's page is read from this address, the one the player already uses for the patch's updates
        /// (http only; the helper appends /api/tv/scene, /api/tv/key). With it the Home menu's Favourites tile becomes "Emby".
        /// </summary>
        public static string EmbyConf(string serverUrl) =>
            "# Emby.Oppo: the Home menu's Emby tile (in place of Favourites) shows the Emby page served from here\nEMBY=" + serverUrl + "\n";

        public static string ServerConf(string serverUrl) =>
            "# Emby.Oppo: the player patch asks this Emby server for its updates at every start (vidinfo only)\nSERVER=" + serverUrl + "\n";

        private static string StickReadme(string serverUrl, bool tile) =>
            "vidinfo for Emby.Oppo (the UDP-203/205 player patch, vidinfo only)\n\n"
            + "1. Unzip this file at the root of a FAT32 USB stick: the folder AutoScript must be at its root.\n"
            + "2. Plug the stick into the rear USB port of the jailbroken OPPO while it is on.\n"
            + "3. The player installs it by itself and opens its tray when it is done (a minute at most): remove the stick.\n"
            + "   oppo-dac71-result.txt on the stick says INSTALLED. If the tray does not open, switch the player off and on\n"
            + "   again with the stick in.\n\n"
            + (tile ? "The Home menu's Favourites tile becomes \"Emby\" (the Emby page on the TV); nothing changes on the sound. vidinfo then\n"
                    + "updates itself from " + serverUrl + " at every start, without SSH.\n\n"
                : "Nothing changes on the player's screen or sound. vidinfo then updates itself from " + serverUrl + " at\n"
                    + "every start, without SSH.\n\n")
            + "vidinfo pour Emby.Oppo (le patch du lecteur UDP-203/205, vidinfo seul)\n\n"
            + "1. Décompresser ce fichier à la racine d'une clé USB FAT32 : le dossier AutoScript doit être à sa racine.\n"
            + "2. Brancher la clé sur le port USB arrière de l'OPPO jailbreaké, allumé.\n"
            + "3. Le lecteur l'installe tout seul et ouvre son tiroir quand c'est fini (une minute au plus) : retirer la clé.\n"
            + "   oppo-dac71-result.txt sur la clé dit INSTALLED. Si le tiroir ne s'ouvre pas, éteindre puis rallumer le\n"
            + "   lecteur avec la clé branchée.\n\n"
            + (tile ? "La tuile Favoris du menu d'accueil devient « Emby » (la page Emby sur la télé) ; rien ne change au son. vidinfo se met\n"
                    + "ensuite à jour tout seul depuis " + serverUrl + " à chaque démarrage, sans SSH.\n"
                : "Rien ne change à l'écran ni au son du lecteur. vidinfo se met ensuite à jour tout seul depuis " + serverUrl + "\n"
                    + "à chaque démarrage, sans SSH.\n");

        // ---------------------------------------------------------------- what the players have

        /// <summary>What a player's patch said of itself (update.sh: manifest = check, report = updated / failed).</summary>
        public sealed class Report
        {
            public string Ip { get; set; }
            /// <summary>The patch's version (after an update: the new one).</summary>
            public string Version { get; set; }
            public string Mchfix { get; set; }
            public string Event { get; set; }
            public string To { get; set; }
            public string Result { get; set; }
            public long At { get; set; }
        }

        /// <summary>A player's vidinfo as last seen (kept while the player is off).</summary>
        public sealed class Seen
        {
            public string Address { get; set; }
            /// <summary>"active" or "missing".</summary>
            public string State { get; set; }
            /// <summary>Active: "emby", "music" (OPPO USB Music updates it), "dac" (installed by the Windows app), "patch" (the patch's build, provider unknown), "dvmkv".</summary>
            public string By { get; set; }
            public string Version { get; set; }
            /// <summary>Missing: "ok" (SSH lets the plugin in), "password", "none" (no SSH); null: not tried.</summary>
            public string Ssh { get; set; }
            /// <summary>Missing, SSH ok: the patch's version found on the player (vidinfo off or not started).</summary>
            public string PatchVersion { get; set; }
            /// <summary>Missing, SSH ok: menu.conf's app of the patch found ("emby", "music", "dac", "").</summary>
            public string PatchApp { get; set; }
            /// <summary>Active with the patch's vidinfo build ("+usb"): menu.conf's app read once over SSH, kept (null: never read), and when / for which vidinfo version.</summary>
            public string AppRead { get; set; }
            public long AppAt { get; set; }
            public string AppVersion { get; set; }
            /// <summary>Active: vidinfo's own version (inherited from oppo-dv-mkv's source): logs only, never shown; Version is the player patch's.</summary>
            public string VidinfoVersion { get; set; }
            /// <summary>Missing, SSH ok: oppo-dv-mkv is installed.</summary>
            public bool DvMkv { get; set; }
            public long At { get; set; }
        }

        public sealed class State
        {
            public List<Report> Reports { get; set; } = new List<Report>();
            public List<Seen> Players { get; set; } = new List<Seen>();
        }

        private static State _state;

        private static State Load()
        {
            if (_state != null) return _state;
            try { _state = File.Exists(StatePath) ? _json.DeserializeFromFile<State>(StatePath) : null; }
            catch (Exception) { _state = null; }
            _state = _state ?? new State();
            _state.Reports = _state.Reports ?? new List<Report>();
            _state.Players = _state.Players ?? new List<Seen>();
            return _state;
        }

        private static void Save()
        {
            try { _json.SerializeToFile(_state, StatePath); }
            catch (Exception ex) { _logger.Debug("OPPO: vidinfo state not saved: {0}", ex.Message); }
        }

        private static string Clean(string value)
        {
            string s = Regex.Replace(value ?? "", @"[^\w .:()+\-/,]", "").Trim();
            return s.Length > 200 ? s.Substring(0, 200) : s;
        }

        /// <summary>The client address as one IPv4 or IPv6 text (an IPv4 mapped to IPv6 given back as IPv4).</summary>
        public static string NormalizeIp(string ip)
        {
            if (!IPAddress.TryParse((ip ?? "").Trim(), out var a)) return (ip ?? "").Trim();
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
            return a.ToString();
        }

        /// <summary>Records what update.sh says (manifest: event "check"; report: "updated" / "failed").</summary>
        public static void Record(string ip, string have, string mchfix, string evt, string to, string result)
        {
            ip = NormalizeIp(ip);
            if (string.IsNullOrEmpty(ip)) return;
            var rep = new Report { Ip = ip, Version = Clean(have), Mchfix = Clean(mchfix), Event = evt, To = Clean(to), Result = Clean(result), At = Now };
            if (evt == "updated" && !string.IsNullOrEmpty(rep.To)) rep.Version = rep.To;
            lock (StateLock)
            {
                var state = Load();
                var old = state.Reports.FirstOrDefault(r => r.Ip == ip);
                // An update's outcome stays shown a while after the checks that follow it (the next start's).
                if (evt == "check" && old != null && (old.Event == "updated" || old.Event == "failed") && Now - old.At < 600)
                { rep.Event = old.Event; rep.To = old.To; rep.Result = old.Result; }
                state.Reports.RemoveAll(r => r.Ip == ip);
                state.Reports.Insert(0, rep);
                if (state.Reports.Count > 32) state.Reports.RemoveRange(32, state.Reports.Count - 32);
                Save();
            }
            if (evt != "check")
                _logger.Info("OPPO: player patch on {0}: {1} {2} → {3}: {4}", ip, evt, Clean(have), rep.To, rep.Result);
        }

        /// <summary>The last report of a player (its addresses), at most 30 days old; null without one.</summary>
        public static Report ReportFor(IEnumerable<string> ips)
        {
            var set = new HashSet<string>(ips.Select(NormalizeIp), StringComparer.OrdinalIgnoreCase);
            lock (StateLock)
                return Load().Reports.FirstOrDefault(r => set.Contains(r.Ip) && Now - r.At < 30L * 24 * 3600);
        }

        private static Seen LastSeen(string address)
        {
            lock (StateLock)
                return Load().Players.FirstOrDefault(p => string.Equals(p.Address, address, StringComparison.OrdinalIgnoreCase));
        }

        private static void Remember(Seen seen)
        {
            lock (StateLock)
            {
                var state = Load();
                state.Players.RemoveAll(p => string.Equals(p.Address, seen.Address, StringComparison.OrdinalIgnoreCase));
                state.Players.Add(seen);
                Save();
            }
        }

        /// <summary>A player's IPv4/IPv6 addresses (its address resolved when it is a name).</summary>
        public static string[] Addresses(string host)
        {
            if (IPAddress.TryParse(host, out var ip)) return new[] { NormalizeIp(ip.ToString()) };
            try { return Dns.GetHostAddresses(host).Select(a => NormalizeIp(a.ToString())).ToArray(); }
            catch (Exception) { return Array.Empty<string>(); }
        }

        // ---------------------------------------------------------------- probing a player

#pragma warning disable IDE1006 // names as in vidinfo's JSON
        public sealed class VidinfoHello
        {
            public int vidinfo { get; set; }
            public string version { get; set; }
        }
#pragma warning restore IDE1006

        /// <summary>vidinfo's version when it answers on the player (GET /audio: no driver query), else null.</summary>
        public static async Task<string> VidinfoVersion(string host)
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create("http://" + host + ":" + VidInfo.Port.ToString(CultureInfo.InvariantCulture) + "/audio");
                request.Timeout = 4000;
                request.ReadWriteTimeout = 4000;
                using (var response = (HttpWebResponse)await request.GetResponseAsync().ConfigureAwait(false))
                using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                {
                    var hello = _json.DeserializeFromString<VidinfoHello>(await reader.ReadToEndAsync().ConfigureAwait(false));
                    return hello != null && hello.vidinfo >= 1 ? (string.IsNullOrWhiteSpace(hello.version) ? "?" : hello.version.Trim()) : null;
                }
            }
            catch (Exception) { return null; }
        }

        /// <summary>The player answers on the network at all (its HTTP port 436 or IP control port 23, open or refused).</summary>
        private static async Task<bool> HostUp(string host)
        {
            foreach (int port in new[] { 436, 23 })
            {
                try
                {
                    using (var tcp = new TcpClient())
                    {
                        var connect = tcp.ConnectAsync(host, port);
                        if (await Task.WhenAny(connect, Task.Delay(2500)).ConfigureAwait(false) != connect) continue;
                        await connect.ConfigureAwait(false);
                        return true;
                    }
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionRefused) { return true; }
                catch (Exception ex) { _logger?.Debug("OPPO: player patch check: {0}", ex.Message); }
            }
            return false;
        }

        public sealed class Probe
        {
            /// <summary>The state now, or the last known one when <see cref="Off"/>; null: never seen.</summary>
            public Seen Seen { get; set; }
            /// <summary>The player does not answer now (off, or not reachable).</summary>
            public bool Off { get; set; }
            /// <summary>The patch's last report from this player (updates from Emby).</summary>
            public Report Report { get; set; }
        }

        /// <summary>
        /// Who serves vidinfo: Emby (the patch reports here), else the player patch's own vidinfo build ("+usb" in its
        /// version: installed from OPPO USB Music, which updates it), else oppo-dv-mkv's.
        /// </summary>
        private static string Who(string vidinfoVersion, Report report, string app) =>
            report != null || app == "emby" ? "emby"
            : (vidinfoVersion ?? "").IndexOf("+usb", StringComparison.Ordinal) < 0 ? "dvmkv"
            : app == "music" ? "music" : app == "dac" ? "dac" : "patch";

        /// <summary>
        /// The app of the patch's menu.conf behind an active "+usb" vidinfo, read over SSH (read only) at most once a day
        /// (an hour while unknown) and again when vidinfo's version changes; otherwise the remembered one.
        /// </summary>
        private static async Task<(string App, long At, string Version, string Patch)> AppBehind(string host, string password, string version)
        {
            var last = LastSeen(host);
            if (last != null && last.AppVersion == version && last.AppAt > 0
                && Now - last.AppAt < (string.IsNullOrEmpty(last.AppRead) ? 3600 : 86400))
                return (last.AppRead ?? "", last.AppAt, version, last.PatchVersion);
            var (outcome, output) = await OppoSsh.Run(host, password, SshLook, TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            string app = outcome == OppoSsh.Outcome.Ok ? Field(output, "app") : "";
            return (app, Now, version, outcome == OppoSsh.Outcome.Ok ? Field(output, "v") : "");
        }

        /// <summary>
        /// What a player has now: vidinfo answering (and who keeps it), else, with <paramref name="password"/> (null: no
        /// SSH tried), what SSH says; the last known state while the player is off. Remembered. Never throws.
        /// </summary>
        public static async Task<Probe> Check(string host, string password)
        {
            var probe = new Probe { Report = ReportFor(Addresses(host)) };
            string version = await VidinfoVersion(host).ConfigureAwait(false);
            if (version != null)
            {
                string app = "", patchVersion = "";
                long appAt = 0;
                var known = LastSeen(host);
                if (known != null && known.VidinfoVersion == version && !string.IsNullOrEmpty(known.PatchVersion)) patchVersion = known.PatchVersion;
                if (probe.Report == null && password != null && version.IndexOf("+usb", StringComparison.Ordinal) >= 0)
                {
                    string v;
                    (app, appAt, _, v) = await AppBehind(host, password, version).ConfigureAwait(false);
                    if (!string.IsNullOrEmpty(v)) patchVersion = v;
                }
                string by = Who(version, probe.Report, app);
                if (probe.Report != null && !string.IsNullOrEmpty(probe.Report.Version)) patchVersion = probe.Report.Version;
                _logger.Debug("OPPO: {0}: vidinfo build {1}, player patch {2}", host, version, string.IsNullOrEmpty(patchVersion) ? "?" : patchVersion);
                probe.Seen = new Seen
                {
                    Address = host, State = "active", By = by, VidinfoVersion = version, At = Now,
                    Version = by == "dvmkv" || string.IsNullOrEmpty(patchVersion) ? null : patchVersion,
                    PatchVersion = patchVersion,
                    AppRead = app, AppAt = appAt, AppVersion = appAt > 0 ? version : null,
                };
                Remember(probe.Seen);
                return probe;
            }
            if (password == null)
            {
                probe.Off = !await HostUp(host).ConfigureAwait(false);
                probe.Seen = probe.Off ? LastSeen(host) : new Seen { Address = host, State = "missing", At = Now };
                return probe;
            }
            var (outcome, output) = await OppoSsh.Run(host, password, SshLook, TimeSpan.FromSeconds(20)).ConfigureAwait(false);
            var seen = new Seen { Address = host, State = "missing", At = Now };
            switch (outcome)
            {
                case OppoSsh.Outcome.Ok:
                    seen.Ssh = "ok";
                    seen.PatchVersion = Field(output, "v");
                    seen.PatchApp = Field(output, "app");
                    seen.DvMkv = Field(output, "dvmkv").Length > 0;
                    break;
                case OppoSsh.Outcome.BadPassword:
                    seen.Ssh = "password";
                    break;
                case OppoSsh.Outcome.NoSsh:
                    seen.Ssh = "none";
                    break;
                default:
                    if (!await HostUp(host).ConfigureAwait(false))
                    {
                        probe.Off = true;
                        probe.Seen = LastSeen(host);
                        return probe;
                    }
                    seen.Ssh = "none";
                    break;
            }
            probe.Seen = seen;
            Remember(seen);
            return probe;
        }

        /// <summary>What SSH reads on the player (read only): the patch's version and app, oppo-dv-mkv.</summary>
        private const string SshLook =
            "D=/mnt/ubi_boot/oppo-dac71; echo \"v=$(cat $D/version 2>/dev/null)\"; "
            + "echo \"app=$(sed -n 's/^app=//p' $D/menu.conf 2>/dev/null | sed -n '$p')\"; "
            + "echo \"dvmkv=$(ls -d /mnt/ubi_boot/oppo-dv-mkv 2>/dev/null)\"";

        private static string Field(string output, string key)
        {
            foreach (var line in (output ?? "").Split('\n'))
                if (line.StartsWith(key + "=", StringComparison.Ordinal)) return Regex.Replace(line.Substring(key.Length + 1), @"[^\w .:/+\-]", "").Trim();
            return "";
        }

        // ---------------------------------------------------------------- installing over SSH

        internal sealed class InstallResult
        {
            public bool Success { get; set; }
            /// <summary>"installed", "present" (another app's patch: left alone), "playing", "no_patch", "fetch", "failed", "ssh".</summary>
            public string Code { get; set; }
            /// <summary>The installer's result line, or the SSH / player error.</summary>
            public string Detail { get; set; }
            public OppoSsh.Outcome Ssh { get; set; }
            /// <summary>emby.conf was written (the patch has the Emby tile).</summary>
            public bool Tile { get; set; }
            public string[] Log { get; set; } = Array.Empty<string>();
        }

        private static readonly HashSet<string> Installing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Installs the patch, vidinfo only, over SSH: the player fetches the bundle from <paramref name="serverUrl"/>
        /// (the URL its updates will use, so that this is checked too), checks its MD5, unpacks it in /tmp, writes
        /// server.conf, menu.conf app=emby, menu.off and mch.off next to it and runs its installer, as the USB stick
        /// would. A patch another app installed is left alone (checked here and by the installer).
        /// </summary>
        internal static async Task<InstallResult> Install(string host, string password, string serverUrl)
        {
            var meta = await Ensure().ConfigureAwait(false);
            if (meta == null || !meta.Emby) return new InstallResult { Code = "no_patch", Detail = meta?.Version };
            if (!Regex.IsMatch(serverUrl ?? "", @"^http://[A-Za-z0-9.\-]+(:\d+)?/emby" + Regex.Escape(ServerPath) + "$"))
                return new InstallResult { Code = "failed", Detail = "server address " + serverUrl };
            lock (Installing)
                if (!Installing.Add(host)) return new InstallResult { Code = "failed", Detail = "already installing" };
            try
            {
                string url = serverUrl + "/api/oppo-patch/bundle.tar.gz";
                bool tile = meta.Tile || HasTile(Files());   // a meta cached before the tile existed has no Tile
                string script = InstallScript(url, meta.Md5, serverUrl, tile);
                var (outcome, output) = await OppoSsh.Run(host, password, script, TimeSpan.FromSeconds(240)).ConfigureAwait(false);
                var lines = (output ?? "").Replace("\r", "").Split('\n');
                var result = new InstallResult { Ssh = outcome, Tile = tile, Log = lines.Where(l => l.Length > 0 && !l.StartsWith("@@", StringComparison.Ordinal)).ToArray() };
                string marker = lines.FirstOrDefault(l => l.StartsWith("@@", StringComparison.Ordinal));
                if (marker == null)
                {
                    result.Code = outcome == OppoSsh.Outcome.Ok ? "failed" : "ssh";
                    result.Detail = output;
                }
                else if (marker.StartsWith("@@present", StringComparison.Ordinal)) { result.Code = "present"; result.Detail = marker.Substring(9).Trim(); }
                else if (marker == "@@fetch") { result.Code = "fetch"; result.Detail = url; }
                else if (marker.StartsWith("@@result", StringComparison.Ordinal))
                {
                    result.Detail = marker.Substring(8).Trim();
                    result.Success = result.Detail.IndexOf(": INSTALLED", StringComparison.Ordinal) >= 0;
                    result.Code = result.Success ? "installed" : result.Detail.IndexOf(": ALREADY THERE", StringComparison.Ordinal) >= 0 ? "present" : "failed";
                }
                else { result.Code = "failed"; result.Detail = marker.Substring(2).Trim(); }
                if (result.Success)
                {
                    foreach (var ip in Addresses(host).Take(1)) Record(ip, meta.Version, "off", "check", null, "installed over SSH");
                    _logger.Info("OPPO: player patch {0} installed on {1} over SSH, vidinfo only (updates from {2})", meta.Version, host, serverUrl);
                }
                else
                    _logger.Info("OPPO: vidinfo install on {0} over SSH: {1} {2}", host, result.Code, result.Detail);
                return result;
            }
            finally
            {
                lock (Installing) Installing.Remove(host);
            }
        }

        /// <summary>The shell script run as root over SSH by <see cref="Install"/> (markers "@@…" give the outcome).</summary>
        internal static string InstallScript(string url, string md5, string serverUrl, bool tile = false)
        {
            return
                "D=/mnt/ubi_boot/oppo-dac71; T=/tmp/emby-vidinfo\n"
                + "if [ -f $D/version ] && ! grep -q '^app=emby' $D/menu.conf 2>/dev/null; then echo \"@@present $(cat $D/version)\"; exit 0; fi\n"
                + "rm -rf $T; mkdir -p $T && cd $T || { echo '@@failed /tmp'; exit 0; }\n"
                + "curl -s -f -m 120 -o patch.tar.gz " + Quote(url) + " || { echo '@@fetch'; cd /; rm -rf $T; exit 0; }\n"
                + "[ \"$(md5sum patch.tar.gz | awk '{print $1}')\" = " + md5 + " ] || { echo '@@failed download damaged'; cd /; rm -rf $T; exit 0; }\n"
                + "gunzip -c patch.tar.gz | tar -xf - && [ -f AutoScript/install.sh ] || { echo '@@failed not a player patch'; cd /; rm -rf $T; exit 0; }\n"
                + "printf '%s' " + Quote(ServerConf(serverUrl)) + " > AutoScript/oppo-dac71/server.conf\n"
                + "printf 'app=emby\\n' > AutoScript/oppo-dac71/menu.conf; : > AutoScript/oppo-dac71/menu.off; : > AutoScript/oppo-dac71/mch.off\n"
                + (tile ? "printf '%s' " + Quote(EmbyConf(serverUrl)) + " > AutoScript/oppo-dac71/emby.conf\n" : "")
                + "DAC71_SRC=$T/AutoScript DAC71_LOG=$T/install.log DAC71_RESULT=$T/result.txt DAC71_LOCK=$T/lock sh AutoScript/install.sh\n"
                + "cat $T/install.log; echo \"@@result $(cat $T/result.txt 2>/dev/null)\"; cd /; rm -rf $T\n";
        }

        private static string Quote(string s) => "'" + s.Replace("'", "'\\''") + "'";
    }
}
