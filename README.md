# CozyHomeFinder

A Dalamud plugin for scouting open housing plots on your character's home world (the only world it can bid on).

- Open plots come from [PaissaDB](https://github.com/zhudotexe/FFXIV_PaissaDB): a full fetch when the window opens, then live changes over its websocket while the window stays open.
- Filters: district, size, private or FC bidding, and "biddable now" (hides plots in the results period or closed until the next entry period). Every column sorts.
- A ward map beside the list shows the selected plot's ward (or subdivision) with its open plots pinned by size. Click a pin to select it.
- **Go** posts a line to chat, by default `/cwl1 everyone (li {world} {district} {ward} {plot})`, so Puppetmaster sends everyone listening to the plot through Lifestream. Change the line in settings.

Commands: `/homefinder` (or `/chf`) opens the window, `/homefinder settings` opens settings.

PaissaDB is crowdsourced: a plot's "Seen" time is when a PaissaHouse user last browsed its ward.
