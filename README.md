# Emby × OPPO UDP-203/205

Two Emby Server plugins and an Android app to play your library on an **OPPO UDP-203 / UDP-205** (or a compatible clone) straight from Emby. Supported sources are Blu-ray / UHD / DVD ISOs, BDMV and VIDEO_TS folders, MKV and other files. The OPPO plays the original file, so you keep full-quality audio and video, menus and Dolby Vision. Emby keeps track of progress.

Written from scratch using the OPPO's public IP control protocol and Emby's public plugin API. No third-party code is included.

**New in 0.28: a new look for the web remote** (glass panels, five tabs on a phone, format labels, appearance settings), **beta updates** on request in the settings page, and **updates from Package Center** on Synology (see [On a Synology NAS](#on-a-synology-nas)).

**New in 0.27: vidinfo installed by the plugin.** On a jailbroken UDP-203 or UDP-205 (203 not tested yet), *Player → Player information (vidinfo)* installs it (over SSH, or with a USB stick when the player has no SSH) and keeps it up to date (see [vidinfo](#jailbreak-vidinfo)).

**New in 0.26.1: a Synology package.** With Emby Server from Package Center, `EmbyOppoIntegration-<version>.spk` installs both plugins through **Package Center → Manual Install** (see [On a Synology NAS](#on-a-synology-nas)).

**New in 0.26: several OPPO players** in Emby's **Play on…** menu, each under its own name (*Player → Other OPPO players*).

**New in 0.24: a redesigned remote.** The film's artwork behind every page, a colour taken from each film's poster, a playback screen that fits a phone without scrolling, French trailers, an input screen for the OPPO, and what the OPPO and the amplifier really output. See the [screenshots](#screenshots) and the [changelog](CHANGELOG.md).

The interface is available in **English and French**. The language follows the device or browser, and you can change it in the remote's settings.

## What's inside

| Component | What it does |
|---|---|
| **Emby.Oppo** (plugin) | **Playback:** adds the OPPO to Emby's "Play on…" menu. The player plays the original file, either sent over DLNA by the plugin (with the OPPO player patch 1.6.0 or later, see below) or from your share over NFS or SMB. Position is reported back to Emby, so resume and watched status work.<br>**Playback options:** audio and subtitle track selection, multi-disc titles, "Movie without menus" for Blu-ray discs, optional webhook for home automation.<br>**Web remote:** browse your libraries (filters by genre, era, video: 4K / Dolby Vision / HDR / 3D, audio: Dolby Atmos / DTS:X / TrueHD / DTS-HD MA / 7.1, duration), open a title page (format badges, including Atmos and DTS:X found in the audio itself), then control playback: chapter thumbnails, what the OPPO outputs as it reports it (resolution and frame rate, HDR or Dolby Vision, sound track) and what the amplifier decodes, transport keys, a D-pad, the OPPO's input and a "Showtime" power scene. French trailers with your own TheMovieDb key.<br>**Updates:** from the plugin's settings page, in one click. |
| **Emby.IsoBluray** (plugin) | Reads inside Blu-ray ISOs and BDMV folders (UDF 2.50, MPLS playlists). Emby then shows the real audio and subtitle tracks, the correct runtime and the format (UHD, HDR…). Blu-ray 3D discs are marked as 3D. |
| **Android apps** | Fullscreen app for the web remote, with voice search and lock-screen media controls. It comes in two editions:<ul><li>**OPPO**: no home automation.</li><li>**OPPO Home**: adds Showtime, All off and the amplifier volume. The phone's volume keys control the amplifier while the app is open, and while a movie plays even with the screen locked.</li></ul>The interface is served by the plugin, so it updates without reinstalling the app. |

## Screenshots

The web remote, which is also what both Android apps show (0.24, in English; titles and summaries come from the Emby library):

<p>
  <img src="docs/screenshots/phone-home.jpg" width="200" alt="Home: the film to resume, the OPPO card with Showtime, recent and favourite films, the mini player">
  <img src="docs/screenshots/phone-library.jpg" width="200" alt="Library grid with 4K / Dolby Vision / HDR10 badges, sorting and filters">
  <img src="docs/screenshots/phone-title.jpg" width="200" alt="Film page: trailer label, disc and audio formats, Resume and From the start, audio and subtitle tracks">
  <img src="docs/screenshots/phone-player.jpg" width="200" alt="Playback: the chapter's picture with the progress bar, what the OPPO and the amplifier output, transport keys, chapters, D-pad, Denon volume">
</p>

On a tablet or a computer in landscape, the library is on the left and the remote stays on the right:

<img src="docs/screenshots/tablet-title-remote.jpg" width="820" alt="Tablet layout: film page with the remote on the right">

<img src="docs/screenshots/tablet-player.jpg" width="820" alt="Tablet layout: now playing, with the OPPO and amplifier output lines and the chapters">

## Installing the plugins

Emby has no catalog for third-party plugins: they are installed by copying the DLL files into the `plugins` folder **of the computer or NAS that runs your Emby server**. Not the Plugins page of the dashboard, and not another computer where you only watch Emby.

1. Download `Emby.Oppo.dll` and `Emby.IsoBluray.dll` from the [Releases](../../releases) page. On Windows, right-click each file → **Properties** → tick **Unblock** if it is there.
2. Copy them into the `plugins` folder of your Emby configuration:
   - **Docker:** `<config volume>/plugins/` (the folder mapped to `/config`)
   - **Linux:** `/var/lib/emby/plugins/`
   - **Windows:** `%AppData%\Emby-Server\programdata\plugins\`
   - **Synology:** see below (a package for Emby Server from Package Center).
3. Restart Emby. Both plugins appear under **Dashboard → Plugins**.
4. Run *Dashboard → Scheduled tasks → "Blu-ray: tracks and runtimes"* once (see [Scheduled tasks](#scheduled-tasks)).

### On a Synology NAS

First check how Emby is installed: if **Emby Server** is listed in **Package Center → Installed**, use the Synology package. Use the Container Manager method only if Emby already runs as a container (there is no need to install Container Manager otherwise).

**Emby from Package Center: the Synology package** (DSM 7, contributed by AceOfSnakes):

1. Download `EmbyOppoIntegration-<version>.spk` from the [Releases](../../releases) page.
2. **Package Center → Manual Install**, choose the file, and confirm the warning about a package from outside Synology.
3. Optional step: an Emby API key (*Dashboard → Advanced → API Keys → New Api Key*) and Emby's HTTP port (8096), so that the package restarts Emby by itself. Left empty, restart Emby yourself (**Package Center → Emby Server → Stop**, then **Run**).
4. Run *Dashboard → Scheduled tasks → "Blu-ray: tracks and runtimes"* once (see [Scheduled tasks](#scheduled-tasks)).

**Updates from Package Center** (suggested and set up by AceOfSnakes): add this project as a package source, and Package Center offers each new stable version like any other package.

1. **Package Center → Settings → Package Sources → Add**: name `Emby OPPO`, location `https://run51.github.io/emby-oppo-remote/index.json`.
2. The package is not signed by Synology: in **Package Center → Settings → General → Trust Level**, choose **Any publisher** if Package Center does not show it.
3. New stable versions then appear under **Package Center → Installed** (betas are not published there: install them by hand).

Without the package source, later stable updates are done from the plugin's page, as with any install (see [Updating](#updating)): Package Center keeps showing the version of the package you installed, which does not matter. A newer `.spk` can also be installed over it the same way (the API key is kept); that is also how to install a beta. **Uninstall** in Package Center removes both plugins and restarts Emby.

**Emby in Container Manager (Docker):**

1. In **Container Manager → Container**, open the Emby container → **Settings** → **Volume**, and note the folder mapped to `/config` (for example `docker/emby/config`).
2. In **File Station**, open that folder, then its `plugins` folder, and **Upload** the two DLL files.
3. In Container Manager, select the Emby container → **Action → Restart**.

Developed and tested with Emby Server 4.10 on Linux (Docker on a Synology NAS). The plugins are built against the 4.9 API, so 4.9 should work too. Windows servers should work (Windows paths are supported in the mappings) but have not been tested yet: feedback welcome.

## Configuration (Dashboard → Plugins → OPPO)

Open this page in a **web browser** (`http://<server>:8096`): plugin settings pages may not open in the Emby apps. Until the OPPO address is set, the remote shows "OPPO not set up".

<img src="docs/screenshots/settings.jpg" width="600" alt="Settings page: the player's address, its vidinfo status, then how the OPPO plays your films (over DLNA, recommended, with a Test DLNA button; or from a network share), optional sections folded">

- **OPPO address**
  - Give the player a fixed IP address.
  - On the OPPO: **Setup → Network Setup → IP Control: On**, and **Setup → Device Setup → Standby Mode: Network Standby**, so that Emby can turn it on.
  - Click **Test the connection**: it tells whether the player answers (on or in standby) and, if not, why (connection refused: IP control off or another device already connected, the player accepting only one; no answer: wrong address, player off without network standby, or the Emby container cannot reach your network…).
  - **Jailbroken players with the jb_overlay:** the overlay's Telnet must be **off**, otherwise it takes port 23 at boot and the OPPO's IP control cannot use it, even with IP Control "On" in the menus (the remote then shows "OPPO unreachable" and movies take minutes to start). See [Jailbreak: turn the overlay's Telnet off](#jailbreak-turn-the-overlays-telnet-off).
- **How the OPPO plays your films**: choose one of the two.
  - **Over DLNA** (recommended): needs the OPPO player patch 1.6.0 or later on the player (below). Nothing else to set: click **Test DLNA**. The share mappings are then an optional fallback, folded away.
  - **From a network share**: the OPPO mounts your film folders over NFS or SMB (path mappings below).
- **Path mappings** (share mode, or as a fallback in DLNA mode): for each library folder, tell the plugin how the OPPO can reach it.

  | Path as seen by Emby | Protocol | Server | Share |
  |---|---|---|---|
  | `/volume1/Movies` | NFS | `192.168.1.10` | `volume1/Movies` |
  | `/mnt/movies` | SMB | `nas.local` | `Movies` (+ username and password) |

  The network share is the way to play on a player with neither the player patch nor the mod, or when DLNA fails.
  **Emby on Windows:** the OPPO cannot use NFS with Windows (no NFS server) and only speaks SMB 1, which Windows 10/11 disables. Use **Play over DLNA** (below) if the player has the player patch 1.6.0 or later (or the oppo-dv-mkv mod). Otherwise, turn SMB 1 on in Windows (*Turn Windows features on or off* → *SMB 1.0/CIFS File Sharing Support*, all its boxes, then restart; SMB 1 is an old protocol, keep it to your home network), share the movies folder and enter its share name (not a drive path) with a Windows username and password; or share the movies from a NAS.
- **Play over DLNA** (recommended with the player patch 1.6.0 or later)
  - Needs the **OPPO player patch 1.6.0 or later** (run51/oppo-udp205-usb-dac-7.1) on the player: installed by OPPO USB Music or by the Windows app (OPPO DAC 7.1), or kept up to date by this plugin on a jailbroken player (see *Player information (vidinfo)*). The patch plays ISO files, Blu-ray and DVD folders and the "movie only" reduced disc over DLNA as discs, with pause, resume, seek, stop and disc replacement, and nothing to set up. Or the [oppo-dv-mkv](https://github.com/fandangos/oppo-dv-mkv) mod with **DLNA Disc Images** on (Setup → Extras); when both are installed, the patch takes over that part when nothing unexpected is found, else the mod's hook keeps working.
  - **Dolby Vision MKV** still needs the oppo-dv-mkv mod: the player patch leaves MKV files unchanged. A player that already has the mod keeps working.
  - The plugin then serves the movie itself and sends it to the player's DLNA renderer, with no share mounted. ISO files (Blu-ray, UHD, DVD), Blu-ray folders and DVD folders (`VIDEO_TS`) play as a disc (menus, Dolby Vision, lossless audio); MKV, MP4 and M2TS files play as files.
  - The plugin listens on its own port (**8099** by default, "Disc image server port"): it must be free on the Emby server and reachable by the player. With Docker, use host networking or publish this port.
  - Blu-ray folders are listed over WebDAV and the player builds the disc from that list: most discs start in 1 to 3 s, a UHD folder with many files can take 10 to 20 s.
  - **Test DLNA** checks the player's renderer and the plugin's film server; on a jailbroken player with SSH set up, also that the mod runs and that the player reaches the film server.
  - If the movie does not start, the share above is used.
- **Webhook** (optional)
  - Called with `POST {"event":"detected"|"stopped"|"seance_on"|"seance_off","title":…}`.
  - For example, use it to have Home Assistant turn on the TV and AV receiver (`http://homeassistant:8123/api/webhook/<id>`).
- **Unfolded Circle remote** (optional)
  - Enter its address, API key and the TV's `media_player` entity.
  - The TV is then switched on over the network when a movie starts or when you press "Showtime". This helps when the Emby server cannot reach the TV with Wake-on-LAN.
- **Amplifier volume** (optional, Home Assistant)
  - Enter the Home Assistant address (e.g. `http://homeassistant:8123`), a long-lived access token (your profile → Security) and the amplifier's `media_player` entity (e.g. `media_player.denon`).
  - The remote then shows the volume with buttons for volume down, volume up and mute. In the **OPPO Home** app, the phone's volume keys control the amplifier while the app is open, and while a movie plays even with the screen locked.
  - **Amplifier audio format sensor** (optional): the Home Assistant sensor giving what the amplifier decodes (e.g. `sensor.denon_audio_format`), shown on the playback screen. Empty: `sensor.<amplifier>_audio_format` if it exists, else the amplifier's sound mode.
- **Resume Blu-rays without their menus** (on by default): resuming a Blu-ray (ISO or folder) starts its main movie directly at the resume point, as **Movie without menus** does, instead of the disc's menu.
- **TV** (optional, beta): LG webOS TVs. The plugin pairs with the TV itself (no Home Assistant needed) and switches it to the OPPO's input when a film starts, turning it on first with Wake-on-LAN if needed ("Turn on via Wi-Fi" or "Mobile TV On" enabled on the TV). The TV must be on to pair it; it asks once to allow the connection.
- **Other OPPO players** (optional): a second player, e.g. in another room. Enter its name and IP address (and an oppo-multiplexer address if another device controls it too). Each player appears in Emby's **Play on…** menu under its own name and plays the films the same way as the main player (DLNA or the shares). The TV, the amplifier, the webhook and the web remote stay with the main player.
- **TheMovieDb API key** (optional): your own key (themoviedb.org → Settings → API; a v3 key or a v4 read access token). The film pages of the remote then also list each film's French trailers. Without it, the remote shows the trailers Emby already knows.

Then, from any Emby app: **Play on… → OPPO**.

### Scheduled tasks

- Run *Dashboard → Scheduled tasks → "Blu-ray: tracks and runtimes"* once after installing. It analyses the Blu-ray ISOs and folders already in your library.
- *"OPPO: Dolby Atmos / DTS:X"* runs every night at 3 am (run it once by hand after installing). It finds the Atmos and DTS:X tracks of the titles that have a TrueHD or DTS track, for the audio filter of the web remote. About 7 minutes for 600 titles the first time, then only new titles.

### TV page (beta)

With the OPPO player patch that has the **Emby** tile on its home screen, the OPPO shows your Emby library on the TV and is driven with its own remote: home (continue watching, recently added, top rated), one tab per library, films with filters (Genre and Decade lists, HDR10, Atmos, DTS:X, TrueHD), collections, history. A film's page chooses the version and the disc in place, then **Play**, **Play the disc**, **Main movie only** or **Resume**. When the plugin installs the patch (SSH or USB stick) it writes `emby.conf` next to `server.conf` so that the tile finds Emby; the player must reach the Emby server over HTTP, and playback uses the usual DLNA or share settings.

### Updating

The plugin's settings page (*Dashboard → Plugins → OPPO*) shows the installed versions and the latest release. **Update** downloads both plugins from GitHub, checks them and replaces the installed files (the previous ones are kept in Emby's cache folder); **Restart Emby** then applies them. Administrators only; from 0.29.0-beta5 the files are also checked against the release's `SHA256SUMS`. Versions older than 0.20.0 are updated once by hand, and so are 0.28.0-beta1 to beta3 to reach 0.28.0. **Also offer beta versions** (off by default) adds beta releases to the check; unticked, only stable releases are offered.

### Jailbreak: restart the player from the remote

On a jailbroken player with the jb_overlay (SSH on port 22), the plugin can restart the OPPO, which is what unplugging it does, without touching the cable: useful when its DLNA renderer gets stuck or its IP control stops answering. It is not quite the same as unplugging it: on a UDP-205 with split outputs, the sound of the next film sometimes went to the TV (HDMI 1) instead of the receiver after such a restart; unplugging the player for 15 seconds fixed it. Tick **Jailbroken player: allow restarting it over SSH** on the settings page, check the root password (`ROOT_PWD` of `/mnt/ubi_boot/jb_overlay/config.ini`, `oppo` by default) with **Test SSH**, and save. The remote then shows **Restart the OPPO** under "More buttons" (Emby administrators only: other users see the button greyed out). The player's own `reboot` command does nothing; the plugin runs `sync; reboot -f`, the player comes back after about 25 s, and it is put back in standby if it was in standby.

### Jailbreak: what the player decodes

For a disc (ISO or Blu-ray folder), the player gives its picture (resolution, frame rate, bit depth, HDR of the source) nowhere but in its kernel log, for about 30 seconds after the start. With SSH set up as above, the plugin reads that log (read only) when a movie starts and shows it on the playback screen. Files (MKV, MP4) do not need it: the player's HTTP interface gives their resolution and frame rate.

### Jailbreak: vidinfo

`vidinfo` is a small program that runs on the player (UDP-203 or UDP-205, jailbroken, on OPPO's last firmware). It keeps the player's kernel log and answers over HTTP (port 8436) what the player decodes and sends out. When it answers, the plugin uses it instead of SSH: the OPPO line shows the picture as coloured labels (resolution, frame rate, bit depth, HDR / Dolby Vision) from the first seconds of a film, discs and files alike, and the remote warns when the film's sound goes to the TV instead of the amplifier (amplifier set up in Home Assistant).

The plugin installs it: *Dashboard → Plugins → OPPO → Player → Player information (vidinfo)* shows, for each player, whether vidinfo is active and who keeps it up to date, or offers to install it:

- **Install on the OPPO** when the player lets the plugin in over SSH (root password under *Advanced*): installed over the network, without a USB stick;
- otherwise **Prepare a USB stick**: a zip to unzip at the root of a USB stick (FAT32); plug the stick into the rear USB port of the jailbroken OPPO while it is on, and remove it when the player opens its tray (a minute at most). SSH is not needed: it is not part of the jailbreak but comes from an optional mod (jb_overlay, SuperSub…).

**UDP-203 and UDP-205:** the plugin reads the player's model (`player_style` from port 436) and the settings page shows "OPPO UDP-203" or "OPPO UDP-205". The UDP-205 is the verified one. The UDP-203 is planned but not tested yet on a real player, and depends on the player patch release supporting it.

Nothing changes on the player's screen or sound: what is installed is the [UDP-203/205 player patch](https://github.com/run51/oppo-udp205-usb-dac-7.1) in its vidinfo-only configuration (no Setup menu, no Home tile, nothing on channels 3-8). vidinfo then starts with the player, and the player asks Emby for a newer version at every start and installs it by itself (the plugin takes the patch from that project's latest release on GitHub, at most once a day). The Emby server must be reachable from the player over HTTP (its address is in the stick and shown on the page; in Docker, publish Emby's port on the host's network).

Already there: a player with OPPO USB Music's player patch, or with the oppo-dv-mkv mod, already has vidinfo; the page says so ("updated by OPPO USB Music", "installed by the Windows app (OPPO DAC 7.1)", "provided by oppo-dv-mkv"; with SSH the plugin reads the patch's menu.conf, once a day at most, to tell which app provided it, else "provided by the player patch") and the plugin leaves it alone.

The settings page, on a player without SSH (left) and with vidinfo running (right):

<p>
  <img src="docs/screenshots/settings-vidinfo-usb-stick.png" width="440" alt="Player information (vidinfo): not installed, no SSH, Prepare a USB stick">
  <img src="docs/screenshots/settings-vidinfo-active.png" width="440" alt="Player information (vidinfo): active, player patch 1.6.0, updated by OPPO USB Music">
</p>

### Jailbreak: turn the overlay's Telnet off

The jb_overlay of the Russian jailbreak firmware (Moremodey01's, also used by other overlays such as the Dark Space Theme) reads its settings from `/mnt/ubi_boot/jb_overlay/config.ini`. With `USE_TELNET=1`, which is its documented default, its start-up script runs a Telnet server (`telnetd`) that listens on **port 23**, the port of the OPPO's IP control. The plugin then reaches that Telnet instead of the player: **Test the connection** reports "a Telnet server (the jailbreak's), not the OPPO's IP control" (from version 0.22.4; earlier versions show an "unexpected answer" made of odd characters such as `???? ??#??'??$`). Root access stays available over SSH (`USE_SSH=1`, port 22), so Telnet is not needed.

1. From a computer on the same network: `ssh root@<OPPO address>` (default password `oppo`, unless `ROOT_PWD` was changed in the same file).
2. Check the setting: `grep TELNET /mnt/ubi_boot/jb_overlay/config.ini`
3. If it says `USE_TELNET=1`, turn it off: `sed -i 's/USE_TELNET=1/USE_TELNET=0/' /mnt/ubi_boot/jb_overlay/config.ini`
4. Unplug the player for 30 seconds, plug it back in, and click **Test the connection** again: it should say that the OPPO answers.

To check which program holds port 23 on the player: `netstat -tlnp | grep ':23 '` shows `bdpprog` (the OPPO's own program, correct) or `telnetd` (the overlay's Telnet).

## Web remote and Android app

The remote is the same page in a browser and in both Android apps, served by the plugin (updating the plugin updates it everywhere):

- **Home:** the film to resume in large, then each library's latest additions, your favourites and your collections. Five tabs on a phone (**Home**, **Library**, **Search**, **Remote**, **Room**) in a floating bar; on a tablet or a computer in landscape, a side panel on the left and the remote docked on the right.
- **Film page:** versions, audio and subtitle tracks, **Play on OPPO**, **From the start**, **No menus**, and the trailers (small label at the top right of the artwork).
- **Playback screen:** the current chapter's picture with the progress bar (drag the handle to seek), the chapters, the D-pad and the disc keys, the amplifier's volume. Two lines say what goes out: **OPPO**, as the player reports it (resolution and frame rate, HDR or Dolby Vision, sound track, as labels; for discs the resolution needs a jailbroken player with SSH set up, see below), and **Amplifier** (what the amplifier decodes, OPPO Home app).
- **Room screen:** the OPPO's input (its own player, HDMI in, ARC, optical, coaxial, USB DAC, HDMI bypass), what comes out now, and Showtime / All off in the OPPO Home app. At the bottom, **Account and display**: language, light mode, sign out, and the appearance settings below.
- **Format labels** are the same everywhere (posters, film page, playback screen, Room screen): Dolby Vision in violet, HDR10 / HDR10+ / HLG in amber, Atmos and DTS:X in teal; resolution, frame rate and codecs in quiet grey. They keep these colours in every appearance.
- **Appearance** (Room screen, **Account and display**; applied at once, stored on the device): **Appearance** (Dark, Light, Auto = follows the device, High contrast), **Style** (Cinema: glass over the film; Studio: airy and very rounded; Console: flat and dense) and **Accent** (follows the film, or amber, steel, sage, coral).

- **Browser**
  - Open `http://<emby-server>:8096/emby/Oppo/Remote` and sign in with your Emby account. Any Emby user can drive the player; **restarting the OPPO** and **saving settings** (the automatic picture mode of the Room page) are for Emby administrators only.
  - In Chrome, the page can be installed as an app (PWA).
  - On Linux, GNOME Web can install it as a web application (menu → Install Site as Web Application).
  - On a slow device, tick **Light mode** in **Account and display** (Room screen): fewer visual effects and smaller images.
- **Android app** (Android 7+)
  - Download `OPPO.apk` (no home automation) or `OPPO-Home.apk` (Showtime, All off, amplifier volume) from [Releases](../../releases), or use the install buttons on the web remote.
  - Allow installs from unknown sources.
  - On first launch, enter your Emby server address (e.g. `http://192.168.1.10:8096`).

## Building from source

```bash
# Plugins (.NET SDK 8). The Emby API comes from the MediaBrowser.Server.Core NuGet package.
dotnet build src/Emby.IsoBluray -c Release
dotnet build src/Emby.Oppo -c Release

# Android app (no Gradle). Needs Android SDK build-tools 35 and platform 34 in ~/android/sdk.
bash android/build.sh                               # both editions; creates a signing key on first run
cp android/build/oppo.apk android/build/oppo-home.apk src/Emby.Oppo/Remote/   # embed them, then rebuild Emby.Oppo

# Icons (Android launcher + web remote) from tools/icon.svg. Needs Node.js and Playwright.
node tools/make_icons.js
```

## Movie without menus

On the title page of a Blu-ray or UHD disc (ISO or folder), **Movie without menus** starts the main movie directly, like the "play main movie" of Zidoo players. The plugin finds the main playlist and plays it in one of two ways:

- **With DLNA playback on (player patch 1.6.0 or later, or the oppo-dv-mkv mod):** the plugin serves the disc reduced to its main movie, a virtual Blu-ray folder whose navigation plays the main playlist at once, and the OPPO plays it as a disc. **Dolby Vision**, lossless audio, the disc's chapters, its named tracks and resume all work, and the movie starts in about a second.
- **Without the mod:** the clips of the main playlist are served end to end as one .m2ts file over DLNA. Audio and subtitle tracks and the resume point are applied as usual (the remote shows Emby's track names, since the player lists the tracks without languages in this mode). The player has no chapters then: next / previous chapter jump by time to the disc's chapter marks. The button is not offered on **Dolby Vision** discs in this mode: played as a file, the player outputs the HDR10 base layer only.

## Known limitations

- Without "Movie without menus", discs with BD-J menus show their menu: the OPPO cannot jump straight to the main movie through IP control.
- Without DLNA, the file must be reachable by the OPPO over NFS or SMB. In every mode the player plays the original file, never Emby's transcoded streams.
- The player's DLNA renderer can get stuck (it accepts links but fetches nothing) until the player is unplugged. This happened after a DLNA Stop was sent while a disc image played, which the plugin no longer does. When it happens, the plugin falls back to the share after 6 s and says so in Emby's log.
- Do not restart Emby while a movie plays over DLNA: the plugin serves the movie, so the player would lose its source.

## Credits

- This project is inspired by [Xnoppo](https://github.com/siberian-git/Xnoppo) by siberian-git, the original bridge that turned Emby into a library front end for the OPPO 203/205. Thanks also to jandrop for its [Docker image](https://hub.docker.com/r/jandrop/xnoppo).
- Many thanks to **doylet8456**, who wrote the scripts I used to launch movies from my Synology NAS with Kodi. They were the starting point of this setup.
- DLNA playback was first made possible by [oppo-dv-mkv](https://github.com/fandangos/oppo-dv-mkv) by fandangos (Dolby Vision MKV and DLNA disc images on the OPPO); the player patch 1.6.0 now includes the disc-image part, and Dolby Vision MKV still needs oppo-dv-mkv. Its documentation and source code describe how the player reads a disc image or a Blu-ray folder over HTTP and WebDAV.
- The remote's font is [Onest](https://github.com/googlefonts/onest) (variable, Latin), under the SIL Open Font License (text in `src/Emby.Oppo/Remote/fonts`).
- French trailers: this product uses the TMDB API but is not endorsed or certified by TMDB.
- OPPO is a trademark of its owner. This is an unofficial project, not affiliated with or endorsed by OPPO.

## Licence

MIT. See [LICENSE](LICENSE).

## Releasing (maintainers)

1. Bump `<Version>` in the csproj files and add a `## vX.Y.Z` section to `CHANGELOG.md`.
2. If the Android app changed: `bash android/build.sh && cp android/build/oppo.apk android/build/oppo-home.apk src/Emby.Oppo/Remote/` (signed with the private key) and commit both APKs.
3. `git tag vX.Y.Z && git push origin vX.Y.Z`. GitHub Actions builds the plugins and publishes the release. A tag with a suffix (`v0.25.0-beta5`) is published as a pre-release, which the plugin's **Update** offers only with **Also offer beta versions** ticked, and which Package Center never gets.
