# CozyHomeFinder

Instructions for AI coding agents (Claude Code, Codex, Antigravity) working in this repo. One file for all of them:
Claude Code reads it through `CLAUDE.md`, and Codex and Antigravity read it directly.
This repo is public, so nothing private goes in here.

CozyHomeFinder is a public FFXIV Dalamud plugin, under the MIT license, shown in game as by "Mihko". It lists open housing
plots on the logged-in character's home world (the only world it can bid on) from PaissaDB, with filters, a ward map,
lottery bid tracking and reminders, and a Go button that travels there with Lifestream. `README.md` describes every
feature from the user's side.

## Layout

The plugin's code is in `CozyHomeFinder/` (Dalamud API 15, `Dalamud.NET.Sdk/15.0.0`, .NET 10, `Dalamud.Bindings.ImGui`).

- `Plugin.cs`: services, commands (`/homefinder`, `/chf`), Go (`SendGo`, `LifestreamLine`, `DescribeGo`).
- `MainWindow.cs`: the window: the strip (Plots and Settings tabs, world and live status, refresh and map buttons) and the
  Plots page: lottery period, your bids, filters, district tabs, plot list, ward map (zoom, pan, plot pins, market boards).
- `SettingsPage.cs`: the Settings page (the other half of `MainWindow`): panels of rows, and picture tiles for visual options.
- `PaissaClient.cs`: PaissaDB REST fetch and websocket, reconnects, periodic full refresh, `FetchStatusAsync`.
- `Models.cs`: PaissaDB JSON models (snake_case), `PlotKey`, `LotteryStatus`.
- `Lottery.cs`: `LotteryClock`, which works out the lottery period with the plot list closed (one known entry-period
  end per world, plus the 9-day cycle: 5 days of entries, 4 of results).
- `Bids.cs`: bid records: marked from the placard's lottery prompt, read from /timers (`ContentsInfo*`), or by hand.
- `Reminders.cs`: the silent alert card after login (entries open and no bid; results in and not checked).
- `GroupTravel.cs`: the optional "heading to" chat line and the listener that follows it. `ChatSender.cs` sends chat.
- `HousingData.cs`: districts, plot pins from `HousingMapMarkerInfo`, map textures, market boards from `MapMarker`.
- `Palette.cs`, `Theme.cs`, `Backdrop.cs`, `Chassis.cs`, `Tables.cs`, `TextWrap.cs`: the look shared with CozyMarket and
  CozyCrafter: six themes (Nyx, Aurum, Plum, Aether, Charcoal, Miku; each can be plain), the strip and its tabs, glows,
  tables, and controls. These are copies of CozyCrafter's files with a few additions (`Palette.Find` and `RowPicked`;
  sorting and `RowButton` in `Tables`). Keep them close to the originals, so a fix there can be copied here.
- `Look.cs`: this plugin's side of the look: loads the fonts, applies the theme around a draw, small shared helpers.
- `PeriodIndicator.cs`: the lottery period as a seal, cycle bar or calendar.
- `Configuration.cs`: settings (if a change breaks old ones, raise `Newest` and convert them in `Update`).
- `Assets/Fonts/`: Outfit, embedded. Keep `Outfit-OFL.txt` beside them.
- `CozyHomeFinder.json`: the plugin manifest (name, punchline, description). The version comes from the `.csproj`.

Outside that folder: `.github/workflows/release.yml` builds and releases, and `.github/feed_entry.py` writes the feed
entry.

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

## Build (Windows, .NET 10 SDK)

```powershell
dotnet build CozyHomeFinder/CozyHomeFinder.csproj -c Release
```

- The Dalamud SDK finds Dalamud in `%APPDATA%\XIVLauncher\addon\Hooks\dev`; set `DALAMUD_HOME` only if it can't.
- The build writes `CozyHomeFinder/bin/Release/CozyHomeFinder/latest.zip` and `CozyHomeFinder.json`.
- There's no test suite. Game-side code (addons, agents, chat, textures) can't be checked outside the game: say so
  instead of claiming it's tested, and check logic you can (regexes, date math, parsing) with a quick script.

## Testing in game

Changes are tested in game through testing releases, not dev plugins: bump the version and push to `main` (see Releases
below). Don't suggest loading the build as a dev plugin.

## Logs

`%APPDATA%\XIVLauncher\dalamud.log` (filter on `CozyHomeFinder` or `[Bids]`). Read it yourself when a bug is reported.
Settings are in `%APPDATA%\XIVLauncher\pluginConfigs\CozyHomeFinder.json` (no secrets, but it holds bid records with
character names).

## Releases (GitHub Actions, `.github/workflows/release.yml`)

This plugin's feed entry is `repo.json`, attached to this repo's latest full GitHub release. The workflow writes it;
don't edit it by hand.

1. Bump `<Version>` in `CozyHomeFinder/CozyHomeFinder.csproj` (patch steps: 0.9.3 -> 0.9.4; minor for a feature).
2. Update `README.md` if a feature changed. Every commit subject since the last release goes into the changelog, so
   write them for users.
3. Push to `main`. Every push builds; when the version has no release yet, the workflow also publishes `v<Version>` as a
   testing build (a pre-release) and adds it to the feed entry's testing fields. It makes the tag itself, so don't push
   tags by hand.
4. Verify the new release has `latest.zip` and `repo.json`.
5. Once a testing version is approved, promote it to stable. This makes the pre-release the latest full release:

   ```powershell
   gh workflow run release.yml -f promote=X.Y.Z
   ```

## Conventions

- User-facing text: plain, specific words. No references to specific people or real houses (no example addresses
  anyone owns); example plots in the UI and docs are made up.
- Settings go on the Settings page as a row in a panel (`Chassis.SettingToggle`, `Chassis.SettingCombo`: name and
  description left, control right). Visual choices get picture tiles, not text links.
- Keep the custom look: no default Dalamud widgets where a themed one exists (`Chassis.Button`, `Chassis.Filter`,
  `Chassis.Toggle`, `Chassis.Check`, `Look.IconButton`, `Tables`). The bright accent button (`primary: true`) is only for
  the one main action. Every theme must stay readable, plain or not.
- New alerts are silent (no sound, no chat line) unless asked, and stay out of duties and cutscenes.
- Commit subjects say what changed from the user's side, with the version in parentheses when it bumps one, e.g.
  `Zoom and pan the ward map (0.8.4)`. The body says why, in plain words.
