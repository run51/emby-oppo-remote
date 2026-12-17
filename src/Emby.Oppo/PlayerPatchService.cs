using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Emby.Oppo.Oppo;
using MediaBrowser.Controller.Net;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Serialization;
using MediaBrowser.Model.Services;

namespace Emby.Oppo
{
    // ---- The player patch's own update requests (update.sh on the player, no Emby account): SERVER in its server.conf
    // is http://EMBY:PORT/emby/Oppo/Patch, so "$SERVER/api/oppo-patch/…" lands here. Read only, plus the report.

    [Route("/Oppo/Patch/api/oppo-patch/manifest", "GET", Summary = "The player patch's update: version and MD5 of the patch served (read by update.sh on the OPPO)")]
    [Unauthenticated]
    public sealed class PatchManifest
    {
        public string Have { get; set; }
        public string Mchfix { get; set; }
    }

    [Route("/Oppo/Patch/api/oppo-patch/bundle.tar.gz", "GET", Summary = "The player patch's update: the patch (AutoScript/…, tar.gz)")]
    [Unauthenticated]
    public sealed class PatchBundle { }

    [Route("/Oppo/Patch/api/oppo-patch/report", "GET", Summary = "The player patch's update: how it went (sent by update.sh)")]
    [Unauthenticated]
    public sealed class PatchReport
    {
        public string Have { get; set; }
        public string Mchfix { get; set; }
        public string Event { get; set; }
        public string To { get; set; }
        public string Result { get; set; }
    }

    // ---- The settings page (administrators)

    [Route("/Oppo/Vidinfo/Status", "GET", Summary = "vidinfo on each OPPO: active (and who keeps it up to date), or what installing it needs (SSH)")]
    public sealed class VidinfoStatusRequest : IReturn<VidinfoStatusResult> { }

    [Route("/Oppo/Vidinfo/Install", "POST", Summary = "Installs vidinfo on a jailbroken OPPO over SSH (the player patch, vidinfo only)")]
    public sealed class VidinfoInstall : IReturn<VidinfoInstallResult>
    {
        public string Address { get; set; }
    }

    [Route("/Oppo/Vidinfo/UsbStick", "GET", Summary = "The USB stick that installs vidinfo (zip: AutoScript for the root of a stick)")]
    public sealed class VidinfoUsbStick { }

    public sealed class VidinfoPlayer
    {
        public string Name { get; set; }
        public string Address { get; set; }
        /// <summary>"active", "missing", "off" (does not answer, never seen), or "" (no address).</summary>
        public string State { get; set; }
        /// <summary>Active: "emby", "music", "dac", "patch", "dvmkv".</summary>
        public string By { get; set; }
        public string Version { get; set; }
        /// <summary>Missing: "ok", "password", "none".</summary>
        public string Ssh { get; set; }
        public string PatchVersion { get; set; }
        public string PatchApp { get; set; }
        /// <summary>The state shown is the last known one: the player does not answer now.</summary>
        public bool Stale { get; set; }
        /// <summary>Unix time of that state.</summary>
        public long At { get; set; }
        /// <summary>The patch's last update outcome reported here ("updated" / "failed" and its result), if recent.</summary>
        public string LastUpdate { get; set; }
        /// <summary>"203", "205" or null (never read): from the player's getmainfirmwareversion, cached for standby.</summary>
        public string Model { get; set; }
    }

    public sealed class VidinfoStatusResult
    {
        public VidinfoPlayer[] Players { get; set; } = Array.Empty<VidinfoPlayer>();
        /// <summary>A patch that installs vidinfo alone is available (from GitHub, or OPPO_PATCH_DIR).</summary>
        public bool PatchReady { get; set; }
        /// <summary>The patch served (its version), even if too old to be installed.</summary>
        public string PatchVersion { get; set; }
        /// <summary>SERVER of the patch's server.conf: this Emby server as the player reaches it.</summary>
        public string ServerUrl { get; set; }
    }

    public sealed class VidinfoInstallResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string[] Log { get; set; } = Array.Empty<string>();
    }

    internal static class PatchResults
    {
        private static readonly MethodInfo StreamResult = typeof(IHttpResultFactory).GetMethod("GetResult",
            new[] { typeof(IRequest), typeof(Stream), typeof(string), typeof(IDictionary<string, string>) })
            ?? throw new MissingMethodException("IHttpResultFactory.GetResult(IRequest, Stream, string, IDictionary)");

        /// <summary>A stream as the answer (called through reflection, as in OppoRemoteService).</summary>
        public static object Stream(IHttpResultFactory factory, IRequest request, Stream stream, string contentType, string fileName = null)
        {
            var headers = new Dictionary<string, string> { ["Cache-Control"] = "no-store" };
            if (fileName != null) headers["Content-Disposition"] = "attachment; filename=\"" + fileName + "\"";
            return StreamResult.Invoke(factory, new object[] { request, stream, contentType, headers });
        }

        public static object Text(IHttpResultFactory factory, IRequest request, string text) =>
            Stream(factory, request, new MemoryStream(Encoding.UTF8.GetBytes(text)), "text/plain; charset=utf-8");
    }

    /// <summary>
    /// The update requests of the player patch installed by this plugin (<see cref="PlayerPatch"/>): unauthenticated,
    /// as OPPO USB Music's (the player has no Emby account), but only for the configured players' addresses. They give only the public patch and record its reports.
    /// </summary>
    public sealed class PlayerPatchUpdateService : IService, IRequiresRequest
    {
        private readonly IHttpResultFactory _resultFactory;

        public PlayerPatchUpdateService(IHttpResultFactory resultFactory)
        {
            _resultFactory = resultFactory;
        }

        public IRequest Request { get; set; }

        /// <summary>Only the configured players (their address, as the TV page does) may use these routes: update.sh runs on the player itself.</summary>
        private void OnlyPlayers()
        {
            if (Emby.Oppo.TvPage.TvPageAccess.Player(Request.RemoteIp?.ToString(), Emby.Oppo.TvPage.TvPageHost.Players()) == null)
                throw new System.Security.SecurityException("not a configured player");
        }

        public async Task<object> Get(PatchManifest request)
        {
            OnlyPlayers();
            if (!string.IsNullOrEmpty(request.Have))
                PlayerPatch.Record(Request.RemoteIp?.ToString(), request.Have, request.Mchfix, "check", null, null);
            var meta = await PlayerPatch.Ensure().ConfigureAwait(false);
            if (meta == null || !meta.Emby) throw new FileNotFoundException("no player patch");   // 404: update.sh tries again later
            return PatchResults.Text(_resultFactory, Request, "version=" + meta.Version + "\nmd5=" + meta.Md5 + "\n");
        }

        public object Get(PatchBundle request)
        {
            OnlyPlayers();
            if (!File.Exists(PlayerPatch.BundlePath)) throw new FileNotFoundException("no player patch");
            return PatchResults.Stream(_resultFactory, Request, new FileStream(PlayerPatch.BundlePath, FileMode.Open, FileAccess.Read, FileShare.Read),
                "application/gzip");
        }

        public object Get(PatchReport request)
        {
            OnlyPlayers();
            if (request.Event != "updated" && request.Event != "failed") throw new ArgumentException("event");
            PlayerPatch.Record(Request.RemoteIp?.ToString(), request.Have, request.Mchfix, request.Event, request.To, request.Result);
            return PatchResults.Text(_resultFactory, Request, "ok\n");
        }
    }

    /// <summary>vidinfo on each player, for the settings page (administrators only).</summary>
    [Authenticated(Roles = "Admin")]
    public sealed class VidinfoService : IService, IRequiresRequest
    {
        private readonly IJsonSerializer _json;
        private readonly ILogger _logger;
        private readonly IHttpResultFactory _resultFactory;

        public VidinfoService(IJsonSerializer json, ILogManager logManager, IHttpResultFactory resultFactory)
        {
            _json = json;
            _logger = logManager.GetLogger("Oppo");
            _resultFactory = resultFactory;
        }

        public IRequest Request { get; set; }

        private bool Fr => L10n.IsFrench(Request);

        /// <summary>The configured players: the main one, then the others (name, address).</summary>
        private static List<(string Name, string Address)> Players()
        {
            var config = Plugin.Instance.Configuration;
            var list = new List<(string, string)>();
            if (!string.IsNullOrWhiteSpace(config.OppoAddress)) list.Add((config.DeviceName, config.OppoAddress.Trim()));
            int n = 1;
            foreach (var p in config.ExtraPlayers ?? Array.Empty<PlayerSettings>())
            {
                n++;
                if (p == null || string.IsNullOrWhiteSpace(p.Address)) continue;
                list.Add((string.IsNullOrWhiteSpace(p.Name) ? "OPPO " + n : p.Name.Trim(), p.Address.Trim()));
            }
            return list;
        }

        public async Task<object> Get(VidinfoStatusRequest request)
        {
            var meta = await PlayerPatch.Ensure().ConfigureAwait(false);
            string password = Plugin.Instance.Configuration.SshPassword ?? "";
            var players = Players();
            var probes = await Task.WhenAll(players.Select(p => PlayerPatch.Check(p.Address, password))).ConfigureAwait(false);
            var result = new VidinfoStatusResult
            {
                PatchReady = meta != null && meta.Emby,
                PatchVersion = meta?.Version,
                ServerUrl = ServerUrl(Request),
            };
            var models = await Task.WhenAll(players.Select(async p =>
            {
                using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(4)))
                    return await new OppoClient(p.Address, _json, _logger).GetModel(cts.Token).ConfigureAwait(false);
            })).ConfigureAwait(false);
            result.Players = players.Select((p, i) =>
            {
                var probe = probes[i];
                var seen = probe.Seen;
                var rep = probe.Report;
                return new VidinfoPlayer
                {
                    Name = p.Name,
                    Address = p.Address,
                    State = seen?.State ?? "off",
                    By = seen?.By,
                    Version = seen?.Version,
                    Ssh = seen?.Ssh,
                    PatchVersion = seen?.PatchVersion,
                    PatchApp = seen?.PatchApp,
                    Model = models[i],
                    Stale = probe.Off && seen != null,
                    At = seen?.At ?? 0,
                    LastUpdate = rep != null && (rep.Event == "updated" || rep.Event == "failed") ? rep.Event + ": " + rep.Result : null,
                };
            }).ToArray();
            return result;
        }

        public async Task<object> Post(VidinfoInstall request)
        {
            var config = Plugin.Instance.Configuration;
            string host = (request.Address ?? "").Trim();
            if (!Players().Any(p => string.Equals(p.Address, host, StringComparison.OrdinalIgnoreCase)))
                return new VidinfoInstallResult { Message = L10n.T(Fr, "This OPPO is not in the settings (save them first).", "Cet OPPO n'est pas dans les réglages (enregistrez-les d'abord).") };
            // Not while a film plays (the installer starts vidinfo and writes the player's boot files).
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
            {
                var status = await new OppoClient(host, _json, _logger).GetStatus(cts.Token).ConfigureAwait(false);
                if (status.IsPlaying)
                    return new VidinfoInstallResult { Message = L10n.T(Fr, "A film is playing on this OPPO: install vidinfo once it is stopped.", "Un film est en cours sur cet OPPO : installez vidinfo une fois qu'il est arrêté.") };
            }
            string server = ServerUrl(Request);
            var r = await PlayerPatch.Install(host, config.SshPassword ?? "", server).ConfigureAwait(false);
            string message;
            switch (r.Code)
            {
                case "installed":
                    message = L10n.T(Fr, "✔ vidinfo is installed and running. It now updates itself from Emby (" + server + ") at every start of the player.",
                        "✔ vidinfo est installé et actif. Il se met désormais à jour tout seul depuis Emby (" + server + ") à chaque démarrage du lecteur.");
                    if (r.Tile)
                        message += L10n.T(Fr, " The Home menu's Favourites tile becomes \"Emby\" (the Emby page on the TV; after the player's next start if it does not show at once).",
                            " La tuile Favoris du menu d'accueil devient « Emby » (la page Emby sur la télé ; au prochain démarrage du lecteur si elle n'apparaît pas tout de suite).");
                    break;
                case "present":
                    message = L10n.T(Fr, "This OPPO already has the player patch from another app (version " + r.Detail + "), which brings vidinfo and keeps it up to date: it was left as it is.",
                        "Cet OPPO a déjà le patch du lecteur installé par une autre application (version " + r.Detail + "), qui apporte vidinfo et le tient à jour : il est laissé tel quel.");
                    break;
                case "no_patch":
                    message = L10n.T(Fr, "The player patch that installs vidinfo alone is not available yet" + (r.Detail != null ? " (latest release: patch " + r.Detail + ")" : " (GitHub not reached)") + ".",
                        "Le patch du lecteur qui installe vidinfo seul n'est pas encore disponible" + (r.Detail != null ? " (dernière version publiée : patch " + r.Detail + ")" : " (GitHub injoignable)") + ".");
                    break;
                case "fetch":
                    message = L10n.T(Fr, "✘ The OPPO cannot reach this Emby server at " + server + " (firewall, Docker network?): its updates would not reach it either.",
                        "✘ L'OPPO ne joint pas ce serveur Emby à l'adresse " + server + " (pare-feu, réseau Docker ?) : ses mises à jour ne le joindraient pas non plus.");
                    break;
                case "ssh":
                    message = "✘ " + PlayerRestart.Explain(r.Ssh, r.Detail, Fr);
                    break;
                default:
                    message = L10n.T(Fr, "✘ Not installed: ", "✘ Non installé : ") + r.Detail;
                    break;
            }
            return new VidinfoInstallResult { Success = r.Success, Message = message, Log = r.Log };
        }

        public object Get(VidinfoUsbStick request)
        {
            byte[] zip;
            try { zip = PlayerPatch.StickZip(ServerUrl(Request)); }
            catch (InvalidOperationException) { throw new FileNotFoundException("no player patch"); }
            return PatchResults.Stream(_resultFactory, Request, new MemoryStream(zip), "application/zip", "emby-oppo-vidinfo-usb-stick.zip");
        }

        /// <summary>
        /// This Emby server as the player reaches it, + /emby/Oppo/Patch (server.conf's SERVER; plain HTTP: the player's
        /// curl). The browser's own address when it reached Emby directly over HTTP at an IPv4 address (no reverse proxy:
        /// in Docker, Emby's own idea of its address may be the container's); else Emby's local address and HTTP port.
        /// </summary>
        internal static string ServerUrl(IRequest request)
        {
            string host = Header(request, "Host");
            bool proxied = !string.IsNullOrEmpty(Header(request, "X-Forwarded-For")) || !string.IsNullOrEmpty(Header(request, "X-Forwarded-Proto"));
            bool secure = false;
            try { secure = request.IsSecureConnection; } catch (Exception) { }
            var m = Regex.Match(host ?? "", @"^(\d{1,3}(?:\.\d{1,3}){3})(?::(\d{1,5}))?$");
            if (m.Success && !secure && !proxied && !m.Groups[1].Value.StartsWith("127.", StringComparison.Ordinal))
                return "http://" + m.Groups[1].Value + ":" + (m.Groups[2].Success ? m.Groups[2].Value : "80") + "/emby" + PlayerPatch.ServerPath;
            string address = OppoEntryPoint.Current?.ServerAddress;
            int port = 8096;
            try { port = L10n.ServerConfig?.Configuration?.HttpServerPortNumber ?? 8096; } catch (Exception) { }
            if (string.IsNullOrEmpty(address)) address = m.Success ? m.Groups[1].Value : "localhost";
            return "http://" + address + ":" + port + "/emby" + PlayerPatch.ServerPath;
        }

        private static string Header(IRequest request, string name)
        {
            try
            {
                var headers = request?.Headers;
                if (headers == null) return null;
                string value = headers.Get(name);
                if (value != null) return value.Trim();
                foreach (var key in headers.Keys)
                    if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return headers.Get(key)?.Trim();
            }
            catch (Exception ex) { PlayerPatch.Debug("OPPO: request header not read: {0}", ex.Message); }
            return null;
        }
    }
}
