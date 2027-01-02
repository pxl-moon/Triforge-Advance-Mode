# Changelog

What changed in each version of Advance Mode, newest first.

## 0.11.5

Two fixes for the Japanese SNES game. This is still an early test version.

**Fixed**

- **The Japanese game starts again:** With the Japanese SNES game, the intro got stuck while the mod was on.
- **Japanese title screen:** The Japanese game now keeps its own title screen. The title screen options are off and grayed out there.

So far only checked in separate test runs, with Triforge 1.13.0 and 1.15.2. With the Japanese game, only the start has been checked: the
intro, the title screen, the file select, the starting places and the menu page.

## 0.11.4

The GBA's file select gets its options page and its progress symbols, plus three fixes. This is still an early test version.

**New**

- **Options in the GBA file select:** Pressing Right on a file now opens the page for text speed (slow, normal, fast) and brightness (dark,
  normal, bright), as on the GBA, with the graphics and sounds from your ROM. Every file keeps its own settings, and you see the brightness
  right away. Files you don't change keep following the mod menu, where GBA colors "Off" is the same as "dark".
- **Progress in the file select:** As on the GBA, every file now shows the pyramid and the number of deaths once Ganon is beaten. During the
  lumberjack's riddles you see the question mark, and once all riddles are solved, the Hurricane Spin symbol takes its place. The number now
  uses the GBA's own digits.

**Fixed**

- **Broken title screen:** After "Save and Quit" and after the intro story, the GBA title screen was scrambled. It now shows correctly there
  too.
- **File frame:** The bottom edge, the right edge and the corner diamonds were missing.
- **Red flash:** When you opened a file, the SNES file select showed up with garbled letters for a single frame.

**Changed**

- **Triforge's options** are now on Select in the GBA file select.

The GBA file select is on in "GBA Mode" and has its own switch in the mod menu.

So far only checked in separate test runs, with Triforge 1.13.0, 1.14.0 and 1.15.2 and with the European, US and Japanese ROMs.

## 0.11.3

A small fix for 0.11.2. This is still an early test version.

**Fixed**

- **The super bomb:** With its switch on, it only pulsed and grew while it was below Link outdoors. Above or beside him, and indoors, it
  stayed the same size. Now it pulses everywhere and swells to twice its size in its last second.

So far only checked in separate test runs, with Triforge 1.13.0, 1.14.0 and 1.15.2.

## 0.11.2

A small fix. This is still an early test version.

**Fixed**

- **The X button in the GBA inventory:** With Triforge's option "Items on L and R" on, X could not be assigned while it was still empty; the
  item went to Y instead. Now it works.

So far only checked in separate test runs, with Triforge 1.13.0, 1.14.0 and 1.15.2.

## 0.11.1

A small fix, not released on its own.

**Fixed**

- **Link's own colors with "GBA colors":** Triforge lets you pick colors for Link's clothes and hair, and since 1.15 also for his swords and
  shields. With "GBA colors" on, they had no effect. Now they show.

## 0.11.0

A big update, not released on its own. Needs Triforge 1.13.0 or newer. This is still an early test version.

0.11 adds the many small differences between the SNES and GBA versions. Each has its own switch. "GBA Mode" turns almost all of them on;
"Only New Content" turns on only bug fixes and improvements.

**New**

- **Tidier menu:** nine pages instead of one long list, with sub-pages for items, rooms and areas, enemies and visual details.
- **Choose your HUD:** Original or GBA, plus Broadcast when the upcoming Broadcast Mode is installed. Only one is ever shown.
- **Items:** The hammer smashes bushes and small rocks. Arrows and the golden sword break pots; while Link carries the golden sword, magic
  powder, fire and the red boomerang do too. The red boomerang cuts signs, grass and bushes. The fire rod and the lamp burn grass and
  bushes, and the lamp hurts enemies. The spin attack also cuts the grass under Link. The bow comes with ten arrows, magic items refill your
  magic when found, and flute flights can be canceled. Weapon damage can follow the GBA's table.
- **Rooms and areas:** rebuilt block puzzle in the Ice Palace, Ganon's Tower (Moldorm's ledge, the room with the pots), the Swamp Palace
  alcove, crystal switches and cave at Turtle Rock, secret room with a brown floor. Outdoors: hopping over graves, the broken bridge by the
  pyramid, ledges beside treetops, standing closer behind statues and hedges, the stairs to Ganon's Tower, the witch's hut, the village hen,
  King Zora, fewer red rupees from trees.
- **Enemies and bosses:** The golden sword works on Mothula. Both torches go out in Ganon's fight. Geldmen, Goriyas, crows and the Eastern
  Palace skeletons behave as on the GBA. Trees only spit after Link talks to them. Items rest while a boss dies.
- **Visuals:** light cone in all dark rooms, Agahnim's lightning darkens the room, his barrier doesn't flicker, Eastern Palace symbol by
  region, the super bomb pulses and grows, the world map no longer tilts at the edge, GBA clouds on the Dark World map, spears in the intro,
  no dust after blowing up a wall, no ripples around bombs in shallow water, the color of Octorok stone splinters. "GBA colors" now include
  the reddish stones on cave slopes and the hedge edge along the tree wall in the maze at the Palace of Darkness. The Ether medallion's
  white flash is off everywhere and can be turned on.
- **Floor names as on the GBA:** The sign in the top right names the floor in the GBA's letters and spelling, in every language: GF, 1F, B1F
  with the European ROM, 1F, 2F, B1F with the American and Japanese ones.
- **Chris Houlihan Room Fix:** The GBA removed Chris Houlihan's message from the secret room full of rupees. The fix puts it back. On in
  both presets.
- **Music and sound:** overworld music at the library, south of Kakariko and at the smithy. The fairy song keeps playing. Sounds for portals
  under rocks, items from trees, holes and swamp steps.
- **Saving and starting:** the GBA's file select with its music, a save menu with a third option, starting places, continuing with the
  hearts you saved with, text speed.
- **27 achievements of its own:** They appear in Triforge's own list, no account needed. Test options unlock nothing.
- **More languages:** The menu, options, quest book and all 108 achievements are available in English, German, Spanish, Russian and
  Simplified Chinese. The mod follows the language chosen in the launcher. If that is English, it follows the game's language when that is
  German or Spanish.
- **Triforge 1.15.2:** tested, along with 1.13.0 and 1.14.0.

**Fixed**

- **German Floor Fix:** With the German SNES ROM, Triforge shows wrong floor names, such as SK instead of 1S. The floor sign and the dungeon
  map are right now. The fix only acts as long as Triforge has the error.
- **Turning the GBA HUD off:** Other switches, such as the GBA inventory, no longer flip along with it.
- **Several profiles:** A profile with its own HUD layout keeps it, even if another profile uses the GBA HUD.
- **Together with the upcoming Broadcast Mode:** While the Broadcast HUD is shown, the GBA HUD rests completely, with no double icon and no
  "½". If it is set to appear only in the future, the GBA HUD returns in Link's time. When another mod moves the item box, the GBA icon
  moves with it.

## 0.10.6

A small update to 0.10.5. This is still an early test version.

**New**

- **Maple and Broadcast Mode share switches:** The switch "Maple in the witch's hut" now also applies in the upcoming Broadcast Mode. Below
  it is a new one, "Maple in the BS magic shop", which puts Maple in the future's magic shop too. This requires Broadcast Mode to be
  installed; otherwise the line is gray. Without Broadcast Mode, nothing changes in the game.

So far only checked in separate test runs, with Triforge 1.13.0 and 1.14.0 and with the European, USA and Japanese ROMs.

Not checked yet: the BS magic shop itself with this version.

## 0.10.5

A small update to 0.10.4. This is still an early test version.

**New**

- **Witch's chin fix:** The two white dots below the witch's face are now brown, as her chin. In the SNES and GBA games they are white. The
  switch is under "Colors and graphics". It is on in "Only New Content" and off in GBA Mode. With the upcoming Broadcast Mode installed, it
  applies to both mods, whichever menu you change it in.

So far only checked in separate test runs, with Triforge 1.13.0 and the European ROM.

## 0.10.4

A small update to 0.10.3, no new switches. This is still an early test version.

**Fixed**

- **Camera in boss fights:** With the picture format "Original 240x160", the picture now stands still during a boss fight, as on the GBA.
  Once the boss music starts, it slowly moves into place, and it follows Link again when the fight is over. With Moldorm in the Tower of
  Hera and with Trinexx it keeps following him, which is also how the GBA does it. This includes the bosses in the Palace of the Four Sword.
  With the other picture sizes, nothing changes.

So far only checked in separate test runs, with Triforge 1.13.0 and, for the boss camera, 1.14.0.

Not checked yet: loading a save state in the middle of a boss fight, and the camera in the second fight against Agahnim in Ganon's Tower.

## 0.10.3

A small update to 0.10.2. This is still an early test version.

**Fixed**

- **Pond fairies:** In GBA Mode, the fairy at the wishing well, at the Pond of Happiness and in the pyramid now appears 10 pixels lower,
  exactly as on the GBA. The hearts at the top no longer cover her. It has its own switch under "Colors and graphics"; "Only New Content"
  keeps the SNES height.

So far only checked in separate test runs, with Triforge 1.13.0.

## 0.10.2

A small update to 0.10.1. This is still an early test version.

**Changed**

- **Pond of Happiness:** The bomb or arrow that rises from Link after an upgrade is now part of "Only New Content" too, and on by default.
  If you already use "Only New Content", the update turns it on for you. With "Custom" it comes on as well, unless you had set that switch
  yourself.

**Fixed**

- **Help text for the presets:** It was too long and cut off at the bottom. Now all of it can be read.

Checked in separate test runs with Triforge 1.13.0. This version has not been tried in normal play yet.

Not checked yet: this version with Triforge 1.14.0 (0.10.1 ran there), and the arrow with "Only New Content".

## 0.10.1

Fixes for 0.10.0, no new switches. This is still an early test version.

**Fixed**

- **Picture format "Original 240x160":** The picture now sits at the same height as on the GBA. In fairy caves and many houses it used to be
  16 lines too low, outdoors 8 to 16. It also no longer pauses for a moment when you move on to the next room or area.
- **Wishing well:** With this picture format, the hearts no longer cover the floating item.
- **Text box:** In this picture format it now appears in the same place as on the GBA in fairy caves and shops, too.
- **Fixed staff:** The staff no longer cuts into Ganon's hand, it passes completely behind it.

During boss fights, the GBA picture stops following Link; here it still follows him. Not compared with a GBA recording yet: a few houses
with a picture height of their own, the whirlpools, and the special areas.

Checked in separate test runs with Triforge 1.13.0 and 1.14.0. This version has not been tried in normal play yet.

## 0.10.0

Every new part has its own switch. This is still an early test version.

**New content, on in both presets**

- **Sparkling rocks:** When you walk into a new area, a small rock sometimes sparkles, in the Dark World a skull. Every sword strike makes
  rupees pop out, and after eleven hits lit bombs. Where and how often follows the same rule as on the GBA.

**As on the GBA, on in GBA Mode**

- **Wishing well:** The item shown by the fairy floats up and down.
- **Pond of Happiness:** When you may carry more bombs or arrows, a bomb or an arrow rises from Link afterwards.
- **Ganon's arm:** When Ganon holds his trident, his hand and forearm are drawn as on the GBA.

**Extra, not from the GBA**

- **Fixed staff:** On the GBA, Ganon's staff already disappears behind his shoulder in this pose. With this switch it passes in front of it,
  down to his fist. It only works together with Ganon's arm, and it is off in GBA Mode, so that it stays like the original there.

Known: with the GBA screen size of 240 x 160, the hearts partly cover the floating item at the wishing well.

Checked in separate test runs with Triforge 1.13.0, and briefly with 1.14.0. Nothing new in this version has been tried in normal play yet.

## 0.9.9

Everything new since 0.5.48, and every part has its own switch. This is still an early test version. It includes 0.6.0 to 0.9.8, which were
not released on their own.

**New content, on in both presets**

- **Shield shop** beside the pyramid: small shield 50, Red Shield 500 rupees. If a Like Like has eaten your Mirror Shield, you get it back
  there for 100.
- **Four Like Likes** to the left of the pyramid.
- **New shop in the Village of Outcasts:** bee 8, fairy 77, golden bee 88 rupees. The golden one is only for sale after you have shown the
  owner one yourself.
- **Ninth flute landing place** above Turtle Rock, once Turtle Rock in the Dark World is open.
- **Keep the shovel:** it stays when Link gets the flute.
- **Digging in all four directions,** with finds as on the GBA (heart, small magic jar, rupee) and three one-time treasures. Grass at the
  edge of trees can be dug up too.
- **62 achievements** of the GBA version on RetroAchievements, in Triforge's own achievement list, with the same titles and texts. The
  conditions are rebuilt. This is not an official set, and there are no RetroAchievements points.

**As on the GBA, on in GBA Mode**

- **GBA inventory:** green brackets, all four bottles, shovel and flute in separate places, the four swords in the palace. Pictures and
  words come from your ROM.
- **Digging as fast as on the GBA.**

**Optional, off by default**

- **Bonus set** with 19 hard achievements.
- **Green GBA brackets in the SNES inventory** instead of the circle.

**Fixed**

- Title screen: with the GBA music, the second piece plays too. After "Return to title screen", the wrong music no longer plays.
- The text box sits in the middle in widescreen and in the tall picture. It has its own switch.
- Hurricane Spin against the four Links: when they parry, Link bounces back. In the middle of their strike he keeps spinning.

Checked in separate test runs with Triforge 1.13.0, and briefly with 1.14.0. The achievements and the change to the Hurricane Spin have not
been tried in normal play yet.

## 0.5.48

The fixes from 0.5.44 have now been checked in the game with Triforge 1.13.0, and they work. This is still an early test version. It includes
0.5.45 to 0.5.47, which were not released on their own.

**New**

- Hurricane Spin: Link slides along slanted walls as on the GBA instead of getting stuck.
- Triforge 1.13 can give the item on X its own button. The mod now knows it, both for the item's name in the inventory and for the mirror in
  the palace.
- The four Links take their randomness from the game instead of from Windows, like everything else.
- Help text for "Access to the palace": the German text now says "opening" instead of "hole".

**Checked and working**

- Blind: his heads stay in the room.
- Hurricane Spin after being knocked back
- Falling into holes
- Start and X while the flute's bird is around
- Bees, also with Mothula: at most two sounds at once
- Dropped shields, all three
- The Helmasaur King's eye
- The whole ending with all titles and the statistics
- The quest book in German and English
- A fresh start with nothing but the ROM: Europe, USA and Japan

## 0.5.44

First public release. It fixes what came up while playing through 0.5.32.

When this version came out, its fixes had not been tested in the game yet. That was done for 0.5.48.

**Important**

- The game no longer freezes when you press Start while the flute's bird is still on screen.
- Palace, Blind: his heads no longer fly out of the room. Before, he could not be beaten once that happened.
- Hurricane Spin: after being knocked back, Link no longer keeps spinning out of control.

**Palace**

- After falling into a hole, Link no longer slips out through the door by himself.
- Helmasaur King: the eye now disappears together with the boss.
- Like Like: a dropped shield shows the right picture.

**Ending**

- Trinexx has his shell back, and Kholdstare his block of ice.
- Titles and numbers sit in the right place.

**Sound effects**

- GBA sound effects of the same kind now replace each other instead of piling up loudly, for example with bees and Mothula.
- With a US ROM, the roughly 35 sound effects that were mixed up are now the right ones.

**Texts**

- Quest book: two German phrases improved.

## 0.5.32

Test version, not released publicly. It already had everything the mod contains:

- **Palace of the Four Sword** with its enemies, puzzles, four bosses, the four swords and the fight against the four Links
- **The lumberjack's ten riddles**, with the Hurricane Spin as the reward
- **The Dark World ending** from the GBA version
- **Small additions**: diving, signs you can cut down, Maple in the witch's hut, and a flute bird with three wing frames
- **Quest book**: the riddles and the palace as two side quests, with your progress and the next step (an extra of this mod, not from the GBA)
- **Title screen, texts, names, colors, icons, HUD, screen size, sound effects, music and Link's voice** from the GBA, each with its own switch
- **Presets** that set all switches at once: Only New Content, GBA Mode and Custom
- The mod's name and version in the corner of the title screen, which you can turn off
- The mod's menu in English and German

The [README](README.md#known-bugs) lists the known problems.
