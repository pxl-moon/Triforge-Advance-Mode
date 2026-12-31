<h1 align="center">Advance Mode</h1>

<p align="center">
  <b>The new content of the Game Boy Advance version of A Link to the Past in Triforge,<br>and its look, sound and texts if you like. Loaded from your own GBA ROM.</b>
</p>

<p align="center">
  <b>English</b> · <a href="README.de.md">Deutsch</a>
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

This is an **early version**. Please back up your save before you use it. The [changelog](CHANGELOG.md) lists what is new in each version.

## What you get

| | |
|---|---|
| **Palace of the Four Sword** | The bonus dungeon inside the Pyramid of Power: 13 rooms with their enemies and puzzles, four tougher bosses, the four swords, and the final fight against the four Links. Inside, the inventory shows which of the four swords you have. |
| **The lumberjack's riddles** | Ten riddles. Catch each answer with your net and bring it back. Your reward is the Hurricane Spin, a spin attack you can steer. |
| **The Dark World ending** | Beat the four Links to see it: nine places, nine bosses, and a list of how often you used each item. |
| **Diving** | Press the sword button while swimming to duck under water for a moment. |
| **Quest book** | The riddles and the palace as two side quests in Triforge's quest book, with your progress and the next step. This is an extra of this mod, the GBA version has nothing like it. |
| **Sound** | Link's voice, the GBA sound effects and the GBA music. |
| **Graphics** | The GBA's colors, icons, numbers, HUD layout, dungeon names and screen size. |
| **Title screen** | The golden subtitle with the GBA's copyright line, the blue sword, the red lettering with its background, and the blinking "Press Start" line. |
| **Texts** | The GBA's texts for the whole game, in English, French, German, Spanish or Italian. |
| **Names** | Some people, places and items have other names on the GBA: the wise men are sages, and the Hook Shot is the Hookshot. |
| **Extras** | Maple in the witch's hut, signs you can cut down with the Master Sword, and a flute bird that flaps its wings in three frames instead of two. |

**Pick what you like.** At the top of the mod's menu, a preset sets all switches at once:

- **Only New Content** (default): the palace, the lumberjack's riddles, the quest book, diving, Maple, the bird, cutting signs, and the
  golden subtitle on the title screen, with the mod's name and version in the corner. Everything else stays as in the Super Nintendo game.
- **GBA Mode**: also the title screen, texts, names, colors, graphics, HUD, screen size and sound of the GBA.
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
| | Cutting signs, Maple in the witch's hut, bird with three frames, side quests in the quest book | On | On |
| **Sound** | Link's voice, GBA sound effects, GBA music (everywhere, or only in the palace) | Off | On |
| **Colors and graphics** | GBA colors, GBA icons, Dark World dungeon colors, Link's bare hands | Off | On |
| | Outside the palace: light gray flash on hit enemies, sparks that keep their color | Off | On |
| **Title screen** | Golden subtitle with the GBA's copyright line, the mod's name and version in the lower left corner | On | On |
| | GBA sword, "Press Start" line, red lettering and background | Off | On |
| **Texts** | GBA texts: new content only, or the whole game | New content only | Whole game |
| | Changed names, whichever texts you use: in conversations and on signs in English and German, in the inventory in every language of your ROM | Off | On |
| **HUD** | GBA HUD, GBA numbers, dungeon names (**Nameplates**) | Off | On |
| | Word above the hearts | On | Off |
| **Screen** | GBA screen size: 240 x 160, or a larger 336 x 224 | Off | 240 x 160 |
| | Filling the black space beside narrow rooms in widescreen | Off | Off |

The GBA music needs about 150 MB. The mod makes it from your ROM in the background the first time you turn it on, or choose GBA Mode, so you
can keep playing.

## What comes from your ROM, and what is rebuilt?

| Read from your ROM | Rebuilt in C#, modeled on the original |
|---|---|
| Rooms, walls, colors and enemy placement | How the bosses, the four Links and the new enemies move and fight |
| Graphics of the characters, swords, menus, icons and title screen | The palace puzzles, the riddle quest and the Hurricane Spin |
| Texts and dungeon names | The sequence of the ending |
| Sound effects, voice and music | The visible current in HD water, which does not exist on the GBA |

The changed names in the inventory come from your ROM. For conversations and signs, the mod's code contains a short word list, such as
"wise men" and "sages". It contains no dialogue from the game.

## Compatibility

- Needs **Triforge 1.13.0 or newer**. Older versions cannot load the mod (it needs modding API 14.42).
- Only tested on **Windows**: during development mostly with Triforge 1.11.0, this version with 1.13.0.
- **Multiplayer** is untested.
- Not tested yet on Linux, macOS and Android. If you try it there, please tell us how it goes in the [issues](../../issues).
- Mostly tested with the European ROM. The US and Japanese ROMs have only been tested in parts.

## Known bugs

These bugs are in the current version, 0.5.32:

- **The game can freeze** if you press Start while the flute's bird is still on screen. Wait until it is gone, or turn off **Bird flaps in three
  frames** in the mod's menu under **New abilities**.
- Hurricane Spin: after a hit that knocks Link back, for example from a boss, you can no longer steer it.
- Helmasaur King: Link sometimes turns around when he strikes the mask.
- Helmasaur King: the eye disappears shortly before the boss does.
- Like Like: a dropped shield shows the wrong picture.
- New ending: the titles and the numbers in the list at the end sit too low.
- New ending: Trinexx is missing his shell, and Kholdstare his block of ice.
- GBA sound effects: many of the same sound at once, such as bees, pile up loudly.
- GBA sound effects with the US ROM: some of them are the wrong sound.
- If the item on X has its own button in Triforge 1.13, the mod does not know that button yet. This affects the item's name in the inventory
  and the mirror in the palace.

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
- The Like Likes in the palace can take your shield, but the GBA's shops where you can buy a new one are not included.
- The palace is not available in Parallel Worlds and Parallel Remodel, because their pyramid is different.
- Not included: Four Swords, the ninth flute destination, and the changed room in the Ice Palace.

## Reporting a problem

Please open an [issue](../../issues) and include your Triforge version, your operating system, your GBA version, and what happened and where.
Do **not** attach a ROM, anything from the `roms` folder, or a save state.

## Credits

- [Lejiww](https://github.com/Lejiww) for [Triforge](https://github.com/Lejiww/Triforge) and its modding API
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
