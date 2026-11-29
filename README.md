# Backloggd Sync


Playnite plugin that sends your play sessions, status, rating and platform to your [Backloggd](https://backloggd.com) journal.

> **Unofficial.** Not affiliated with or endorsed by Backloggd.

[Portugues](README.pt-BR.md) | [Espanol](README.es.md)

## Preview

![Backloggd Sync context menu and theme integration](assets/preview-menu.png)

![Backloggd Sync settings](assets/preview-settings.png)

## What it does

- **Playtime per day:** when a game closes, the session is added to that day in a Log named **Playnite** in the game's journal. Your own Logs are never changed.
- **Status:** Playnite completion status becomes Played, Playing or Backlog (recognized by name in Portuguese, English and Spanish). Only sent when it changes in Playnite.
- **Rating:** the Playnite user score (0-100) becomes a 1-10 rating (half stars). Only sent when it changes.
- **Platform:** PC games (Steam, Epic, Game Pass...) become *Windows PC*; consoles use their own platform. Only filled when the Log has none, so your own choice is kept.
- **Safe by design:** every send writes an exact value for the day, then reads the site back to confirm. Failures stay queued and are retried; sending the same thing twice does not add the time twice.
- **Linking:** games are matched by exact title and release year. When that is not certain, right-click the game > **Backloggd Sync > Link Backloggd game...** and pick the right one; everything pending for that game is sent right after.
- Menus and messages in Portuguese, English and Spanish.

## Install

1. Download the `.pext` from [Releases](../../releases) and open it (or drag it into Playnite).
2. Playnite > **Settings > Extensions > Generic > Backloggd Sync**.
3. Click **Sign in to Backloggd**, sign in in the window and close it. You should see *Connected as <your name>*.

Each release lists the SHA-256 of the `.pext`, so you can compare it with the file you downloaded.

## Settings

- **Send automatically when a game closes**
- **Send playtime:** one session per day in the `Playnite` journal Log
- **Pull higher hours from Backloggd into Playnite:** updates Playnite playtime (only increases, never reduces) and merges dated sessions into GameActivity
- **Send status:** Played, Playing, Backlog
- **Send rating:** Playnite user score (half-stars) and Favorite (= 5 stars), bidirectional when missing in Playnite
- **Sync reviews/comments:** bidirectional sync between Playnite Notes and Backloggd reviews
- **Set the trophy (Mastered):** marks Mastered once when 100% of achievements are unlocked (SuccessStory)
- **Include uninstalled games in sync (Beta):** includes uninstalled library games in scans, plus **Sync library now** button with cancellable progress bar
- **Ignore apps/software:** skips utility/software genres and custom comma-separated names
- **Export diagnostics**, **Check for updates**, **Send pending now**, and a live **Pending items** list with game covers and Playnite release year hints

Per game (right-click > **Backloggd Sync**): link the game (with cover previews), send status/rating now, or never send this game.

## How to report problems

Open an [issue](../../issues/new/choose) with the plugin and Playnite versions and what happened. Attach the lines containing `[BLS]` from `%AppData%\Playnite\extensions.log`. They contain game names and dates but no passwords or cookies; review them before sharing.

## Support

If you enjoy this plugin and would like to support its continued development:

[![Support on Ko-fi](https://ko-fi.com/img/githubbutton_sm.svg)](https://ko-fi.com/uWaazy)

## License

MIT. See [LICENSE](LICENSE).

## More Playnite Projects by uWaazy

- [Dune Crimson (Desktop Theme)](https://github.com/uWaazy/dune-crimson) — Desktop theme with built-in Sync & Achievement cards for **Backloggd Sync**, **Your Gamer Profile Sync**, and **Local Achievements**
- [Your Gamer Profile Sync](https://github.com/uWaazy/ygp-sync-playnite) — Playtime, status, and rating sync for Your Gamer Profile (also integrated into Dune Crimson)
- [Local Achievements](https://github.com/uWaazy/Local-Achievements-Playnite) — Local achievement tracking and notifications for Playnite (also integrated into Dune Crimson)
