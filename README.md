<h1 align="center">Advance Mode</h1>

<p align="center">
  <b>The new content of the Game Boy Advance version of A Link to the Past in Triforge,<br>and its look, sound and texts if you like. Loaded from your own GBA ROM.</b>
</p>

<p align="center">
  <b>English</b> · <a href="README.de.md">Deutsch</a> · <a href="README.fr.md">Français</a> · <a href="README.es.md">Español</a> · <a href="README.it.md">Italiano</a> · <a href="README.ja.md">日本語</a>
</p>

---

> [!CAUTION]
> ## Fan-made. Nothing to do with Nintendo. No copyrighted content.
> **This mod is made by a fan, for free.** It is not made, approved, sponsored or supported by Nintendo, nor linked to it in any way.
>
> **You will not find any file or asset of the game here**: no ROM, no graphics, no music, no sounds, no maps, no texts, neither in this
> repository nor in the downloads. **You need your own GBA ROM.** The mod unpacks everything it needs from that ROM, on your own device,
> and sends nothing anywhere. Without a ROM, it adds nothing to the game.
>
> **Never ask for a ROM here, and never post one**, nor a link to one: such messages are deleted. See [Legal](#legal).

Advance Mode is a mod for [Triforge](https://github.com/Lejiww/Triforge), the fan-made PC port of A Link to the Past.

When the game came to the Game Boy Advance in 2002, it gained things the Super Nintendo never had: the Palace of the Four Sword, the
lumberjack's riddles, a new spin attack, a second ending, diving and more. It also got a new title screen, brighter colors, other sounds,
Link's voice and revised texts.

Advance Mode adds the new content to your game in Triforge. With one more choice in its menu, the **GBA Mode**, the rest of the game looks,
sounds and reads like the GBA version too. The graphics, sounds, maps and texts for this come from your own GBA ROM.

This is an **early test version**. Please back up your save before you use it. The [changelog](CHANGELOG.md) lists what is new in each version.

## What you get

| | |
|---|---|
| **Palace of the Four Sword** | The bonus dungeon inside the Pyramid of Power: 13 rooms with their enemies and puzzles, four tougher bosses, the four swords, and the final fight against the four Links. Inside, the inventory shows which of the four swords you have. |
| **The lumberjack's riddles** | Ten riddles. Catch each answer with your net and bring it back. Your reward is the Hurricane Spin, a spin attack you can steer. |
| **The Dark World ending** | Beat the four Links to see it: nine places, nine bosses, and a list of how often you used each item. |
| **Two shops** | The shield shop beside the Pyramid of Power sells the small shield and the Red Shield, and gives you back a Mirror Shield that a Like Like has eaten. The new shop in the Village of Outcasts sells a bee, a fairy and, if you show the owner one yourself, a golden bee. |
| **Shovel** | Link keeps it when he gets the flute and digs in all four directions. Sometimes he finds a heart, a small magic jar or a rupee, and three treasures are buried out there. |
| **Sparkling rocks** | When you walk into a new area, a small rock sometimes sparkles, in the Dark World a skull. Strike it with your sword and rupees pop out, but after eleven hits it throws lit bombs. |
| **Diving** | Press the sword button while swimming to duck under water for a moment. |
| **Quest book** | The riddles and the palace as two side quests in Triforge's quest book, with your progress and the next step. This is an extra of this mod, the GBA version has nothing like it. |
| **Achievements** | The 62 achievements of the GBA version on RetroAchievements, rebuilt in Triforge's own achievement list, with the same titles and texts. If you like, there is a bonus set with 19 hard ones. This is not an official set, and there are no RetroAchievements points. |
| **Sound** | Link's voice, the GBA sound effects and the GBA music. |
| **Graphics** | The GBA's colors, icons, numbers, HUD layout, dungeon names and screen size. At 240 x 160, the picture stands still in most boss fights, as on the GBA. |
| **Small details** | The item at the wishing well floats up and down, the pond fairies appear a little lower, a bomb or an arrow rises from Link at the Pond of Happiness, and Ganon's hand and forearm are drawn as on the GBA when he holds his trident. His staff can also pass in front of his shoulder, which is an extra of this mod. Another extra: the two white dots below the witch's face are brown, as her chin. |
| **Inventory** | The GBA's item menu: green brackets, all four bottles at once, shovel and flute in separate places, and the four swords when you are in the palace. |
| **Title screen** | The golden subtitle with the GBA's copyright line, the blue sword, the red lettering with its background, and the blinking "Press Start" line. |
| **Texts** | The GBA's texts for the whole game, in English, French, German, Spanish or Italian. |
| **Names** | Some people, places and items have other names on the GBA: the wise men are sages, and the Hook Shot is the Hookshot. |
| **Extras** | A ninth landing place for the flute above Turtle Rock, four Like Likes beside the pyramid, Maple in the witch's hut, signs you can cut down with the Master Sword, and a flute bird that flaps its wings in three frames instead of two. |

**Pick what you like.** At the top of the mod's menu, a preset sets all switches at once:

- **Only New Content** (default): the palace, the lumberjack's riddles, the quest book, the two shops, the Like Likes beside the pyramid,
  the shovel with its finds, the sparkling rocks, the bomb or arrow at the Pond of Happiness, diving, the ninth landing place, the
  achievements, Maple, the bird, cutting signs, the witch's chin fix, and the golden subtitle on the title screen, with the mod's name and
  version in the corner. In widescreen, the text box also moves to the middle. Everything else stays as in the Super Nintendo game.
- **GBA Mode**: also the title screen, texts, names, colors, graphics, small details, inventory, HUD, screen size and sound of the GBA.
- **Custom**: your own mix. The menu switches to it by itself as soon as you change a switch.

The presets only change this mod's switches. Triforge's own HD effects stay the way you set them, so turn those off as well if you want the
plain GBA look.

## Which version of the game do I need?

You need **A Link to the Past & Four Swords** for the Game Boy Advance. Any of these three versions works:

| Version | Languages | Checksum (SHA-1) |
|---|---|---|
| Europe | English, French, German, Spanish, Italian | `3BB7F97ADA7D60D8D334B271084EFFD1DB853B32` |
| USA | English | `A272055ABBBF6C26B0CD54C87395D01699589161` |
| Japan | Japanese | `FB3803F6A806154DC93541D17A6D53203CB339EE` |

The mod recognizes your version by itself. The ROM has to be the original one: patched, translated or trimmed ROMs are refused, and the mod
then shows you your file's checksum next to the three it accepts. The file must end in `.gba` and must not be inside a ZIP.

To check your file yourself on Windows, open PowerShell:

```powershell
Get-FileHash -Algorithm SHA1 "C:\path\to\your\rom.gba"
```

On Linux, use `sha1sum rom.gba`; on macOS, `shasum rom.gba`.

As with every Triforge mod, you also need Triforge itself, set up with your own Super Nintendo ROM.

## Installation

1. Download `GbaContents-<version>.tfmod` from the [releases](../../releases). (`GbaContents` is the mod's internal name.)
2. In the Triforge launcher, open **My mods**, press **+ Add a .tfmod** and choose the file. The launcher tells you that the mod is not from
   its catalogue and asks you to confirm.
3. Press **Install…** and tick the profile you want to use it in.
4. Start that profile, open the game's options, go to the **MODS** tab and choose **Advance Mode**.
5. Press **Choose GBA ROM (.gba)** and pick your file.

The mod unpacks your ROM once, which takes about two seconds on an average PC. When you update the mod, it does this again by itself. You
do not have to choose the ROM a second time.

> [!IMPORTANT]
> **Do not share the mod's folder once you have chosen your ROM.** Its `roms` folder contains a copy of your ROM and the data unpacked from
> it.

**Removing the mod:** if you used **GBA Mode** or the **GBA HUD** switch, choose the preset **Only New Content** first. That puts your own HUD
layout back. If you remove the mod while the GBA HUD is still on, the HUD keeps the GBA layout.

## How to get into the palace

1. In the Dark World, go to the Pyramid of Power. There is an opening in its wall, and as on the GBA it is always open.
2. Inside, a doorkeeper asks for 20 rupees. He only lets true heroes pass: you must have **beaten Ganon** and **solved all ten riddles**.
3. The lumberjack offers you his riddles once you have the **bug-catching net** and the **Master Sword**.

On the GBA, the doorkeeper and the lumberjack also check your progress in Four Swords. Four Swords is not part of this mod, so the ten riddles
and the Master Sword take its place.

The **quest book** shows what to do next, without giving away the answers to the riddles. Open the game's options, go to **MODS** >
**Advance Mode** and choose **Quest book**. From there you can also show a quest on the HUD and the map.

Just want to look around? The mod's menu has a group called **Test options**. There you can make the doorkeeper let everyone pass, or jump
straight into the palace.

## Settings

The mod's menu is in English, or in German if your game is in German. All switches are grouped as they are here:

| Group | Setting | Only New Content (default) | GBA Mode |
|---|---|---|---|
| **Palace of the Four Sword** | Access to the palace, and its enemies | On | On |
| | Bosses: how they fight, their colors and graphics | On | On |
| | Light gray flash on enemies and bosses, sparks that keep their color. When off, they flash in color as on the Super Nintendo | Off | On |
| | Current in HD water (needs Triforge's HD water) | On | On |
| **New abilities** | Diving with the flippers: off, in the palace, everywhere | Everywhere | Everywhere |
| | Cutting signs, sparkling rocks, Maple in the witch's hut, bird with three frames, side quests in the quest book | On | On |
| | Maple in the BS magic shop (gray: needs Broadcast Mode, which is not out yet) | – | – |
| | Ninth flute landing place, keeping the shovel, digging in four directions, finds while digging | On | On |
| | Digging as fast as on the GBA | Off | On |
| | Like Likes and shield shop at the pyramid, new shop in the Village of Outcasts | On | On |
| **Sound** | Link's voice, GBA sound effects, GBA music (everywhere, or only in the palace) | Off | On |
| **Colors and graphics** | GBA colors, GBA icons, Dark World dungeon colors, Link's bare hands | Off | On |
| | Outside the palace: light gray flash on hit enemies, sparks that keep their color | Off | On |
| | Bomb or arrow at the Pond of Happiness | On | On |
| | Floating item at the wishing well, lower pond fairies, Ganon's trident arm | Off | On |
| | Fixed staff for Ganon, only together with his trident arm | On as soon as the arm is on | Off |
| | Witch's chin fix | On | Off |
| **Title screen** | Golden subtitle with the GBA's copyright line, the mod's name and version in the lower left corner | On | On |
| | GBA sword, "Press Start" line, red lettering and background | Off | On |
| **Texts** | Text box in the middle, in widescreen and in the tall picture | On | On |
| | GBA texts: new content only, or the whole game | New content only | Whole game |
| | Changed names, whichever texts you use: in conversations and on signs in English and German, in the inventory in every language of your ROM | Off | On |
| **HUD** | GBA HUD, GBA numbers, dungeon names (**Nameplates**) | Off | On |
| | Word above the hearts | On | Off |
| | GBA inventory | Off | On |
| | Green GBA brackets in the SNES inventory instead of the circle | Off | Off |
| **Screen** | GBA screen size: 240 x 160, or a larger 336 x 224 | Off | 240 x 160 |
| | Filling the black space beside narrow rooms in widescreen | Off | Off |
| **Achievements** | GBA set with 62 achievements | On | On |
| | Bonus set with 19 hard achievements | Off | Off |

The GBA music needs about 150 MB. The mod makes it from your ROM in the background the first time you turn it on, or choose GBA Mode, so you
can keep playing.

## What comes from your ROM, and what is rebuilt?

| Read from your ROM | Rebuilt in C#, modeled on the original |
|---|---|
| Rooms, walls, colors and enemy placement | How the bosses, the four Links and the new enemies move and fight |
| Graphics of the characters, swords, menus, icons and title screen | The palace puzzles, the riddle quest and the Hurricane Spin |
| Texts and dungeon names | The sequence of the ending, the sparkling rocks, and the small details at the ponds and on Ganon |
| Sound effects, voice and music | The visible current in HD water, which does not exist on the GBA |
| The house and the lines of the new shop, the inventory, Link's pictures while digging | How the shops and the digging work, and where the furniture stands in the new shop |
| The icons of the achievements | The conditions of the achievements |

The changed names in the inventory come from your ROM. For conversations and signs, the mod's code contains a short word list, such as
"wise men" and "sages". It contains no dialogue from the game. The titles and texts of the achievements are not from the game either: they
come from the set on RetroAchievements.

## Compatibility

- Needs **Triforge 1.13.0 or newer**. Older versions cannot load the mod (it needs modding API 14.42).
- Only tested on **Windows**: during development mostly with Triforge 1.11.0, the current version 0.10.6 with 1.13.0 and briefly with
  1.14.0.
- **Multiplayer** is untested.
- Not tested yet on Linux, macOS and Android. If you try it there, please tell us how it goes in the [issues](../../issues).
- Mostly tested with the European ROM. The US and Japanese ROMs have only been tested in parts, never through the whole quest.
- If the mods **Keep The Shovel** or **Turtle Rock Flute Warp** are running too, they take care of the shovel or the ninth landing place. The
  three buried treasures are there all the same.

## Known bugs

These are the known problems of the current version, 0.10.6:

- **Early test version:** the changes were checked in separate test runs, but this version has not been played through in one go yet. Please use
  a second save file.
- The newest parts have only been checked in those test runs, not in normal play: everything new since 0.10.0, the achievements, the
  Hurricane Spin against the four Links, digging across the border to the next area, and the text box in the middle.
- Only 22 of the 81 achievements have been unlocked in tests so far. If one does not unlock for you, please tell us.
- Triforge cuts off ten long achievement texts in its list with "…".
- GBA sound effects: things that happen off screen are as loud as on screen. On the GBA they get quieter there.

## Known limitations

- If your GBA ROM does not include the language of your game, the new characters speak English, and all other texts stay as they are in your
  game.
- With the Japanese ROM, the mod cannot read the texts yet. The new characters then say short sentences written for the mod, and all other
  texts stay as they are in your game.
- The title screen still moves as on the Super Nintendo. Only its lettering, sword and background change.
- When you move from one palace room to the next, the screen briefly goes black instead of scrolling.
- The list in the ending only counts what you do after installing the mod.
- Continuous sounds such as rain and waterfalls stay as they are on the Super Nintendo.
- With the GBA colors, the fog in the Skull Woods and the Lost Woods only gets brighter if Triforge's **Open world** option is off.
- Lightning in boss fights and the Ether Medallion flash as on the Super Nintendo.
- The achievements have no connection to RetroAchievements. If your profile uses RetroAchievements, they rest. Triforge has many of the same
  goals itself, so you sometimes see two cards.
- Eleven achievements of the bonus set are missing. They need glitches of the original game or could not be rebuilt reliably.
- The GBA inventory shows the buttons you use in Triforge (Y and A), not those of the GBA (A and R).
- The palace is not available in Parallel Worlds and Parallel Remodel, because their pyramid is different.
- Not included: Four Swords, and the changed room in the Ice Palace.

## Reporting a problem

Please open an [issue](../../issues) and include your Triforge version, your operating system, your GBA version, and what happened and where.
Do **not** attach a ROM, anything from the `roms` folder, or a save state.

## Credits

- [Lejiww](https://github.com/Lejiww) for [Triforge](https://github.com/Lejiww/Triforge) and its modding API
- The authors of the [GBA set on RetroAchievements](https://retroachievements.org/game/580), whose titles and texts the achievements use. This mod
  is not made or approved by RetroAchievements.
- [Claude](https://claude.com), the AI by Anthropic that this mod was made with

## Legal

**This mod is made by a fan, for free, and has no connection to Nintendo.** It is not made, approved, sponsored or supported by Nintendo.
*The Legend of Zelda*, *A Link to the Past*, *Four Swords*, their characters and the Game Boy Advance are trademarks and works of Nintendo.
They are named here only to explain what the mod is for.

**Nothing from the original game is distributed here.** No ROM, no graphics, no music, no sounds, no maps, no texts, no saves, and no file
taken out of the game, neither in the code nor in the downloads.

**You need your own copy of the game.** The mod reads the ROM you give it and unpacks what it needs on your device, for you alone. Do not
share that data, and do not ask for a ROM. Requests, links and files are deleted.

If you hold rights to something and think it should not be here, please open an [issue](../../issues).

The mod's own code is released under the [MIT License](LICENSE). `Shaders/Triforge.fxh` comes from Triforge (MIT, Lejiww).
