# Changelog

Every release is published on the [Releases page](../../releases) with the notes below.
Upgrading: `docker compose pull && docker compose up -d` (database changes are applied automatically).

## [1.0.24]

### Added
- **Audience numbers per day** (Admin, Reports, Audience): a "Per day" table with visits, unique devices, Listen live sessions and cheers for each day, with totals. Choose the last 7, 30 or 90 days, a year, or everything stored. Days are counted in UTC.

## [1.0.23]

### Fixed
- **"Listen on your phone" failed with "The audio connection dropped"** on any browser where you were signed in to Admin (introduced in 1.0.22). Listening works again, and you still aren't counted in the stats.

## [1.0.22]

### Added
- **Request history** (Admin, Reports, Songs): the latest 200 requested songs with who they came from (guest pass, paid or free), their status and when they were requested.
- **Cheers per day** (Admin, Reports, Audience): cheers are now saved, so you can see a daily count and the 30-day total, and they appear on the audience chart. Cheers from before this update aren't included.

### Changed
- **You are no longer counted in the stats while signed in as admin.** Visits and Listen live sessions from a browser where you're logged in to Admin are skipped.

### Fixed
- **Requests waited for the whole default playlist** when "Interrupt for requested songs" is off. The "stop after the current song" request was only sent for the first request after the app started; every later request had to wait for the playlist to end. Each request now gets it.

## [1.0.21]

### Added
- **Delete a song** (Admin, Playlists, Edit Songs): the bin button removes a song from QTM (not from FPP). Click it, then "Delete" to confirm. Songs waiting in the queue or playing can't be deleted.

### Fixed
- **Importing playlists now follows changes made in FPP.** A song moved to another FPP playlist moves in QTM too, keeping its title, artist, ratings and play history, instead of showing in both playlists. Songs no longer in any FPP playlist are removed (a song waiting in the queue stays until it has played). A playlist FPP can't read is left as it is.

## [1.0.20]

### Added
- **Special dates** (Admin, Config, Schedule): change one day without touching the weekly schedule. For each date choose the show (normal hours, special hours, or closed) and the idle look (normal, a special look with its own hours, or off). Special dates win over the weekly hours and idle schedule, work with Sunset and Dusk, and can run past midnight. Upcoming dates with changed hours appear on the public Info page (and today's row shows its special hours). Dates more than a week old are tidied away when you save.
- **Test connection** for FPP: checks the address you typed (before saving) and shows FPP's version, state and how many playlists and sequences it has.

### Changed
- **Redesigned Config pages.** Six clearer sections: Schedule (season, weekly hours, special dates), Lights & playback (FPP, default playlist, open and close sequences, idle playlists), Requests & money, Audience, Site & integrations, and New season. On/off features use switches and fold away when off. Times can be a clock time or Sunset / Dusk with a minute offset everywhere. Prices show a $ and request limits read as a sentence. Each section shows a dot when it has unsaved changes, saving shows the server's reason if something is rejected, and "Clear for new season" now spells out what is cleared and kept and asks you to type CLEAR. Rows fit on a phone screen.

## [1.0.19]

### Added
- **Idle playlists** (Admin, Config, Show & schedule): a static look for each day of the week (any FPP playlist, or one sequence on loop) that plays while the show is closed, between a start (Sunset, Dusk or a set time) and an end time. It steps aside the moment the show opens, returns after the show's lead-out and close sequence, and at the end of its hours finishes its current loop and goes dark. "Every day" copies one day's look and hours to the whole week.

## [1.0.18]

### Fixed
- **Requests no longer get stuck behind a looping default playlist when "Interrupt for requested songs" is off.** The current song now finishes (FPP's "Stop Gracefully", which also runs the playlist's lead-out), then the request plays, then the default playlist resumes with the next song. Before, a request waited for the whole playlist to end, which never happens if it loops.

## [1.0.17]

### Added
- **Lead-in and lead-out for moving heads.** Requested songs now run the lead-in and lead-out of the song's FPP playlist once per show instead of never: the lead-in plays before the first requested song (or the first song after switching playlists), and the lead-out plays about 60 seconds after the queue empties or when the show closes. Set them on each playlist in FPP; nothing to configure here.
- **Show open and close sequences** (Admin, Config, FPP): pick a sequence that plays once when the show opens (season start, show hours begin, or the override is turned on) and another once when it closes. The open sequence plays before any playlist lead-in, and the close sequence plays after the lead-out. They never replay if the app restarts mid-show.

### Changed
- **Reorganised admin pages.** Config is split into five groups with a side menu (Show & schedule, Falcon Player, Requests & money, Audience, Site & integrations). Reports are split into Money, Audience and Songs. A status bar at the top of every admin page shows whether the show is live and holds the Automatic / Force on / Force off switch. Saving now uses an "unsaved changes" bar (with Discard) instead of a floating button, and the Config tab shows a dot while changes are unsaved. The Queue tab opens first and shows the live queue above the player diagnostics. "Clear for new season" moved from Reports to Config, Show & schedule. The weekly schedule fits on phones.

### Fixed
- **The default playlist now picks up where it left off** after a requested song, instead of starting over at the first song. If the interrupted song was less than half played it restarts from its beginning, otherwise the playlist continues with the next song. A new show (after the season or hours close) still starts from the top.
- The queue state showed "playing default playlist" while a requested song was playing.

## [1.0.16]

### Added
- **Clear for new season** (Admin, Reports): the old "Reset stats" button now also clears all donations and the supporters list (so the donation goal restarts at $0), song ratings, the played-song history and the live activity feed. Songs, playlists, settings, friends & family passes and anything still in the queue are kept.

### Fixed
- **Listen live on iPhones:** audio only played through headphones while the ringer switch was on silent. It now plays through the phone speaker.

## [1.0.15]

### Changed
- README rewritten, with fresh screenshots of the whole app.
- Docs corrections for MQTT.

## [1.0.14]

### Added
- **Reorder playlists and songs** in Admin with arrows or drag and drop. New items from FPP imports go to the end.

## [1.0.13]

### Added
- **Friends & family passes:** give someone a code or a link to sign in, listen, and pick songs for free, even when the show is closed. Passes can be revoked at any time.

### Fixed
- The song list no longer shows FPP's temporary playlist or empty playlists, and says "1 song" correctly.
- The Info page shows the real release version.

## [1.0.12]

### Added
- **Listen live statistics** (taps, listeners, time listened) and a **Reset stats** button.
- **Sun-based schedules:** show hours can use Dawn, Sunrise, Sunset and Dusk with offsets. FPP's latitude and longitude are imported.

### Fixed
- The default playlist no longer starts outside the season or the scheduled hours. Saving settings can no longer flip the manual override by accident, and a banner shows when the override is forcing the show on or off.
- The Listen card sometimes did not appear on first load.
- Pinch zoom is disabled on phones.

## [1.0.11]

### Added
- **Season start and end dates** and a manual **on / off / auto override**, also controllable over MQTT (`<prefix>/control/show`).
- **Audience features:** a Cheer button, a donation goal, live activity pop-ups and a festive light string.
- **Supporters list** with optional names (anonymous by default), switchable in config.
- **Listen live:** the show's audio on visitors' phones with very low delay. FPP sends Opus RTP to the server, which relays it over a WebSocket. No port forwarding. See [docs/LISTEN.md](docs/LISTEN.md).
- A redesigned, calmer interface.

### Changed
- Em dashes removed from all text.
- Removed the "neighbors tuned in" line from the home page.

## [1.0.10]

### Added
- Star favicon and a matching seasonal header logo.
