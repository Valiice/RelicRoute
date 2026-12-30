# RelicRoute

[![GitHub Downloads (all assets, all releases)](https://img.shields.io/github/downloads/Valiice/RelicRoute/total?style=flat-square&color=blue)](https://github.com/Valiice/RelicRoute/releases)
[![GitHub Release](https://img.shields.io/github/v/release/Valiice/RelicRoute?include_prereleases&style=flat-square&color=green)](https://github.com/Valiice/RelicRoute/releases/latest)
[![GitHub License](https://img.shields.io/github/license/Valiice/RelicRoute?style=flat-square&color=orange)](LICENSE.md)
[![GitHub Issues](https://img.shields.io/github/issues/Valiice/RelicRoute?style=flat-square)](https://github.com/Valiice/RelicRoute/issues)
[![Download Latest Zip](https://img.shields.io/badge/Download-Latest%20Zip-blue?style=flat-square)](https://github.com/Valiice/RelicRoute/releases/latest/download/RelicRoute.zip)
[![Discord](https://img.shields.io/badge/Discord-Join-5865F2?style=flat-square&logo=discord&logoColor=white)](https://discord.gg/hugEwtvCGM)

Make any relic weapon without keeping the wiki open.

Pick a relic and a job. RelicRoute looks at what you already own and shows your next step: what you need, how much of it you have, where to get it and how many runs are left. Click a place to teleport there.

It covers the Zodiac, Anima, Eureka, Resistance, Manderville and Phantom weapons.

**RelicRoute is in beta.** If RelicRoute and your quest journal disagree, trust the journal and please tell me on [Discord](https://discord.gg/hugEwtvCGM).

## Installation

1. Add my custom plugin repository: [https://raw.githubusercontent.com/Valiice/DalamudPluginRepo/master/repo.json](https://github.com/Valiice/DalamudPluginRepo)
2. Search for **RelicRoute** in the Plugin Installer.
3. Install and Enable.

Not on the official repo. Alternatively, build with `dotnet build RelicRoute/RelicRoute.csproj -c Release` and load `RelicRoute/bin/Release/RelicRoute.dll` as a dev plugin.

Two other plugins are optional:

- **Lifestream** takes you to other worlds. Without it you can still teleport on your own world.
- **Sonar** finds FATEs outside the zone you are in.

## Usage

Type `/relicroute` and choose a relic and a job at the top. The third list says how you like to get things, for example with tomestones, gil or duties.

The window has three tabs:

- **Now** is the step you are on. It also says if the weapon has to be equipped or can stay in your bags, and if you can run the duty unsynced. If a duty or quest is still locked, it tells you which quest to do next and where it starts.
- **Buy ahead** shows what you can already buy for later steps, so capped tomestones do not go to waste. It also warns you about items that do not drop yet.
- **Whole route** shows everything left and what it costs in total.

Good to know:

- Click a map pin to teleport to the nearest aetheryte. Right-click it to only see the place on the map. Either way the NPC gets a red outline, and in a shop the item to buy is marked in red.
- If the weapon you need is in your bags or armoury, click "Equip now" to put it on. This does not change your gear set, so changing jobs puts the old weapon back.
- Hover an item to see how many you have. Right-click it to find it in your bags and retainers, see the recipe or copy the name.
- "About" in front of a number means it is an average, because the amount differs per run.
- "Other ways" lists the other places to get something. Click "Use" to switch to one.
- RelicRoute ticks off what you already have or did. That includes most things from before you installed it, such as finished quests, the duties of the relic quest you are on and finished Zodiac books. If something is missing, tick it yourself.
- For the Complete Anima weapon you see the exact aetheric density out of 2,000 while you are on that quest.
- Items and weapons on your retainers and in your saddlebag count too, and RelicRoute tells you where they are. The game only knows what was there the last time you opened them, so open each one once if something is missing.
- For the Trials of the Braves, the Now tab lists what is left in your current book: FATEs, dungeons, leves and enemies, with where to find them. It also says when a FATE only starts after another one, or when you have to talk to someone first.
- Drag an edge or corner to resize the window. It remembers its size.
- Double-click the top of the window to make it small.

## How long will it take?

The Now tab shows how long the current step takes, and Whole route shows it for everything that is left. You see two times:

- **At your pace** uses the tomestones and seals you really earn per day and how long your duties take. RelicRoute needs about three days to learn this. Until then it says "At a normal pace", which means every daily roulette once a day and an hour of other runs.
- **As fast as possible** is the playing time if you take the quickest way for every part and do nothing else. A tip below it shows which duty to repeat for tomestones and how many runs that takes.

What you already have is taken off. Both are estimates. Queues, story quests you still have to unlock and luck with random drops are not included.

## FATEs

Click the eye next to a FATE to watch it. FATEs your current step needs are watched for you.

When a watched FATE starts in your zone, you get a message and a flag on the map. To hear about other zones and worlds, connect Sonar once:

1. RelicRoute lists the FATEs Sonar does not report yet. Click a name to copy it.
2. Click "Open Sonar", go to the FATEs tab, paste the name in the search box and tick Chat.
3. To hear about other worlds too, set "Default Report Jurisdiction" on that tab to Data Center.

From then on, one click on the link in chat takes you to the FATE, even on another world.

## Limitations

- For the Phantom weapons, the four aetherwells and the duties of the last step only count while RelicRoute is running. If you already had some, type in the number under "done so far" or tick the duties.
- Your pace is also only measured while RelicRoute is running.
- These are not counted for you, so fill them in yourself: materia infused (Novus), treatments done (Anima), logos actions (Eureka) and the overworld memories (Phantom).
- A game patch can break the plugin until it is updated.

## Help and support

Questions, bug reports and ideas are welcome on Discord: [join Vali's Plugins](https://discord.gg/hugEwtvCGM).

The plugin is free and stays free. If you want to say thanks, you can [buy me a coffee on Ko-fi](https://ko-fi.com/valiice). A donation is only a thank-you and buys nothing extra.

## License & Copyright

Copyright © 2026 Valiice

RelicRoute is licensed under the GNU Affero General Public License v3.0; see [LICENSE](LICENSE.md) for details. You are free to use, modify, and redistribute the source code, provided derivative works keep the same license, credit this project with a link back to [https://github.com/Valiice/RelicRoute](https://github.com/Valiice/RelicRoute), and retain this copyright notice.
