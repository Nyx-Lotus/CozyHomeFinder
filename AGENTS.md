# CozyHomeFinder

Instructions for AI coding agents (Claude Code, Gemini CLI, Codex) working in this repo. One file for all of them:
`CLAUDE.md` imports it, and Codex reads it natively.

CozyHomeFinder is a public FFXIV Dalamud plugin, under the MIT license, shown in game as by "Mihko". It lists open housing
plots on the logged-in character's home world (the only world it can bid on) from PaissaDB, with filters, a ward map,
lottery bid tracking and reminders, and a Go button that travels there with Lifestream. `README.md` describes every
feature from the user's side.

## Layout

All the code is in `CozyHomeFinder/` (Dalamud API 15, `Dalamud.NET.Sdk/15.0.0`, .NET 10, `Dalamud.Bindings.ImGui`).

- `Plugin.cs`: services, commands (`/homefinder`, `/chf`), fonts, theme, Go (`SendGo`, `LifestreamLine`, `DescribeGo`).
- `MainWindow.cs`: the main window: header and phase indicator, Your bids strip, filters, plot list, ward map (zoom,
  pan, plot pins, market boards).
- `SettingsWindow.cs`: the settings window (cards of rows; picture tiles for visual options).
- `PaissaClient.cs`: PaissaDB REST fetch and websocket, reconnects, periodic full refresh, `FetchStatusAsync`.
- `Models.cs`: PaissaDB JSON models (snake_case), `PlotKey`, `LotteryStatus`.
- `Lottery.cs`: `LotteryClock`, which works out the lottery period with the plot list closed (one known entry-period
  end per world, plus the 9-day cycle: 5 days of entries, 4 of results).
- `Bids.cs`: bid records: marked from the placard's lottery prompt, read from /timers (`ContentsInfo*`), or by hand.
- `Reminders.cs`: the silent alert card after login (entries open and no bid; results in and not checked).
- `GroupTravel.cs`: the optional "heading to" chat line and the listener that follows it. `ChatSender.cs` sends chat.
- `HousingData.cs`: districts, plot pins from `HousingMapMarkerInfo`, map textures, market boards from `MapMarker`.
- `Theme.cs`, `Effects.cs`, `Palettes.cs`: the look: six CozyMarket palettes (with or without effects), Zen Maru Gothic
  fonts, cards, pills, phase indicators (seal, cycle bar, calendar), and CozyMarket's effects ported over.
- `Configuration.cs`: settings (bump `Version` and migrate if a change breaks old configs).
- `Assets/Fonts/`: Zen Maru Gothic, subset to Latin, embedded. Keep `ZenMaruGothic-OFL.txt` beside them.

## Data facts worth knowing

- PaissaDB: REST `https://paissadb.zhu.codes/worlds/{id}`, websocket `wss://paissadb.zhu.codes/ws` (anonymous works).
  Ward and plot numbers are 0-indexed; show them +1. District ids are TerritoryType ids (339 Mist, 340 Lavender Beds,
  341 Goblet, 641 Shirogane, 979 Empyreum). `purchase_system` flags: 1 lottery, 2 FC, 4 individual. `lotto_phase`:
  1 entry, 2 results, 3 unavailable.
- Ward map: `HousingMapMarkerInfo` subrows per district; the first 60 are plots (0-29 main ward, 30-59 subdivision).
  Pixel = (world + map offset) * SizeFactor / 100 + 1024 in the 2048 px map texture. Map texture
  `ui/map/{id}/{id without slash}_m.tex`. Market boards are `MapMarker` rows with icon 60570, already in texture pixels.
- Lifestream address: `/li <world> <district> <ward> <plot>` with districts `mist`, `lavender`, `goblet`,
  `shirogane`, `empyreum`.
- The /timers lottery wording and the placard prompt matching are English-client text and only partly confirmed in
  game. The /timers reader logs what it reads as `[Bids]` lines in dalamud.log; use those to tune it.

## Build

```powershell
dotnet build CozyHomeFinder/CozyHomeFinder.csproj -c Release
```

- The Dalamud SDK finds Dalamud in `%APPDATA%\XIVLauncher\addon\Hooks\dev`; set `DALAMUD_HOME` only if it can't.
- The build writes `CozyHomeFinder/bin/Release/CozyHomeFinder/latest.zip` and `CozyHomeFinder.json`.
- There's no test suite. Game-side code (addons, agents, chat, textures) can't be checked outside the game: say so
  instead of claiming it's tested, and check logic you can (regexes, date math, parsing) with a quick script.

## Testing in game without a release

Add `CozyHomeFinder/bin/Release/CozyHomeFinder/CozyHomeFinder.dll` under Dalamud Settings > Experimental >
Dev Plugin Locations, then rebuild and reload from the dev plugin list. Turn the installed CozyHomeFinder off first so
two copies don't run.

## Logs

`%APPDATA%\XIVLauncher\dalamud.log` (filter on `CozyHomeFinder` or `[Bids]`). Read it yourself when a bug is reported.
Settings are in `%APPDATA%\XIVLauncher\pluginConfigs\CozyHomeFinder.json` (no secrets, but it holds bid records with
character names).

## Releases (GitHub Actions, `.github/workflows/release.yml`)

The feed is `https://repo.cozyatelier.moe` (Val's site, which merges this repo's feed entry with her other plugins').
It reads `repo.json` from this repo's latest full release.

1. Bump `<Version>` in `CozyHomeFinder/CozyHomeFinder.csproj` (patch steps: 0.9.3 -> 0.9.4; minor for a feature).
2. Update `README.md` if a feature changed. The commit subjects since the last release become the changelog, so write
   them for users.
3. Push to `main`. The workflow builds every push; when the version has no release yet it publishes `v<Version>` as a
   testing build (a pre-release). Only people with testing versions turned on in Dalamud get it.
4. To make a tested version stable for everyone: `gh workflow run release.yml -f promote=X.Y.Z` (or Actions > Release >
   Run workflow). `.github/feed_entry.py` keeps `repo.json` in step after every build and promotion.
5. Verify the release has `latest.zip` and `repo.json`. Tag pushes may be blocked from some environments; the workflow
   makes the tag itself, so don't push tags by hand.

## Conventions

- User-facing text: plain, specific words. No references to specific people or real houses (no example addresses
  anyone owns); example plots in the UI and docs are made up.
- Settings go in the settings window as a card row (name and description left, control right). Visual choices get
  picture tiles, not text links.
- Keep the custom look: no default Dalamud widgets where a themed one exists (`Theme.Pill`, `Theme.IconButton`,
  `Effects.Toggle`, cards). Every theme must stay readable, with effects on and off.
- New alerts are silent (no sound, no chat line) unless asked, and stay out of duties and cutscenes.
- Don't delete anything (releases, tags, files, branches) without a backup you've verified.

## Commits

- Author and committer: `Valerie Zarabozo <2290334+Nyx-Lotus@users.noreply.github.com>`, never Claude.
- Disclose AI help with an `Assisted-by: Claude` trailer (or the agent's name). No `Co-authored-by:` trailer, and no
  `Claude-Session:` lines or session links in commits or PR descriptions.
- Subject line: what changed, from the user's side, with the version in parentheses when it bumps one, e.g.
  `Zoom and pan the ward map (0.8.4)`. Body: why, in plain words.
- Never rewrite or force-push `main` without Val's explicit OK.
