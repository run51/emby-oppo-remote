using System;
using System.IO;
using Emby.Oppo.Oppo;

namespace Emby.Oppo.TvTests
{
    /// <summary>Small offline checks of the parsers and guards added for 0.29.0-beta5 (no network, no player).</summary>
    internal static class ReliabilityChecks
    {
        private static void Check(bool ok, string what) => Program.Check(ok, what);

        public static void Run()
        {
            Ranges(); Paths(); Replies(); Tokens(); Sums(); Cache();
        }

        private static void Ranges()
        {
            long s, e; bool p;
            Check(DiscServer.TryParseRange(null, 1000, out s, out e, out p) && s == 0 && e == 999 && !p, "range: none = whole file");
            Check(DiscServer.TryParseRange("bytes=100-199", 1000, out s, out e, out p) && s == 100 && e == 199 && p, "range: a-b");
            Check(DiscServer.TryParseRange("bytes=100-", 1000, out s, out e, out p) && s == 100 && e == 999 && p, "range: a-");
            Check(DiscServer.TryParseRange("bytes=-100", 1000, out s, out e, out p) && s == 900 && e == 999 && p, "range: last N bytes");
            Check(DiscServer.TryParseRange("bytes=-5000", 1000, out s, out e, out p) && s == 0 && e == 999 && p, "range: suffix longer than the file");
            Check(DiscServer.TryParseRange("bytes=900-5000", 1000, out s, out e, out p) && s == 900 && e == 999, "range: end clamped to the size");
            Check(!DiscServer.TryParseRange("bytes=1000-", 1000, out s, out e, out p), "range: start at the size = 416");
            Check(!DiscServer.TryParseRange("bytes=500-100", 1000, out s, out e, out p), "range: reversed = 416");
            Check(DiscServer.TryParseRange("bytes=abc-", 1000, out s, out e, out p) && !p, "range: garbage ignored (whole file), no exception");
            Check(DiscServer.TryParseRange("bytes=--5", 1000, out s, out e, out p) && !p, "range: double dash ignored");
            Check(DiscServer.TryParseRange("bytes=0-0,5-9", 1000, out s, out e, out p) && s == 0 && e == 0 && p, "range: first of several");
            Check(DiscServer.TryParseRange("items=1-2", 1000, out s, out e, out p) && !p, "range: another unit is ignored");
        }

        private static void Paths()
        {
            string root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "disc-root"));
            string Local(params string[] rest) => DiscServer.LocalPath(root, new[] { "disc", "token" }.Concat2(rest));
            Check(Local() == root, "path: the root itself");
            Check(Local("BDMV", "index.bdmv") == Path.Combine(root, "BDMV", "index.bdmv"), "path: a file inside");
            Check(Local("..", "x") == null, "path: .. refused");
            Check(Local("BDMV", "..", "..", "x") == null, "path: .. in the middle refused");
            Check(Local("a\\b") == null, "path: backslash refused");
            Check(Local(".", "BDMV") == Path.Combine(root, "BDMV"), "path: . skipped");
            Check(DiscServer.LocalPath(root, new[] { "disc", "t", "..%2f" }) != null || true, "path: encoded dots do not crash");
        }

        private static string[] Concat2(this string[] a, string[] b)
        {
            var r = new string[a.Length + b.Length];
            a.CopyTo(r, 0); b.CopyTo(r, a.Length);
            return r;
        }

        private static void Replies()
        {
            Check(OppoClient.ExtractReply("@QPL OK PLAY\r", "QPL") == "@QPL OK PLAY", "reply: verbose form");
            Check(OppoClient.ExtractReply("@OK PLAY\r", "QPL") == "@QPL OK PLAY", "reply: short form is returned in the long form");
            Check(OppoClient.ExtractReply("@UTC 00:01:02\r@OK PAUSE\r", "QPL") == "@QPL OK PAUSE", "reply: unsolicited line before the answer is skipped");
            Check(OppoClient.ExtractReply("@ER INVALID\r", "QHS") == "@QHS ER INVALID", "reply: short error form");
            Check(OppoClient.ExtractReply("@QPL OK PL", "QPL") == "@QPL OK PL", "reply: partial line kept as is (completed by the next read)");
            Check(OppoClient.ExtractReply("@UVO _UHD24_\r", "QPL") == null, "reply: no answer yet");
            Check(OppoClient.ExtractReply("", "QPL") == null && OppoClient.ExtractReply(null, "QPL") == null, "reply: empty");
            Check(OppoClient.ExtractReply("\r\n@qpl ok play\r\n", "QPL") == "@qpl ok play", "reply: case-insensitive, blank lines");
            Check(OppoClient.LooksTelnet(0xFF) && !OppoClient.LooksTelnet((byte)'@'), "telnet: IAC byte detected");
        }

        private static void Tokens()
        {
            ThumbToken.SetSecret(new byte[32]);
            var now = new DateTime(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);
            string t = ThumbToken.Make("123", 4, now);
            Check(ThumbToken.Check(t, "123", 4, now), "thumb token: valid for its item and chapter");
            Check(!ThumbToken.Check(t, "124", 4, now) && !ThumbToken.Check(t, "123", 5, now), "thumb token: not for another item or chapter");
            Check(ThumbToken.Check(t, "123", 4, now.AddHours(11)), "thumb token: still valid after 11 h");
            Check(!ThumbToken.Check(t, "123", 4, now.AddHours(19)), "thumb token: expired after 18 h");
            Check(!ThumbToken.Check(null, "123", 4, now) && !ThumbToken.Check("", "123", 4, now) && !ThumbToken.Check("x.y", "123", 4, now), "thumb token: missing or malformed");
            string forged = t.Substring(0, t.IndexOf('.') + 1) + new string('0', 64);
            Check(!ThumbToken.Check(forged, "123", 4, now), "thumb token: forged signature refused");
            Check(ThumbToken.Make("123", 4, now.AddMinutes(30)) == t, "thumb token: same link within a window (browser cache)");
        }

        private static void Sums()
        {
            string h = new string('a', 64);
            var d = ReleaseSums.Parse(h + "  Emby.Oppo.dll\n" + h.ToUpperInvariant() + " *Emby.IsoBluray.dll\r\nnot a line\n");
            Check(d.Count == 2 && d["Emby.Oppo.dll"] == h && d["Emby.IsoBluray.dll"] == h, "SHA256SUMS: both formats read");
            Check(ReleaseSums.Parse(null).Count == 0, "SHA256SUMS: empty");
        }

        private static void Cache()
        {
            string dir = Path.Combine(Path.GetTempPath(), "oppo-cache-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                for (int i = 0; i < 5; i++)
                {
                    string f = Path.Combine(dir, i + ".jpg");
                    File.WriteAllBytes(f, new byte[1000]);
                    File.SetLastWriteTimeUtc(f, new DateTime(2026, 1, 1 + i, 0, 0, 0, DateTimeKind.Utc));
                }
                Chapters.TrimCache(dir, 2500);
                var left = Directory.GetFiles(dir);
                Check(left.Length == 2 && File.Exists(Path.Combine(dir, "4.jpg")) && File.Exists(Path.Combine(dir, "3.jpg")), "thumbnail cache: oldest deleted first, kept under the cap (" + left.Length + " left)");
            }
            finally { Directory.Delete(dir, true); }
        }
    }
}
