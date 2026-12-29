# CozyHomeFinder

A Dalamud plugin for scouting open housing plots on your character's home world (the only world it can bid on).

- Open plots come from [PaissaDB](https://github.com/zhudotexe/FFXIV_PaissaDB): a full fetch when the window opens, then live changes over its websocket while the window stays open.
- Filters: district, size, private or FC bidding, and "biddable now" (hides plots in the results period or closed until the next entry period). Every column sorts.
- A ward map beside the list shows the selected plot's whole ward (or subdivision), with its open plots pinned by size and its market boards marked. Scroll to zoom, drag to move around, double-click to reset; click a pin to select it.
- **Your bids**: CozyHomeFinder watches for the deposit when you enter at a placard. If you already bid, open Housing Lottery Status in /timers to import your plot and lottery number (English client). The bookmark on any row marks or unmarks a bid by hand. Bids stay pinned above the list through the results period, with their bid count and a Teleport button to go check the result. Claiming a refund at the placard after a loss clears the bid by itself (English client).
- The header shows whether the lottery is in its bidding (entry) or claiming (results) period, and how long is left.
- **Reminders**: after login, a silent alert card (like CozyMarket's Item watch deal alerts) while entries are open and the character hasn't bid, and during results until you've checked whether the bid won ("Teleport" and "Checked" right on the card, or the check mark on the bid) or claimed your refund. It clears itself once that's done, Dismiss hides it until the next login, "Skip this period" stops the reminder to bid until the next entry period, and it stays out of duties and cutscenes. Toggle **Looking to buy** above the plot list to turn both reminders on or off for the current character. Each character starts with your previous setting. Bid tracking stays on.
- **Go** takes you to the plot with [Lifestream](https://github.com/NightmareXIV/Lifestream).
- **Group travel** (off by default): Go also posts the plot in a channel you pick, such as `/p [CozyHomeFinder] Heading to Balmung, Empyreum ward 5 plot 12 (Small)`. Anyone with CozyHomeFinder and group travel on who sees that line in that channel travels there too. Players without the plugin just see the address.

Commands: `/homefinder` (or `/chf`) opens the window, `/homefinder settings` opens settings.

PaissaDB is crowdsourced: a plot's "Seen" time is when a PaissaHouse user last browsed its ward.

The interface comes in the same six themes as CozyMarket (Espresso, Nyx, Aurum, Plum, Aether and Miku), each with CozyMarket's effects (drifting backdrop glows, Espresso's steam, glass cards, button sheen) or plain, picked from a dropdown in settings. It is set in [Zen Maru Gothic](https://fonts.google.com/specimen/Zen+Maru+Gothic) (SIL Open Font License, included in `CozyHomeFinder/Assets/Fonts`). The lottery period indicator can be a seal, a cycle bar or a calendar row of the cycle's days (settings), and animations can be turned off.

## License

CozyHomeFinder's code is under the [MIT License](LICENSE). The Zen Maru Gothic fonts in `CozyHomeFinder/Assets/Fonts` keep their own SIL Open Font License (`ZenMaruGothic-OFL.txt`).
