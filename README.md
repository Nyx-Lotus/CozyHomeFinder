# CozyHomeFinder

A Dalamud plugin for scouting open housing plots on your character's home world (the only world it can bid on).

- Open plots come from [PaissaDB](https://github.com/zhudotexe/FFXIV_PaissaDB): a full fetch when the window opens, then live changes over its websocket while the window stays open.
- Tabs over the list show every district or just one. Filters: size, private or FC bidding, and "biddable now" (hides plots in the results period or closed until the next entry period). Every column sorts.
- A ward map beside the list shows the selected plot's whole ward (or subdivision), with its open plots pinned by size and its market boards marked. Scroll to zoom, drag to move around, double-click to reset; click a pin to select it. Drag the handle beside the map to resize it, or hide the map with the button at the top right.
- **Your bids**: CozyHomeFinder watches for the deposit when you enter at a placard. If you already bid, open Housing Lottery Status in /timers to import your plot and lottery number (English client). The bookmark on any row marks or unmarks a bid by hand. Bids stay pinned above the list through the results period, with their bid count and a Teleport button to go check the result. Claiming a refund at the placard after a loss clears the bid by itself (English client).
- The top of the Plots page shows whether the lottery is in its bidding (entry) or claiming (results) period, and how long is left.
- **Reminders**: after login, a silent alert card while entries are open and the character hasn't bid, and during results until you've checked whether the bid won ("Teleport" and "Checked" right on the card, or the check mark on the bid) or claimed your refund. It clears itself once that's done, Dismiss hides it until the next login, "Skip this period" stops the reminder to bid until the next entry period, and it stays out of duties and cutscenes. Toggle **Looking to buy** above the plot list to turn both reminders on or off for the current character. Each character starts with your previous setting. Bid tracking stays on.
- **Go** takes you to the plot with [Lifestream](https://github.com/NightmareXIV/Lifestream).
- **Group travel** (off by default): Go also posts the plot in a channel you pick, such as `/p [CozyHomeFinder] Heading to Balmung, Empyreum ward 5 plot 12 (Small)`. Anyone with CozyHomeFinder and group travel on who sees that line in that channel travels there too. Players without the plugin just see the address.

Commands: `/homefinder` (or `/chf`) opens the window, `/homefinder settings` opens its Settings page.

PaissaDB is crowdsourced: a plot's "Last seen" time is when a PaissaHouse user last browsed its ward.

The window has two pages, Plots and Settings, and the same look as CozyMarket. There are six themes: Nyx, Aurum, Plum, Aether, Charcoal and Miku. Each has soft glows and see-through tables, or can be switched to Plain (Charcoal always is). The lottery period can be a seal, a cycle bar or a calendar row of the cycle's days, the map can go on either side of the list, and animations can be turned off. The text is set in [Outfit](https://fonts.google.com/specimen/Outfit) (SIL Open Font License, included in `CozyHomeFinder/Assets/Fonts`).

## License

CozyHomeFinder's code is under the [MIT License](LICENSE). The Outfit fonts in `CozyHomeFinder/Assets/Fonts` keep their own SIL Open Font License (`Outfit-OFL.txt`).
