using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Services;

namespace Emby.Oppo
{
    [Route("/Oppo/Update", "GET", Summary = "Installed versions and the latest release on GitHub")]
    public sealed class CheckUpdate : IReturn<UpdateInfo>
    {
    }

    [Route("/Oppo/Update", "POST", Summary = "Downloads the latest release's plugins into the plugins folder (restart Emby afterwards)")]
    public sealed class InstallUpdate : IReturn<UpdateInfo>
    {
    }

    public sealed class UpdateInfo
    {
        public string Current { get; set; }
        public string IsoBlurayCurrent { get; set; }
        public string Latest { get; set; }
        public bool Beta { get; set; }
        public bool Available { get; set; }
        public string ReleaseUrl { get; set; }
        public string Notes { get; set; }
        public bool Installed { get; set; }
        public string Message { get; set; }
    }

    /// <summary>
    /// Updates both plugins from the GitHub releases (Emby has no third-party catalog): the latest release's
    /// Emby.Oppo.dll and Emby.IsoBluray.dll are downloaded, checked (assembly name and version) and copied over the
    /// installed ones; the previous files are kept in the cache folder. Emby must then be restarted.
    /// Administrators only.
    /// </summary>
    [Authenticated(Roles = "Admin")]
    public sealed class UpdateService : IService, IRequiresRequest
    {
        private const string Repository = "run51/emby-oppo-remote";
        private static readonly string[] Assets = { "Emby.Oppo.dll", "Emby.IsoBluray.dll" };
        private sealed class Cached { public DateTime At; public bool Beta; public GithubRelease Release; }
        private static volatile Cached _cache;
        private static int _updating;

        private readonly IJsonSerializer _json;
        private readonly ILogger _logger;
        private readonly IApplicationPaths _paths;

        public UpdateService(IJsonSerializer json, ILogManager logManager, IApplicationPaths paths)
        {
            _json = json;
            _logger = logManager.GetLogger("Oppo");
            _paths = paths;
        }

        public IRequest Request { get; set; }

        private bool Fr => L10n.IsFrench(Request);

        public sealed class GithubRelease
        {
            public string tag_name { get; set; }
            public string html_url { get; set; }
            public string body { get; set; }
            public bool prerelease { get; set; }
            public bool draft { get; set; }
            public List<GithubAsset> assets { get; set; }
        }

        public sealed class GithubAsset
        {
            public string name { get; set; }
            public string browser_download_url { get; set; }
        }

        public async Task<object> Get(CheckUpdate request)
        {
            var info = Installed();
            try
            {
                var release = await Latest(false).ConfigureAwait(false);
                Fill(info, release);
            }
            catch (Exception ex)
            {
                info.Message = L10n.T(Fr, "GitHub could not be reached: ", "GitHub injoignable : ") + ex.Message;
            }
            return info;
        }

        public async Task<object> Post(InstallUpdate request)
        {
            var info = Installed();
            var release = await Latest(true).ConfigureAwait(false);
            Fill(info, release);
            if (!info.Available)
            {
                info.Message = L10n.T(Fr, "Already up to date.", "Déjà à jour.");
                return info;
            }
            var latest = ParseVersion(release.tag_name)?.Core;
            string pluginsDir = _paths.PluginsPath;
            string backupDir = Path.Combine(_paths.CachePath, "oppo-update", info.Current);

            // One update at a time: a second click (or another administrator) must not interleave file copies.
            if (Interlocked.CompareExchange(ref _updating, 1, 0) != 0)
            {
                info.Message = L10n.T(Fr, "An update is already in progress.", "Une mise à jour est déjà en cours.");
                return info;
            }
            var downloaded = new List<(string Temp, string Target)>();
            var replaced = new List<(string Target, string Backup, bool Existed)>();
            try
            {
                Directory.CreateDirectory(backupDir);
                // SHA256SUMS (published since 0.29.0-beta5); older releases have none and are accepted as before.
                Dictionary<string, string> sums = null;
                var sumsAsset = release.assets?.FirstOrDefault(a => string.Equals(a.name, "SHA256SUMS", StringComparison.Ordinal));
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("Emby.Oppo-updater");
                    if (sumsAsset != null) sums = ReleaseSums.Parse(await http.GetStringAsync(sumsAsset.browser_download_url).ConfigureAwait(false));

                    // Download and check everything first, then replace: never leave one plugin updated and not the other.
                    foreach (var name in Assets)
                    {
                        var asset = release.assets?.FirstOrDefault(a => string.Equals(a.name, name, StringComparison.OrdinalIgnoreCase))
                            ?? throw new InvalidDataException(name + L10n.T(Fr, " is missing from the release", " absent de la version"));
                        string temp = Path.Combine(backupDir, name + ".download");
                        downloaded.Add((temp, Path.Combine(pluginsDir, name)));
                        using (var response = await http.GetAsync(asset.browser_download_url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                        {
                            response.EnsureSuccessStatusCode();
                            using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                                await input.CopyToAsync(output).ConfigureAwait(false);
                        }
                        if (new FileInfo(temp).Length == 0) throw new InvalidDataException(name + L10n.T(Fr, ": empty download", " : téléchargement vide"));
                        if (sums != null)
                        {
                            if (!sums.TryGetValue(name, out var expected)) _logger.Info("OPPO: {0} is not listed in SHA256SUMS, not checked", name);
                            else if (!string.Equals(Sha256Of(temp), expected, StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException(name + L10n.T(Fr, ": SHA-256 does not match the release's SHA256SUMS", " : SHA-256 différent de celui de SHA256SUMS"));
                        }
                        var assembly = AssemblyName.GetAssemblyName(temp);
                        if (!string.Equals(assembly.Name, Path.GetFileNameWithoutExtension(name), StringComparison.Ordinal))
                            throw new InvalidDataException(name + L10n.T(Fr, ": unexpected assembly ", " : assemblage inattendu ") + assembly.Name);
                        if (name == "Emby.Oppo.dll" && latest != null && assembly.Version.ToString(3) != latest.ToString(3))
                            throw new InvalidDataException(name + L10n.T(Fr, ": version ", " : version ") + assembly.Version.ToString(3) + " ≠ " + latest.ToString(3));
                    }
                }
                try
                {
                    foreach (var (temp, target) in downloaded)
                    {
                        string backup = Path.Combine(backupDir, Path.GetFileName(target));
                        bool existed = File.Exists(target);
                        if (existed) File.Copy(target, backup, true);
                        replaced.Add((target, backup, existed));
                        File.Copy(temp, target, true);
                    }
                }
                catch (Exception)
                {
                    // The second file could not be written: put back the first one(s) from the backup.
                    foreach (var (target, backup, existed) in replaced)
                    {
                        try { if (existed) File.Copy(backup, target, true); else File.Delete(target); }
                        catch (Exception ex) { _logger.ErrorException("OPPO: could not restore " + target, ex); }
                    }
                    throw;
                }
                foreach (var (temp, _) in downloaded) { try { File.Delete(temp); } catch (Exception) { } }
            }
            catch (Exception ex)
            {
                _logger.ErrorException("OPPO: update to " + release.tag_name + " failed", ex);
                foreach (var (temp, _) in downloaded) { try { File.Delete(temp); } catch (Exception) { } }
                info.Message = L10n.T(Fr, "Update failed: ", "Échec de la mise à jour : ") + ex.Message
                    + (ex is UnauthorizedAccessException || ex is IOException
                        ? L10n.T(Fr, " (the plugins folder cannot be written: copy the files by hand)", " (dossier des plugins non modifiable : copiez les fichiers à la main)") : "");
                return info;
            }
            finally { Interlocked.Exchange(ref _updating, 0); }
            _logger.Info("OPPO: plugins updated from {0} to {1} (previous files in {2}); restart Emby", info.Current, release.tag_name, backupDir);
            info.Installed = true;
            info.Message = L10n.T(Fr, "Version " + release.tag_name.TrimStart('v') + " installed. Restart Emby to use it.",
                "Version " + release.tag_name.TrimStart('v') + " installée. Redémarrez Emby pour l'utiliser.");
            return info;
        }

        private static string Sha256Of(string file)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var stream = File.OpenRead(file))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static UpdateInfo Installed()
        {
            var iso = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Emby.IsoBluray");
            return new UpdateInfo
            {
                Current = VersionOf(typeof(Plugin).Assembly),
                IsoBlurayCurrent = iso == null ? null : VersionOf(iso),
                Beta = Plugin.Instance?.Configuration?.BetaUpdates == true
            };
        }

        private static void Fill(UpdateInfo info, GithubRelease release)
        {
            var latest = ParseVersion(release?.tag_name);
            var current = ParseVersion(info.Current);
            info.Latest = latest?.ToString();
            info.ReleaseUrl = release?.html_url;
            info.Notes = release?.body;
            info.Available = latest != null && current != null && latest.CompareTo(current) > 0;
        }

        /// <summary>
        /// The newest release: GitHub's "latest" (stable only), or with the beta option the newest of the recent
        /// releases, pre-releases included (by version, not by date).
        /// </summary>
        private async Task<GithubRelease> Latest(bool fresh)
        {
            bool beta = Plugin.Instance?.Configuration?.BetaUpdates == true;
            var cached = _cache;
            if (!fresh && cached != null && cached.Release != null && cached.Beta == beta && DateTime.UtcNow - cached.At < TimeSpan.FromMinutes(30)) return cached.Release;
            GithubRelease release;
            if (beta)
            {
                var all = await Fetch<List<GithubRelease>>("/releases?per_page=30").ConfigureAwait(false);
                release = (all ?? new List<GithubRelease>())
                    .Where(r => !r.draft && ParseVersion(r.tag_name) != null)
                    .OrderByDescending(r => ParseVersion(r.tag_name))
                    .FirstOrDefault();
            }
            else
            {
                release = await Fetch<GithubRelease>("/releases/latest").ConfigureAwait(false);
            }
            _cache = new Cached { At = DateTime.UtcNow, Beta = beta, Release = release };
            return release;
        }

        private async Task<T> Fetch<T>(string path)
        {
            var request = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repository + path);
            request.UserAgent = "Emby.Oppo-updater";
            request.Accept = "application/vnd.github+json";
            request.Timeout = 15000;
            using (var response = await request.GetResponseAsync().ConfigureAwait(false))
            using (var stream = response.GetResponseStream())
                return _json.DeserializeFromStream<T>(stream);
        }

        /// <summary>The assembly's full version, beta suffix included ("0.28.0-beta3"), from its informational version.</summary>
        private static string VersionOf(Assembly assembly)
        {
            var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            var parsed = ParseVersion(info);
            return parsed != null ? parsed.ToString() : assembly.GetName().Version.ToString(3);
        }

        internal static SemVersion ParseVersion(string text) => SemVersion.Parse(text);
    }

    /// <summary>Reads the release's SHA256SUMS (the format of <c>sha256sum</c>).</summary>
    internal static class ReleaseSums
    {
        /// <summary>"hash  name" or "hash *name" per line into name → hash (lower case).</summary>
        internal static Dictionary<string, string> Parse(string text)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var raw in (text ?? "").Split('\n'))
            {
                var line = raw.Trim();
                int space = line.IndexOf(' ');
                if (space != 64) continue;
                string name = line.Substring(space + 1).TrimStart(' ', '*');
                if (name.Length > 0) result[Path.GetFileName(name)] = line.Substring(0, 64).ToLowerInvariant();
            }
            return result;
        }
    }

    /// <summary>
    /// "1.2.3" or "1.2.3-beta4" (a leading "v" and a "+build" part are ignored). A pre-release comes before its release
    /// (0.28.0-beta3 &lt; 0.28.0); pre-release labels compare by their letters, then by their number (beta2 &lt; beta10).
    /// </summary>
    public sealed class SemVersion : IComparable<SemVersion>
    {
        public Version Core { get; private set; }
        public string Pre { get; private set; }

        public static SemVersion Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string v = text.Trim().TrimStart('v', 'V');
            int plus = v.IndexOf('+');
            if (plus >= 0) v = v.Substring(0, plus);
            string pre = "";
            int dash = v.IndexOf('-');
            if (dash >= 0) { pre = v.Substring(dash + 1); v = v.Substring(0, dash); }
            if (!Version.TryParse(v, out var parsed)) return null;
            return new SemVersion { Core = new Version(parsed.Major, parsed.Minor, Math.Max(0, parsed.Build)), Pre = pre };
        }

        public int CompareTo(SemVersion other)
        {
            if (other == null) return 1;
            int c = Core.CompareTo(other.Core);
            if (c != 0) return c;
            if (Pre.Length == 0) return other.Pre.Length == 0 ? 0 : 1;
            if (other.Pre.Length == 0) return -1;
            var a = Pre.Split('.'); var b = other.Pre.Split('.');
            for (int i = 0; i < Math.Min(a.Length, b.Length); i++)
            {
                c = ComparePart(a[i], b[i]);
                if (c != 0) return c;
            }
            return a.Length.CompareTo(b.Length);
        }

        private static int ComparePart(string a, string b)
        {
            string la = a.TrimEnd("0123456789".ToCharArray()), lb = b.TrimEnd("0123456789".ToCharArray());
            int c = string.CompareOrdinal(la, lb);
            if (c != 0) return c;
            long.TryParse(a.Substring(la.Length), out long na);
            long.TryParse(b.Substring(lb.Length), out long nb);
            return na.CompareTo(nb);
        }

        public override string ToString() => Core.ToString(3) + (Pre.Length > 0 ? "-" + Pre : "");
    }
}
