# Changelog

## v0.29.0-beta6

Pre-release. Package details only, no change in behaviour of the plugin.

- **Synology package details:** the maintainer is run51 (AceOfSnakes, who contributed the package, the Open button and the
  Package Center work, asked to be listed as a contributor only), with the maintainer and distributor links; and **DSM shows
  the upgrade wizard** at every upgrade (`silent_upgrade` is off), so the API key and the port can be changed then.
- Emby.Oppo 0.29.0-beta6, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged. Player patch 1.7.0 (unchanged).

## v0.29.0-beta5

Pre-release. A reliability release on top of 0.29.0-beta4 (everything in it is included).

- **The web remote's OPPO line is filled again.** In the 0.29.0 betas the line (the picture in labels and the sound under
  it) stayed empty whenever the Image tile knew its mode, which is every film started with an automatic picture mode:
  only the Ampli line showed. The two updates are independent again.
- **The picture labels fit on one line** in the playback readout on a phone (4K, rate, depth, **Dolby Vision** used to wrap
  onto a second line, with the sound on a third): tighter label column and label padding.
- **TV page: the Atmos and DTS:X filters work.** They looked for the words in the track's codec name, which for Emby is
  only `truehd` or `dts`, so they found nothing; they now also read the track's profile and title, where the plugin
  writes "TrueHD Atmos" and "DTS:X" (the TrueHD filter was not affected).
- **Open button in Package Center** (Synology, contributed by AceOfSnakes, #6): **Open** on the package, or **OPPO
  Remote** in DSM's main menu, opens the web remote, on the Emby port chosen in the install wizard.
- **Who can do what from the web remote.** Restarting the OPPO over SSH and saving settings (the automatic picture
  mode of the Room page) are now for **Emby administrators only**. Any signed-in user can still drive
  the player, switch its input and adjust its picture. For other users the remote greys these controls and says why,
  and the server refuses with the same message.
- **Fewer queries to the OPPO.** Every open web remote asked the player for its state every 2 seconds, each time with
  several IP-control queries, and the player accepts a single IP-control client. The plugin now computes the state once
  for all open remotes, and asks the output format, sound track and subtitles again only every 10 seconds or when the
  title or chapter changes. With several remotes open (phone, tablet, Android app) the player is much less busy.
- **Safer updates.** The **Update** button downloads with a time limit, puts the first file back if the second cannot
  be written, and refuses a second update started at the same time. From this release the files are also checked
  against a `SHA256SUMS` list published with the release (older releases without it are still accepted).
- **Chapter thumbnails** are no longer open to anyone who can reach Emby: the web remote receives short-lived signed
  links, and the thumbnail cache is kept under 300 MB (oldest pictures deleted first).
- **Two quick play requests** for different films no longer start two playbacks at once.
- **Player patch update routes** answer only the players configured in the plugin.
- **Synology install check:** the install, upgrade and uninstall steps validate the API key (hexadecimal) and the port (digits) before using them (spaces around them are ignored, a rejected value is reported in the install log),
  and read their saved settings file instead of running it.
- Emby.Oppo 0.29.0-beta5, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged. Player patch 1.7.0 (unchanged).

Technical:

- Play requests are serialised by a semaphore around stop + start (`OppoSessionController.StartPlayback`).
- Admin check through `IAuthorizationContext` + `IUserManager` (`AdminAccess`); settings writes (remote, TV pairing and
  the settings page's `UpdateConfiguration`) share one lock.
- `/Oppo/Remote/State`: one in-flight computation per (tracks, language), reused 1.5 s; IP queries #QHS/#QAT/#QST
  cached 10 s per (title, chapter). #QPL, #QCH and the HTTP queries are unchanged.
- Chapter thumbnail token: `expiry.HMAC-SHA256(itemId|index|expiry)`, secret generated once in Emby's cache folder,
  valid 12 to 18 hours.
- ffmpeg processes of the thumbnails and the audio analysis are killed in a `finally`; empty catch blocks of the patch
  paths log at Debug.
- CI runs the offline bench (TV page, Range parsing, path containment, IP-control replies, thumbnail tokens,
  SHA256SUMS) before building and before each release; the release publishes `SHA256SUMS`.

## v0.29.0-beta4

Pre-release. A Synology package fix on top of 0.29.0-beta3 (everything in it is included).

- **Synology package no longer shown as Stopped after an Emby Server upgrade.** It declared Emby Server as a
  dependency, so DSM stopped it while Emby Server upgraded and did not start it again; the plugin itself kept working.
  The package now checks at install time that Emby Server is there instead (reported by AceOfSnakes, #5).
- Emby.Oppo 0.29.0-beta4, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged. Player patch 1.7.0 (unchanged).

## v0.29.0-beta3

Pre-release. Two display fixes on top of 0.29.0-beta2 (everything in it is included).

- **Web remote, film page:** the page keeps a single column when it is narrower than 820 px. With the side menu and the
  docked remote, a 1280 px window left two cramped columns that cut the **Resume** button and the audio track. On a
  narrow phone, a long **Resume at …** label now goes on two lines instead of being cut.
- **TV page, film page:** a button without a second line (**Play**) has its label centred in the button, not at its top.
- Emby.Oppo 0.29.0-beta3, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged. Player patch 1.7.0 (unchanged).

## v0.29.0-beta2

Pre-release. The **TV page**: your Emby library on the OPPO's own TV screen, with the OPPO's remote. Everything in
0.29.0-beta1 is included.

- **TV page.** The player patch's **Emby** tile opens a page, drawn by the plugin, on the TV. Home (continue watching,
  recently added, top rated), one tab per Emby library, **Films** with filters (including HDR10, Atmos, DTS:X, TrueHD)
  and two choice lists, **Genre** and **Decade**, **Collections** and their films, and a history. Posters come from
  Emby's own image endpoint and the grids scroll by row.
- **Film page.** Versions and discs are chosen in place: a row of pills for the versions and one for the discs, moving
  along a row (left / right) chooses, the chips (range, video, format, size) follow at once. Then **Play**, **Play the
  disc**, **Main movie only** (without menus) and **Resume** start the chosen version and disc on the OPPO. RETURN on a
  grid goes to the tab bar, RETURN on the bar leaves the page.
- Collections are read by type (Emby 4.10 puts none under its library folder, which left the Collections page empty);
  a film's discs and other versions are read with their sources, one entry per film in the lists.
- **Needs the OPPO player patch with the Emby tile.** When the plugin installs the patch (SSH or USB stick), it writes
  `emby.conf` (the Emby address the player already uses for updates) next to `server.conf`, only for a patch that has
  the tile; an older patch gets nothing. Open the tile from the player's home screen.
- **Beta:** the page was tried on the developer's own setup and has an offline bench (`tests/Emby.Oppo.TvTests`: scene
  limits, key flows with a simulated player); other setups, players and large libraries are not tested yet.
- **TV power command not sent when the TV is already on.** The remote's LG driver toggles the power key, so "on" switched
  a running TV off. The plugin now probes the webOS ports (3000 / 3001, 1.5 s) when a TV address is set, and never sends
  the command twice within 60 s.
- **Docs: DLNA is recommended with the player patch**; the network share is the fallback.
- Emby.Oppo 0.29.0-beta2, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.29.0-beta1

Pre-release. A **Picture** panel on the web remote's playback screen for the OPPO's own picture settings, and an
**automatic picture mode** chosen by the film's kind of picture. Everything in 0.28.1 is included.

- **Picture panel.** A **Picture** tile next to Audio and Subtitles (the Info key becomes an icon) opens the OPPO's three
  picture modes (Mode 1-3: choosing one applies it, like the PIC key of the OPPO remote) and the six adjustments of the
  mode shown: brightness, contrast, hue and saturation (−16 to +16), sharpness (0 to 16), noise reduction (Off, 1-3).
  **Reset to zero** puts the six back to 0. A folded **HDR** section holds HDR, target luminance, HDR to SDR mode and
  Dolby Vision processing, with the OPPO's own option names; target luminance and HDR to SDR mode are dimmed unless HDR
  is set to Off (they only act when the OPPO converts to SDR). On a wide screen the panel sits under the track lists.
- **Automatic picture mode** (Room page, off by default): the mode the OPPO switches to when a film starts, for
  **4K Dolby Vision**, **4K HDR** (HDR10, HDR10+, HLG) and **HD** (1080p, 720p, DVD, 4K without HDR), each Mode 1-3 or
  None (defaults Mode 1, 2, 3). Sent once per film started through Emby; a mode changed by hand during the film is kept.
  The Picture tile shows the mode set at the film's start without opening the panel.
- **Dolby Vision output.** Sharpness has no visible effect while the OPPO outputs Dolby Vision (a Dolby Vision film, or
  HDR set to Dolby Vision): the player turns its sharpness stage off then. Its row is dimmed with a line saying so.
  **Noise reduction cannot be changed during a Dolby Vision film**: on a UDP-205 that froze the player (only unplugging
  helped); the player turns noise reduction off for Dolby Vision and the change turned it back on. During HDR10 and SDR
  films it is changed normally (checked on a UDP-205).
- Settings are sent one at a time, at least 600 ms apart; − / + and the sliders send once they rest for 700 ms. A quick
  series of settings during playback had left the player stuck.
- How it works: the interface the OPPO offers its phone app (port 436): `/getsetupmenu` and `/getsetupdbfile` to read
  the settings (about 4 s, each time the panel opens), `/setupsync` to change one. Nothing is polled; IP control (port 23)
  is not used. Routes `GET` / `POST /Oppo/Remote/Picture` and `/Oppo/Remote/PictureAuto`; settings `AutoPicture`,
  `AutoPictureDv`, `AutoPictureHdr`, `AutoPictureSdr`.
- Known limit: a mode changed with the OPPO's own remote is seen at the next opening of the panel.
- Emby.Oppo 0.29.0-beta1, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.28.1

Fix release.

- **Resuming a Blu-ray without its menus could leave the player on its home menu.** When the disc reduced to its main
  movie got no request from the player, the plugin took it for a deaf DLNA renderer and went straight to the network
  share, which the player refuses for some ISO files: nothing played. It now plays the whole disc over DLNA first, then
  the share only if that fails too.
- Emby.Oppo 0.28.1, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.28.0

Stable release: everything since v0.27.1 (betas 0.28.0-beta1 to 0.28.0-beta3), plus beta updates in the settings page
and Package Center updates on Synology.

**Coming from 0.28.0-beta1, beta2 or beta3:** the settings page's **Update** of those versions compares only "0.28.0"
and does not offer this release. Install it by hand once (copy both DLLs; on Synology, Package Center offers the `.spk`
with the new package source, or use Manual Install); later updates are offered again.

- **New look for the web remote** (beta3): glass panels, Onest font, five tabs on a phone (Home, Library, Search,
  Remote, Room) in a floating bottom bar with the mini player above it, and on a wide screen a side panel with the remote
  docked on the right. The accent follows the film and is used only for progress, the current chapter, the selection and
  the main action. Format labels share one system everywhere (Dolby Vision violet, HDR10 / HDR10+ / HLG amber, Atmos and
  DTS:X teal). The playback screen reads out the OPPO and the amplifier on one dark display, with **+** / **−** volume
  buttons. Room › **Account and display** holds **Appearance** (Dark, Light, Auto, High contrast), **Style** (Cinema,
  Studio, Console) and **Accent**, stored on the device. The page is served by the plugin, so the browser and both
  Android apps change together.
- **Also offer beta versions** (settings page, **Version and updates**, off by default). Ticked, the update check also
  offers beta releases: the newest of the recent releases by version. Unticked, only stable releases are offered; a beta
  already installed stays until the next stable release. The box is saved as soon as it is ticked (`BetaUpdates`).
- **Versions compare with their beta suffix.** The page shows the installed version in full (0.28.0-beta3, not 0.28.0),
  and a beta is older than its release, so an installed beta is offered the stable release of the same number.
- **Updates from Package Center** on Synology (suggested and set up by AceOfSnakes, issue #5): each stable release
  publishes `index.json` on GitHub Pages; with the package source `https://run51.github.io/emby-oppo-remote/index.json`,
  Package Center offers the new `.spk` like any other package (betas are not published there). Its release notes are
  shown as plain text. See the README's Synology section.
- **Player model** (beta1): the plugin reads `UDP-203` or `UDP-205` from the player and shows it on the settings page;
  the vidinfo section is no longer "UDP-205 only". **The UDP-203 is not tested yet on a real player**, and the player
  patch the plugin installs is still the UDP-205 one, so installing it on a 203 may be refused for now.
- **Play over DLNA is the recommended way** with the player patch 1.6.0 or later (beta2), the network share (NFS, or SMB 1
  with Windows) is the fallback; settings page, README and screenshots updated.
- Emby.Oppo 0.28.0, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.28.0-beta3

Pre-release. New look for the web remote (the page served by the plugin, so the browser and both Android apps change together; the apps themselves are unchanged).

- Glass panels, Onest font, hairline sections on the Room screen, no coloured glows. Five tabs on a phone (Home, Library, Search, Remote, Room) in a floating bottom bar with the mini player above it; on a wide screen a side panel with a gliding highlight and the remote docked on the right.
- The accent follows the film (hue taken from its picture, fixed lightness) and is used only for progress, the current chapter, the selection and the main action. A violet picture gets a nearly neutral accent so it never looks like the Dolby Vision label.
- Format labels share one system on posters, the film page, the playback readout and the Room screen: Dolby Vision filled violet, HDR10 / HDR10+ / HLG filled amber, Atmos and DTS:X filled teal with a dome mark; resolution and codecs stay grey.
- The playback screen reads out the OPPO and the amplifier on one dark display; the amplifier volume is **+** / **−** buttons with the value in large digits (OPPO Home app), mute kept.
- Room screen: **Account and display** (moved from the bottom of the remote) now holds **Appearance** (Dark, Light, Auto, High contrast), **Style** (Cinema, Studio, Console) and **Accent** (follows the film, amber, steel, sage, coral), applied at once and stored on the device; language, light mode and sign out are there too.
- The remote's font is now Onest (Inter, Inter Tight and IBM Plex Mono are no longer shipped).
- Emby.Oppo 0.28.0-beta3, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.28.0-beta2

Pre-release. Wording and documentation only, no change in behaviour. The settings page now presents **Play over DLNA** as
the recommended way with the player patch 1.6.0 or later, and the network share (NFS, or SMB 1 with Windows) as the
fallback: for a player with neither the player patch nor the mod, or if DLNA fails. The old "NFS is recommended, especially
for BDMV folders" advice is gone. The README says the same, and the settings screenshots are redone (in English).

- Emby.Oppo 0.28.0-beta2, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.28.0-beta1

Pre-release. The plugin reads the player's model (`UDP-203` or `UDP-205`, from the player's HTTP API on port 436) and
shows it on the settings page, and the "UDP-205 only" wording of the vidinfo section is gone: vidinfo is meant for both
models, which run the same firmware. **The UDP-203 is not tested yet on a real player**, and the player patch release the
plugin installs is still the UDP-205 one: a version that installs on the UDP-203 comes next, so installing on a 203 may
still be refused for now. Nothing changes for a UDP-205.

- Emby.Oppo 0.28.0-beta1, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.27.1

Wording only, no change in behaviour. The OPPO player patch 1.6.0 (UDP-205 patch, release v3.40) now plays disc images
over DLNA by itself: ISO files, Blu-ray and DVD folders and the "movie only" reduced disc play as discs, with pause,
resume, seek, stop and disc replacement, and nothing to set up. The [oppo-dv-mkv](https://github.com/fandangos/oppo-dv-mkv)
mod is therefore **no longer required for "Play over DLNA"**: the settings page, the messages and the README now ask for
the player patch 1.6.0 or later (installed by OPPO USB Music, the Windows app OPPO DAC 7.1, or kept up to date by this
plugin on a jailbroken player), or the oppo-dv-mkv mod with *DLNA Disc Images* on. If the mod is installed too, the patch
takes that part over when nothing unexpected is found, else the mod's hook keeps working. **Dolby Vision MKV** still
needs the oppo-dv-mkv mod (the patch leaves MKV files unchanged).

- Emby.Oppo 0.27.1, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

## v0.27.0

Stable release: everything since v0.26.1 (betas 0.27.0-beta1 and 0.27.0-beta2). The settings page's **Update** offers
it. Needs the UDP-205 player patch 1.5 (published) for the installation.

- **vidinfo installed and kept up to date by the plugin.** *Dashboard → Plugins → OPPO → Player → Player information
  (vidinfo)* shows, for each player (the main one and the other OPPO players), whether vidinfo answers and who keeps it
  up to date (Emby, OPPO USB Music's player patch, oppo-dv-mkv), the last known state while a player is off, or how
  to install it: **Install on the OPPO** over SSH when the player lets the plugin in (the root password under
  *Advanced*), else **Prepare a USB stick** (a zip for the root of a stick, no SSH needed). What is installed is the
  UDP-205 player patch (run51/oppo-udp205-usb-dac-7.1, latest release, patch 1.5 or later) in its vidinfo-only
  configuration: nothing changes on the player's screen or sound. The player then asks Emby for a newer version at
  every start (`/emby/Oppo/Patch/api/oppo-patch/…`, the same requests as OPPO USB Music answers, without an Emby
  account) and installs it by itself. A player whose patch another app installed is left alone. One log line per
  player at each Emby start says what its vidinfo is. `OPPO_PATCH_DIR` (an AutoScript folder) replaces the patch
  from GitHub, to try one before its release. **UDP-205 only for now** (the patch's installer requires a UDP-205 on
  firmware 65-0131). The page tells who provides an active vidinfo: Emby, OPPO USB Music, the Windows app (OPPO DAC
  7.1) or, when that cannot be read (no SSH), the player patch; the SSH read is cached (a day at most).
- The vidinfo line shows the player patch's version (e.g. "active, player patch 1.5"), not vidinfo's own build number.
- Emby.Oppo 0.27.0, Emby.IsoBluray 0.5.2 (unchanged). Android apps unchanged.

  <img src="https://raw.githubusercontent.com/run51/emby-oppo-remote/main/docs/screenshots/settings-vidinfo-usb-stick.png" width="440" alt="vidinfo: not installed, no SSH, Prepare a USB stick">
  <img src="https://raw.githubusercontent.com/run51/emby-oppo-remote/main/docs/screenshots/settings-vidinfo-active.png" width="440" alt="vidinfo: active">

## v0.27.0-beta2

**Beta** (pre-release). The vidinfo line shows the player patch's version (or none), no longer vidinfo's own build number inherited from oppo-dv-mkv.

## v0.27.0-beta1

**Beta** (pre-release: the settings page's **Update** keeps offering v0.26.1; install this one by hand). The installation needs the player patch with its Emby mode, not published yet: until then the section shows vidinfo's state only.

- **vidinfo installed and kept up to date by the plugin.** *Dashboard → Plugins → OPPO → Player → Player information
  (vidinfo)* shows, for each player (the main one and the other OPPO players), whether vidinfo answers and who keeps it
  up to date (Emby, OPPO USB Music's player patch, oppo-dv-mkv), the last known state while a player is off, or how
  to install it: **Install on the OPPO** over SSH when the player lets the plugin in (the root password under
  *Advanced*), else **Prepare a USB stick** (a zip for the root of a stick, no SSH needed). What is installed is the
  UDP-205 player patch (run51/oppo-udp205-usb-dac-7.1, latest release, patch 1.5 or later) in its vidinfo-only
  configuration: nothing changes on the player's screen or sound. The player then asks Emby for a newer version at
  every start (`/emby/Oppo/Patch/api/oppo-patch/…`, the same requests as OPPO USB Music answers, without an Emby
  account) and installs it by itself. A player whose patch another app installed is left alone. One log line per
  player at each Emby start says what its vidinfo is. `OPPO_PATCH_DIR` (an AutoScript folder) replaces the patch
  from GitHub, to try one before its release. **UDP-205 only for now** (the patch's installer requires a UDP-205 on
  firmware 65-0131). The page tells who provides an active vidinfo: Emby, OPPO USB Music, the Windows app (OPPO DAC
  7.1) or, when that cannot be read (no SSH), the player patch; the SSH read is cached (a day at most).

## v0.26.1

Stable release: 0.26.1-beta1, a Synology package and the plugins' icons in Emby. The settings page's **Update** offers
it.

- **Synology package** (contributed by AceOfSnakes): for Emby Server installed from Package Center (DSM 7),
  `EmbyOppoIntegration-0.26.1.spk` installs both plugins through **Package Center → Manual Install**, without the Task
  Scheduler script. An optional step takes an Emby API key to restart Emby by itself. Updates still come from the
  plugin's page (or a newer `.spk` installed over it); uninstalling the package removes both plugins. Not for Emby in
  Docker. Every release now carries the package.
- **Large MKV over DLNA**: the plugin waited 45 s for the film to start, then fell back to the network share, which
  interrupted a player still reading the file. It now keeps waiting, up to 3 minutes, as long as the player goes on
  requesting the file.
- **A film that never played was reported as started**: the player's "CLOSE" and "OPEN" states (a medium being closed
  or opened) are no longer taken for a playback that began.
- **Icons**: both plugins show their icon in Emby's plugin list (contributed by AceOfSnakes).
- Emby.Oppo 0.26.1, Emby.IsoBluray 0.5.2 (icon only). Android apps unchanged.

## v0.26.1-beta1

Pre-release for large video files over DLNA.

- **Large MKV over DLNA**: the plugin waited 45 s for the film to start, then fell back to the network share, which
  interrupted a player still reading the file. It now keeps waiting, up to 3 minutes, as long as the player goes on
  requesting the file.
- **A film that never played was reported as started**: the player's "CLOSE" and "OPEN" states (a medium being closed
  or opened) are no longer taken for a playback that began.

## v0.26.0

Stable release: everything since v0.24.1 (betas 0.25.0-beta5, 0.25.0-beta6 and 0.26.0-beta1). The settings page's
**Update** offers it.

- **Several OPPO players** (*Player → Other OPPO players*): add more players, each with a name, an IP address and,
  if needed, an oppo-multiplexer address. Each one appears in Emby's **Play on…** menu under its own name, with
  playback, pause, seek, audio and subtitle tracks, chapters and multi-disc titles, and records the resume point and
  watched state for the user who started the film. The players share the film access (DLNA or the shares); the TV,
  the amplifier, the webhook, the sound warning and the web remote stay with the main player. Each player has its own
  IP control link.
- **LG webOS TV, without Home Assistant** (*Optional → TV*, beta): the plugin pairs with the TV itself and switches it
  to the OPPO's input when a film starts, turning it on first with Wake-on-LAN if needed.
- **OPPO line as coloured labels** (4K · 24 fps · Dolby Vision) for every player, read from what the player tells;
  frame rates as usually named (24, 30, 60) and the sound without the track's language. With `vidinfo` (oppo-dv-mkv
  mod addition) it shows what the player really decodes and sends out from the first seconds, discs included, and
  warns when the film's sound goes to the TV instead of the amplifier.
- **Port 436 reopened again** whenever the OPPO refuses an HTTP call (after a player restart the remote lost the
  tracks and the OPPO line).
- Emby.Oppo 0.26.0, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.26.0-beta1

**Beta** (pre-release: the settings page's **Update** keeps offering v0.24.1; install this one by hand). Tested with two players in "Play on…": playback, pause, seek, audio and subtitle tracks, resume point.

- **Several OPPO players** (*Player → Other OPPO players*): add more players, each with a name, an IP address and,
  if needed, an oppo-multiplexer address. Each one appears in Emby's **Play on…** menu under its own name, with
  playback, pause, seek, audio and subtitle tracks, chapters and multi-disc titles, and records the resume point and
  watched state for the user who started the film. The players share the film access (DLNA or the shares); the TV,
  the amplifier, the webhook, the sound warning and the web remote stay with the main player. Asked for by a user with
  two players.
- Each player has its own IP control link: two players no longer wait for each other on port 23.
- Emby.Oppo 0.26.0-beta1, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.25.0-beta6

**Beta** (pre-release, as beta5).

- **Coloured labels for every player:** the OPPO line's picture is shown as coloured labels (4K · 24 fps · Dolby Vision)
  without vidinfo too, read from what the player tells (the picture from the start of a file, the HDR after 90 s): they
  fill in as it tells more.
- Emby.Oppo 0.25.0-beta6, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.25.0-beta5

**Beta** (pre-release: the settings page's **Update** keeps offering v0.24.1; install this one by hand).

- **LG webOS TV, without Home Assistant** (*Optional → TV*, beta): the plugin talks to an LG webOS TV itself. Enter its
  address and click **Pair** (the TV must be on; it asks once to allow the connection), choose the OPPO's input in the
  list, try it with **Switch now**, then tick **Switch the TV to this input when a film starts**. If the TV is off, the
  plugin also tries to turn it on (Wake-on-LAN: "Turn on via Wi-Fi" or "Mobile TV On" must be enabled on the TV).
  Tested on an LG OLED E8.
- **Port 436 reopened again** whenever the OPPO refuses an HTTP call: after the player restarts, it keeps that port
  closed until it is announced again, and the remote lost the tracks and the OPPO line meanwhile.
- **OPPO line:** frame rates as they are usually named (24, 30, 60 rather than 23.976, 29.97, 59.94) and the sound
  without the track's language.
- **For players with `vidinfo`** (a small addition to the oppo-dv-mkv mod, proposed to its author; not in the mod's
  own releases yet): the OPPO line shows what the player really decodes and sends out from the first seconds of a
  film, discs included and without SSH, as coloured labels on one line (4K · 24 fps · 10-bit · Dolby Vision, or
  "HDR10 → Dolby Vision" when the player converts), with the sound under it. And a **warning when the film's sound goes
  to the TV instead of the amplifier** (seen on a UDP-205 with the picture on HDMI 1 and the sound on HDMI 2, after a
  restart over SSH; needs the amplifier in Home Assistant): the remote shows it, the player's kernel log at that
  moment is saved in Emby's log folder (`oppo-sound-lost-*.txt`), and the webhook gets a `sound_lost` event. Unplugging
  the player for 15 seconds is what brings the sound back.
- **Without vidinfo nothing changes:** the OPPO line is as in 0.24 (picture from the player's HTTP interface for files,
  from its kernel log over SSH for discs on a jailbroken player, Dolby Vision / HDR after 90 s; the sound track from
  the OPPO's audio menu).
- Emby.Oppo 0.25.0-beta5, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.24.1

- **Simpler setup page.** It now asks first **how the OPPO plays your films**: *Over DLNA* (recommended, with the
  oppo-dv-mkv mod: nothing else to set) or *From a network share* (NFS or SMB). In DLNA mode the shares are folded
  away as an optional fallback, with a note that a failed share "Test" does not prevent playback over DLNA (for example
  on Windows without SMB 1). Rarely used settings (oppo-multiplexer, start timeout, film server port, SSH) are under
  **Advanced**; home automation and the TheMovieDb key are folded too. Existing settings are kept.
- **Test DLNA** button: checks that the OPPO's DLNA renderer answers and that the plugin's film server serves a test
  file; on a jailbroken player with SSH set up, also that the oppo-dv-mkv mod runs and that the OPPO itself reaches the
  film server (the usual problem: port 8099 closed by Docker's bridge network or Windows' firewall).
- **What the OPPO decodes** (jailbroken players): Dolby Vision dual-layer discs whose layers are logged separately
  (1917) now show their 2160p base layer, and an HDR10 source sent out in Dolby Vision always shows "HDR10 → Dolby Vision".
- Emby.Oppo 0.24.1, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.24.0

**A redesigned remote.** The web remote, which is also what both Android apps show, has a new interface: the film's
artwork behind every page, a colour taken from each film's poster, a playback screen that fits a phone without
scrolling, French trailers, and what the OPPO and the amplifier really output. Screenshots in the README.

<p>
  <img src="https://raw.githubusercontent.com/run51/emby-oppo-remote/v0.24.0/docs/screenshots/phone-home.jpg" width="180" alt="Home">
  <img src="https://raw.githubusercontent.com/run51/emby-oppo-remote/v0.24.0/docs/screenshots/phone-title.jpg" width="180" alt="Film page">
  <img src="https://raw.githubusercontent.com/run51/emby-oppo-remote/v0.24.0/docs/screenshots/phone-player.jpg" width="180" alt="Playback screen">
</p>

- **New web remote** (browser and both Android apps): a new design with the film's artwork behind the pages and a
  colour taken from each film's poster; tabs Home, Library, Search and Remote on a phone, a side bar in landscape
  (from 1100 px). Home shows the film to resume in large with its formats; the Library tab lists Emby's libraries.
  Fonts embedded in the plugin (Inter, Inter Tight, IBM Plex Mono, SIL Open Font License).
- **Film page:** version buttons, Audio and Subtitles tiles, **trailers** in a small label at the top right of the
  artwork (language shown: VF, VOSTFR or VO). Trailers play on the phone (YouTube); a local trailer file can be
  played on the TV. With your own **TheMovieDb API key** (settings page, optional) the French trailers of each film are
  listed first.
- **Playback screen:** the current chapter's picture behind the film's title, the chapter's name and a thin progress
  bar with a handle (drag to seek; the position is sent on release). Everything down to Stop and the fast keys fits a
  phone without scrolling. One chapter number everywhere, from the player's position and the film's chapter marks.
- **What the OPPO outputs**, only as the player reports it: resolution and frame rate (HTTP interface for files; for
  discs, on a jailbroken player with SSH set up, what its decoder logs at the start), bit depth, Dolby Vision / HDR10
  (and "HDR10 → Dolby Vision" when the player converts), and the selected sound track from its own audio menu. Dolby
  Vision dual-layer discs show their 2160p base layer.
- **What the amplifier decodes** (OPPO Home app): its format from Home Assistant (new optional setting, default
  `sensor.<amplifier>_audio_format`, else the amplifier's sound mode) with its volume.
- **Room screen** (link on the playback screen, side bar in landscape): the OPPO's input (its own player, HDMI in,
  ARC, optical, coaxial, USB DAC, HDMI bypass) through IP control (#QIS / #SIS), with a confirmation when a film is
  playing; Showtime and All off in the OPPO Home app.
- **Resume Blu-rays without their menus** (new setting, on by default): resuming a Blu-ray starts its main movie at
  the resume point instead of the disc's menu.
- **Power on from standby fixed:** in network standby the player answers #QPW but not #QPL, and each unanswered query
  held the oppo-multiplexer for 10 s, so a power-on sent while the remote was open could be lost. The plugin now asks
  #QPW first while the player is off, and waits up to 12 s for #PON.
- **After a restart or a power cut** the player keeps its HTTP interface closed until a control app announces itself,
  and the remote lost the position, the chapters and the output line. The plugin now sends the announcement when it
  finds that interface closed.
- Emby.Oppo 0.24.0, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged (the remote is served by the plugin).

## v0.23.0

- **"Restart the OPPO" button** (web remote and Android apps, under "More buttons") for jailbroken players with
  SSH (jb_overlay): the plugin restarts the player over SSH, as unplugging it would, without touching the cable
  (stuck DLNA renderer, IP control not answering…). The player's own `reboot` does nothing; the plugin runs
  `sync; reboot -f`, follows the player until it answers again (about 25 s) and puts it back in standby if it was.
  Off by default: settings page → "Jailbroken player: allow restarting it over SSH", root password (`oppo` by
  default) and a **Test SSH** button, which also warns when the jb_overlay's Telnet is on (`USE_TELNET=1`).
- The SSH client is SSH.NET 2023.0.0 (MIT), embedded in Emby.Oppo.dll: the plugin is still two files. Its known
  advisories concern its SCP client only, which the plugin does not use.
- Emby.Oppo 0.23.0, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.22.4

- **Jailbreak Telnet on port 23 recognised:** with IP Control off, the jailbroken player answers port 23 with its
  Telnet server, so the plugin cannot follow it (remote stuck on "OPPO unreachable", movies taking minutes to
  "start"). "Test the connection" and Emby's log now say so, instead of showing the Telnet greeting as
  unreadable characters. The cause on jailbroken players: the jb_overlay starts a Telnet server on port 23
  when `USE_TELNET=1` (its default) in `/mnt/ubi_boot/jb_overlay/config.ini`; the README explains how to set it
  to 0 over SSH.
- Emby on Windows: the settings page and the README now also explain how to turn SMB 1 on in Windows (the OPPO
  needs it for a Windows share) when the player has no oppo-dv-mkv mod for DLNA.
- Emby.Oppo 0.22.4, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.22.3

- **Emby on Windows:** the settings page now says, above the paths to the movies, that the OPPO cannot use NFS
  with Windows and only speaks SMB 1 (disabled in Windows 10/11), and points to "Play over DLNA" with the
  oppo-dv-mkv mod (no share needed; allow port 8099 in the Windows firewall).
- **"Test" of a path mapping:** when the OPPO refuses the mount, the message gives its answer and what to check
  (share name, username / password, SMB 1 on Windows, NFS permissions). The refusal is also written to Emby's log.
- Emby.Oppo 0.22.3, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.22.2

- **For the Remote 3 Emby driver:** the disc format answer (`/Oppo/Remote/Format`) now says whether "Movie without
  menus" keeps Dolby Vision (`MovieDisc`: reduced disc over DLNA), so a client can offer it on Dolby Vision
  discs without asking the player's state.
- "Movie without menus": when the player takes the reduced disc's link but fetches nothing (its DLNA renderer is
  stuck), the plugin now goes straight to the share instead of trying the full disc over DLNA too, 6 s sooner.
- Emby.Oppo 0.22.2, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.22.1

- **"Test the connection" button** on the plugin's settings page, under the OPPO address: it checks the player's
  IP control link and says what is wrong when it does not answer (connection refused: IP control off or another
  device already connected; no answer: wrong address, player off without network standby, isolated Docker
  network; connection closed; IP control hung…). A player in standby is reported as such: it answers the power
  query but not the playback one. Through an oppo-multiplexer, the messages say so.
- When the player stops giving its playback state, Emby's normal log now says why, once (it was only in the
  debug log), and when it answers again.
- Emby.Oppo 0.22.1, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.22.0

- **DVD folders over DLNA** (oppo-dv-mkv mod): a DVD folder (`VIDEO_TS`) is served over WebDAV like a Blu-ray
  folder, with a link to `VIDEO_TS/VIDEO_TS.IFO`, and the OPPO plays it as a disc: menu, tracks, seeking and
  resume work, and it starts in about a second. Before, DVD folders were played from the share. DVD ISOs
  already played over DLNA, now checked too (including a two-disc title). Thanks to fandangos for confirming
  VIDEO_TS support in the mod.
- Emby.Oppo 0.22.0, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.21.1

- **The remote no longer stays on "Connecting…" when the OPPO is not set up yet.** It now reads "OPPO not
  set up · Set its address in Emby: Dashboard → Plugins → OPPO". Before, the state request failed and the
  remote showed "Emby is not responding", which was misleading. A player that does not answer within 15 s now
  shows "OPPO unreachable" in the same way.
- README: on a Synology with Emby from Package Center, the plugins are now installed with DSM's Task Scheduler
  (a script to paste, no SSH); plugin settings are to be opened in a web browser.
- Emby.Oppo 0.21.1, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.21.0

- **"Movie without menus" keeps Dolby Vision** when DLNA playback is on (oppo-dv-mkv mod): the plugin serves the
  Blu-ray reduced to its main movie, a virtual disc whose navigation plays the main playlist at once, and the
  OPPO plays it as a disc. Dolby Vision, the disc's chapters, its named tracks and resume all work; the movie
  starts in about a second (checked on 1917, Dune and Dune: Part Two, UHD Dolby Vision). The button is
  therefore offered on Dolby Vision discs too when DLNA is on. Without the mod, the previous mode is kept (the
  main movie as one .m2ts file, HDR10 only, button hidden on Dolby Vision discs).
- **Dolby Atmos and DTS:X in every Emby app**, not only in the web remote: once a title is analysed, the
  plugin writes them into Emby's own track information. DTS:X tracks read "English DTS:X 7.1" (track profile);
  Atmos tracks get the title "Dolby Atmos" (for TrueHD, Emby shows the codec name, not the profile; an existing
  track title is kept). A library rescan resets this information: the plugin writes it back a few seconds
  after each item update, and the nightly task checks the whole library.
- The DTS-HD MA audio filter and the "best track" badge now count DTS:X tracks as DTS-HD MA (they are).
- The web remote no longer asks the player for its HDR / audio output in the first 90 s of a movie: on a disc
  started without menus, that query once went unanswered and the OPPO then refused IP control until it was
  switched off.
- Emby.Oppo 0.21.0, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.20.0

- **The title page's audio badges show the disc's best track**, whatever the language selected: a disc with
  a French Dolby Digital track and an English TrueHD Atmos one now reads "TrueHD 7.1 · Atmos" (Backdraft:
  "DTS:X 7.1" instead of the French "DTS"). Order: Atmos, DTS:X, TrueHD, DTS-HD MA, PCM, DTS-HD HRA,
  Dolby Digital Plus, DTS, Dolby Digital, then the number of channels. The track list still selects your
  preferred language.
- **Library filters:** the "Picture" filter is now called "Video"; "4K Dolby Vision" is gone (Dolby Vision
  stays); "HDR" now lists HDR10 / HDR10+ / HLG titles without the Dolby Vision ones. New **Audio** filter:
  Dolby Atmos, DTS:X, Atmos or DTS:X, TrueHD, DTS-HD MA, 7.1 (titles with at least one such track, in any
  language).
- **Updates from the plugin page:** Dashboard → Plugins → OPPO shows the installed versions and the latest
  release on GitHub; **Update** downloads both plugins, checks them (assembly name and version) and replaces the
  installed files (the previous ones are kept in Emby's cache folder), then **Restart Emby** applies them.
  Administrators only. From this version on, no more manual copying for updates.
- New scheduled task **"OPPO: Dolby Atmos / DTS:X"** (daily, 3 am): analyses the titles that have a TrueHD or
  DTS track, so that the audio filter knows them all. First run on a 600-title library: about 7 minutes.
- Emby.Oppo 0.20.0, Emby.IsoBluray 0.5.1 (unchanged). Android apps unchanged.

## v0.19.0

- **Dolby Atmos and DTS:X are shown on the title page** (audio badges and track list: "TrueHD Atmos 7.1",
  "DTS:X 7.1"). Emby's ffprobe (FFmpeg 5.1) does not report them, so the plugin looks at the audio itself:
  the Atmos bit of the TrueHD major sync, the DTS:X extension in DTS-HD MA. Blu-ray discs (ISO or folder):
  48 MB of the movie are read once; MKV files: a few seconds of each TrueHD / DTS track. Results are cached.
  Dolby Digital Plus Atmos (streaming files) is not detected.
- **Audio track choice on some discs:** the OPPO's audio menu follows the disc playlist, and Emby's track
  order can differ from it (a disc carrying an extra track that the playlist does not list, such as Dune).
  The plugin now matches Emby's track to the playlist by language and codec before selecting it on a disc.
- **Windows paths:** Emby libraries on a Windows server (`D:\Movies`, `\\nas\Movies`) now match the path
  mappings (backslashes, any letter case), and Blu-ray folders can be served over DLNA from Windows paths.
  The plugins were developed and tested on Linux (Docker on a Synology NAS); Windows is still untested.
- Includes v0.18.1 (DLNA fixes).
- Emby.Oppo 0.19.0, Emby.IsoBluray 0.5.1 (folder names with a trailing backslash). Android apps unchanged.

## v0.18.1

- **DLNA: the player could freeze when switching movies.** The plugin sent the DLNA renderer a Stop before
  each new link and when falling back to the share. Sent while the mod plays a disc image, that Stop left
  the disc playing, deaf to IP control, and the renderer stopped taking links until the player was
  unplugged. The plugin no longer sends it: the player is stopped through IP control only, as before.
- **DLNA was skipped for no reason after a disc image.** The renderer reports "TRANSITIONING" during and
  after every disc image played by the mod, and still takes a new link then. The plugin took that state for
  a stuck renderer and used the share. It now only skips DLNA when the renderer does not answer; a renderer
  that really is stuck is still detected when it does not request the movie within 6 s.
- Emby.Oppo 0.18.1, Emby.IsoBluray 0.5.0 (unchanged). Android apps unchanged.

## v0.18.0

- **Movies can be played over DLNA, with no network share** (new option "Play over DLNA", off by
  default). It needs the [oppo-dv-mkv](https://github.com/fandangos/oppo-dv-mkv) mod on the player, with
  its "DLNA Disc Images" setting on. The plugin serves the movie itself, on a port of its own (8099 by
  default), and sends its address to the player's DLNA renderer:
  - **ISO files and Blu-ray folders play as a disc**, with menus, Dolby Vision and lossless audio. An ISO
    is served byte for byte with HTTP ranges. A Blu-ray folder is served over WebDAV, and the mod builds
    the disc image from that listing. Most discs start in 1 to 3 s; a UHD folder with many files can
    take 10 to 20 s, while the player builds its image.
  - **MKV, MP4 and M2TS files play as files.** Dolby Vision MKV files keep Dolby Vision.
  - Track selection, the resume point, chapters and the web remote work as before, through IP control.
  - This skips the share mount and the player's HTTP interface (port 436), the steps that failed after a
    player restart or when a share was not released. The share is still used as a fallback: if the
    player does not request the movie within 6 s, if the movie does not start, or if its DLNA renderer is
    stuck ("TRANSITIONING" even after Stop; only unplugging the player cleared it).
  - Emby's own stream URL cannot be used for this: for an ISO, the ISO Blu-ray plugin answers with the
    main title as an M2TS stream, not with the image.
- **"Movie without menus"** button on the title page of Blu-ray and UHD discs (ISO or folder), like the
  "play main movie" of Zidoo players. The plugin serves the clips of the main playlist end to end and
  sends them to the DLNA renderer as an .m2ts file: the movie starts at once, with no menu or trailer.
  This mode does not need the mod.
  - The player has no chapters then: next / previous chapter jump by time to the disc's chapter marks.
  - The player lists the tracks without languages: the web remote shows Emby's track names instead.
  - Not offered on Dolby Vision discs: played as a file, the player outputs the HDR10 base layer only.
  - If the movie does not start, the disc is played normally.
- **Tracks are checked after they are applied.** The player could accept the chosen audio and subtitle
  tracks and then switch back to its own defaults while a file was still starting. The plugin now
  re-reads them a moment later and selects them again if needed.
- **The web remote and the apps no longer say the OPPO is off while it is on.** The player answers IP
  control in a short form ("@OK MEDIA CENTER") when another client, such as the Unfolded Circle Oppo
  driver, switches it out of verbose mode. The plugin only understood the verbose form
  ("@QPL OK MEDIA CENTER"), so every query looked unanswered. Both forms are now accepted.
- Emby.Oppo 0.18.0, Emby.IsoBluray 0.5.0 (unchanged). Android apps unchanged.

## v0.17.2

- **A film starts after the player was restarted** (power button held, power cut): the player then
  answers IP control ("HOME MENU") but keeps its HTTP interface closed until a control app announces
  itself, and the film failed at once with "Connection refused (…:436)". Before a film the plugin now
  also waits for the HTTP interface when the player is already on, sending the announcement while it
  is closed (20 s at most).
- **The web remote no longer upsets the player at the start of a film.** With its player screen open,
  it asked the OPPO for the HDR status (#QHS), the audio and the subtitle type even on a disc menu
  (a UHD ISO starts with a title of a few seconds). The OPPO does not answer #QHS there, each unanswered
  query held the oppo-multiplexer 10 s, and the player then ignored commands for a while (the web
  remote's STOP was lost). These three queries are now only sent during the film itself (a title of
  more than 5 minutes, playback started), like the Oppo driver of the Unfolded Circle remote does. The
  audio and subtitle track lists are still returned at any time.
- Emby.Oppo 0.17.2, Emby.IsoBluray 0.5.0 (unchanged).

## v0.17.1

- **Works again after a power cut of the player:** the OPPO then keeps its HTTP interface (port 436)
  closed, even when it is on, until a control app announces itself. While waiting for the player, the
  plugin now sends that announcement (the UDP datagram the official app sends on port 7624), so a film
  can start without opening another app first.
- Emby.Oppo 0.17.1, Emby.IsoBluray 0.5.0 (unchanged).

## v0.17.0

- **IP control through an oppo-multiplexer** (new optional setting "IP control through"): the player
  accepts a single IP control connection (port 23), so the plugin and another controller (an Unfolded
  Circle remote, for example) kept disconnecting each other. Enter the address of an
  [oppo-multiplexer](https://github.com/henrikwidlund/oppo-multiplexer), e.g. `192.168.1.20:23`; the
  HTTP interface (port 436) still goes to the player.
- Emby.Oppo 0.17.0, Emby.IsoBluray 0.5.0 (unchanged).

## v0.16.1

- **Light mode** for slow devices (remote settings, next to the language): turns off the live blur, shadows and animations, hides the blurred backdrop on the playback screen and loads smaller images. The choice is saved on the device.
- The app bar no longer uses a live blur (it was almost opaque already), which makes scrolling lighter everywhere.
- Emby.Oppo 0.16.1, Emby.IsoBluray 0.5.0 (unchanged).

## v0.16.0

- **Two Android apps (1.3.1):**
  - **OPPO**: the remote without home-automation buttons, for setups without home automation.
  - **OPPO Home**: adds Showtime, All off and the amplifier volume. It replaces the previous app (same package), so an update keeps your settings.
  - Both can be installed side by side.
- **Amplifier volume and mute** through Home Assistant: new settings for the Home Assistant address, a long-lived access token and the amplifier's `media_player` entity. The remote shows the volume (in dB when the receiver reports it), with buttons for volume down, volume up and mute.
- In **OPPO Home**, the phone's volume keys control the amplifier:
  - while the app is open and the amplifier is on;
  - while a title is playing, even with the app in the background or the screen locked. Android shows its volume slider for the amplifier, like with a Chromecast.
  - Holding a key down groups the steps, so the volume follows quickly.
- The browser remote offers both apps to download.
- Emby.Oppo 0.16.0 (embeds both apps), Emby.IsoBluray 0.5.0 (unchanged).

## v0.15.2

- **New icon** for the Android app and the web remote: an "OPPO" wordmark on black.
- **README:** credits to Xnoppo (the project that inspired this one) and to Trevor Doyle.
- Emby.Oppo 0.15.2 (embeds Android app 1.2.1), Emby.IsoBluray 0.5.0 (unchanged).

## v0.15.1

- **Android app 1.2:** the lock-screen / notification controls now refresh on their own, so the chapter and the progress update after "next chapter" or "previous chapter" even when the app is in the background. Before, they only refreshed when the app was reopened.
- Emby.Oppo 0.15.1 (embeds app 1.2), Emby.IsoBluray 0.5.0 (unchanged).

## v0.15.0

- **Android app 1.1:** lock-screen and notification media controls while a movie plays on the OPPO (previous chapter, play/pause, next chapter, stop), with the title, chapter and poster. Allow notifications when Android asks. Update the app from the "Install the app" button or from this release.
- **Library filters:** 3D, 4K Dolby Vision, and duration (under 1 h 45, under 2 h, over 2 h 30).
- **Sagas:** a new row on the home screen shows your Emby collections. A collection without its own poster shows the poster of its first movie.
- Emby.Oppo 0.15.0, Emby.IsoBluray 0.5.0 (unchanged).

## v0.14.1

- **3D:** Blu-ray 3D discs (ISO or BDMV folder) are now detected from the disc itself and marked as 3D in Emby. Emby on its own only detects 3D from tags in the file name. Detection uses the `BDMV/STREAM/SSIF` folder or the 3D playlists. Run the "Blu-ray: tracks and runtimes" task once to mark existing movies.
- **Web remote:** a 3D label is shown on library posters, next to 4K / DV / HDR.
- Emby.Oppo 0.14.1, Emby.IsoBluray 0.5.0, Android app 1.0 (unchanged).

## v0.14.0

First public release.

- Emby.Oppo 0.14.0, Emby.IsoBluray 0.4.0, Android app 1.0.
- English UI by default, with a French translation.
