<h1 align="center">Advance Mode</h1>

<p align="center">
  <b>Die neuen Inhalte der Game-Boy-Advance-Fassung von A Link to the Past in Triforge,<br>auf Wunsch auch ihr Aussehen, ihr Klang und ihre Texte. Geladen aus deiner eigenen GBA-ROM.</b>
</p>

<p align="center">
  <a href="README.md">English</a> · <b>Deutsch</b>
</p>

---

> [!CAUTION]
> ## Von einem Fan gemacht. Hat nichts mit Nintendo zu tun. Keine geschützten Inhalte.
> **Diese Mod macht ein Fan, kostenlos.** Sie ist nicht von Nintendo gemacht, genehmigt, bezahlt oder unterstützt und steht in keiner
> Verbindung zu Nintendo.
>
> **Hier findest du keine einzige Datei aus dem Spiel**: keine ROM, keine Grafik, keine Musik, keine Töne, keine Karten, keine Texte, weder
> in diesem Repository noch in den Downloads. **Du brauchst deine eigene GBA-ROM.** Die Mod entpackt alles, was sie braucht, aus dieser ROM
> auf deinem eigenen Gerät und schickt nichts irgendwohin. Ohne ROM fügt sie dem Spiel nichts hinzu.
>
> **Frag hier nie nach einer ROM und lade nie eine hoch**, auch keinen Link dazu: Solche Beiträge werden gelöscht. Siehe
> [Rechtliches](#rechtliches).

Advance Mode ist eine Mod für [Triforge](https://github.com/Lejiww/Triforge), die von Fans gemachte PC-Fassung von A Link to the Past.

Als das Spiel 2002 auf den Game Boy Advance kam, war manches dabei, was es auf dem Super Nintendo nie gab: der Palast der vier Schwerter, die
Rätsel des Holzfällers, eine neue Drehattacke, ein zweiter Abspann, das Tauchen und mehr. Dazu bekam es ein neues Titelbild, hellere Farben,
andere Töne, Links Stimme und überarbeitete Texte.

Advance Mode fügt die neuen Inhalte in dein Spiel in Triforge ein. Wählst du im Menü der Mod den **GBA Mode**, sieht auch der Rest des Spiels
aus wie auf dem GBA, klingt so und hat dessen Texte. Grafik, Töne, Karten und Texte dafür kommen aus deiner eigenen GBA-ROM.

Das ist eine **frühe Fassung**. Bitte sichere deinen Spielstand, bevor du sie benutzt. Was in jeder Version neu ist, steht bei den
[Änderungen](CHANGELOG.de.md).

## Was steckt drin?

| | |
|---|---|
| **Palast der vier Schwerter** | Der Bonus-Dungeon in der Pyramide der Macht: 13 Räume mit Gegnern und Rätseln, vier stärkere Bosse, die vier Schwerter und zum Schluss der Kampf gegen die vier Links. Im Palast zeigt das Inventar, welche der vier Schwerter du hast. |
| **Die Rätsel des Holzfällers** | Zehn Rätsel. Fang jede Lösung mit deinem Netz und bring sie ihm. Der Lohn ist die Wirbelattacke, eine Drehattacke, die du steuern kannst. |
| **Der Abspann der Schattenwelt** | Den siehst du, wenn du die vier Links besiegst: neun Orte, neun Bosse und eine Liste, wie oft du jeden Gegenstand benutzt hast. |
| **Tauchen** | Drück beim Schwimmen die Schwerttaste, dann taucht Link kurz unter. |
| **Quest-Buch** | Die Rätsel und der Palast als zwei Nebenquests in Triforges Quest-Buch, mit deinem Stand und dem nächsten Schritt. Das ist eine Zugabe dieser Mod, auf dem GBA gibt es so etwas nicht. |
| **Klang** | Links Stimme, die Geräusche und die Musik des GBA. |
| **Grafik** | Farben, Symbole, Zahlen, Anordnung der Anzeige, Dungeon-Namen und Bildgröße des GBA. |
| **Titelbild** | Der goldene Schriftzug mit der Jahreszeile des GBA, das blaue Schwert, die rote Schrift mit ihrem Hintergrund und die blinkende Zeile „Drücke Start“. |
| **Texte** | Die Texte des GBA für das ganze Spiel, auf Deutsch, Englisch, Französisch, Spanisch oder Italienisch. |
| **Namen** | Einige Personen, Orte und Gegenstände heißen auf dem GBA anders: Der Zauberer ist der Magier, die Pegasus-Schuhe sind die Pegasus-Stiefel. |
| **Extras** | Maple in der Hexenhütte, Schilder, die du mit dem Master-Schwert zerschlagen kannst, und ein Flötenvogel, der mit drei statt zwei Bildern flattert. |

**Such dir aus, was du willst.** Ganz oben im Menü der Mod stellt eine Voreinstellung alle Schalter auf einmal:

- **Only New Content** (ab Werk): der Palast, die Rätsel des Holzfällers, das Quest-Buch, Tauchen, Maple, der Vogel, Schilder zerschlagen und
  der goldene Schriftzug im Titelbild, mit Name und Version der Mod in der Ecke. Alles andere bleibt wie im Super-Nintendo-Spiel.
- **GBA Mode**: dazu Titelbild, Texte, Namen, Farben, Grafik, Anzeige, Bildgröße und Klang des GBA.
- **Custom**: deine eigene Mischung. Das Menü wechselt von selbst dorthin, sobald du einen Schalter änderst.

Die Voreinstellungen ändern nur die Schalter dieser Mod. Triforges eigene HD-Effekte bleiben, wie du sie eingestellt hast. Willst du es ganz
wie auf dem GBA, schalte auch sie aus.

## Welche Fassung des Spiels brauche ich?

Du brauchst **A Link to the Past & Four Swords** für den Game Boy Advance. Jede dieser drei Fassungen geht:

| Fassung | Sprachen | Prüfsumme (SHA-1) |
|---|---|---|
| Europa | Englisch, Französisch, Deutsch, Spanisch, Italienisch | `3BB7F97ADA7D60D8D334B271084EFFD1DB853B32` |
| USA | Englisch | `A272055ABBBF6C26B0CD54C87395D01699589161` |
| Japan | Japanisch | `FB3803F6A806154DC93541D17A6D53203CB339EE` |

Die Mod erkennt deine Fassung selbst. Die ROM muss das Original sein: Gepatchte, übersetzte oder gekürzte ROMs werden abgelehnt, und die Mod
zeigt dann die Prüfsumme deiner Datei neben den drei passenden. Die Datei muss auf `.gba` enden und darf nicht in einer ZIP-Datei liegen.

So prüfst du deine Datei unter Windows selbst, in der PowerShell:

```powershell
Get-FileHash -Algorithm SHA1 "C:\Pfad\zu\deiner\rom.gba"
```

Unter Linux geht es mit `sha1sum rom.gba`, unter macOS mit `shasum rom.gba`.

Wie bei jeder Mod für Triforge brauchst du außerdem Triforge selbst, eingerichtet mit deiner eigenen Super-Nintendo-ROM.

## Einrichten

1. Lade `GbaContents-<Version>.tfmod` bei den [Releases](../../releases) herunter. (`GbaContents` ist der interne Name der Mod.)
2. Öffne im Launcher von Triforge **My mods**, drück **+ Add a .tfmod** und wähle die Datei. Der Launcher sagt, dass die Mod nicht aus seinem
   Katalog kommt, und fragt nach.
3. Drück **Install…** und hake das Profil an, in dem du sie benutzen willst.
4. Starte dieses Profil, öffne die Optionen des Spiels, geh auf den Reiter **MODS** und wähle **Advance Mode**.
5. Drück **GBA-ROM auswählen (.gba)** und such deine Datei aus.

Die Mod entpackt deine ROM einmal, das dauert auf einem normalen PC etwa zwei Sekunden. Nach einem Update der Mod macht sie das von selbst noch
einmal. Die ROM musst du dafür nicht wieder auswählen.

> [!IMPORTANT]
> **Gib den Ordner der Mod nicht weiter, sobald du deine ROM ausgewählt hast.** In seinem Unterordner `roms` liegen eine Kopie deiner ROM und
> alles, was daraus entpackt wurde.

**Mod entfernen:** Wenn du **GBA Mode** oder den Schalter **GBA HUD** benutzt hast, wähl vorher die Voreinstellung **Only New Content**. Dann
bekommst du deine eigene Anordnung der Anzeige zurück. Entfernst du die Mod, während das GBA HUD noch an ist, bleibt die Anordnung des GBA
stehen.

## So kommst du in den Palast

1. Geh in der Schattenwelt zur Pyramide der Macht. In ihrer Mauer ist eine Öffnung, die wie auf dem GBA immer offen steht.
2. Drinnen verlangt ein Türsteher 20 Rubine. Er lässt nur wahre Helden durch: Du musst **Ganon besiegt** und **alle zehn Rätsel gelöst**
   haben.
3. Der Holzfäller bietet dir seine Rätsel an, sobald du das **Schmetterlingsnetz** und das **Master-Schwert** hast.

Auf dem GBA prüfen der Türsteher und der Holzfäller auch deinen Fortschritt in Four Swords. Four Swords gehört nicht zu dieser Mod, deshalb
treten die zehn Rätsel und das Master-Schwert an seine Stelle.

Das **Quest-Buch** zeigt dir, was als Nächstes zu tun ist, ohne die Lösungen der Rätsel zu verraten. Öffne die Optionen des Spiels, geh auf
**MODS** > **Advance Mode** und wähle **Quest-Buch**. Dort kannst du eine Quest auch in der Anzeige und auf der Karte zeigen lassen.

Du willst dich nur umsehen? Im Menü der Mod gibt es die Gruppe **Testhilfen**. Dort lässt der Türsteher auf Wunsch jeden durch, oder du
springst direkt in den Palast.

## Einstellungen

Das Menü der Mod ist deutsch, wenn dein Spiel deutsch ist, sonst englisch. Die Schalter sind so gruppiert wie hier:

| Gruppe | Einstellung | Only New Content (ab Werk) | GBA Mode |
|---|---|---|---|
| **Palast der vier Schwerter** | Zugang zum Palast und seine Gegner | An | An |
| | Bosse: wie sie kämpfen, ihre Farben und Bilder | An | An |
| | Gegner und Bosse blitzen hellgrau, Funken behalten ihre Farbe. Ist das aus, blitzen sie bunt wie auf dem Super Nintendo | Aus | An |
| | Strömung im HD-Wasser (braucht Triforges HD-Wasser) | An | An |
| **Neue Möglichkeiten** | Tauchen mit den Flossen: aus, im Palast, überall | Überall | Überall |
| | Schilder zerschlagen, Maple in der Hexenhütte, Vogel mit drei Flügelbildern, Nebenquests im Quest-Buch | An | An |
| **Klang** | Links Stimme, GBA-Geräusche, GBA-Musik (überall oder nur im Palast) | Aus | An |
| **Farben und Grafik** | GBA-Farben, Symbole vom GBA, Farben der Dungeons in der Schattenwelt, Links Hände hautfarben | Aus | An |
| | Außerhalb des Palasts: getroffene Gegner hellgrau, Funken behalten ihre Farbe | Aus | An |
| **Titelbild** | Goldener Schriftzug mit der Jahreszeile des GBA, Name und Version der Mod unten links | An | An |
| | Schwert vom GBA, „Drücke Start“, rote Schrift und Hintergrund | Aus | An |
| **Texte** | GBA-Texte: nur neue Inhalte oder ganzes Spiel | Nur neue Inhalte | Ganzes Spiel |
| | Geänderte Namen, egal welche Texte du nimmst: in Gesprächen und auf Schildern auf Deutsch und Englisch, im Inventar in jeder Sprache deiner ROM | Aus | An |
| **Anzeige** | GBA HUD, GBA-Zahlen, Dungeon-Namen (**Nameplates**) | Aus | An |
| | Schriftzug über den Herzen | An | Aus |
| **Bild** | Bildgröße GBA: 240 x 160 oder größer mit 336 x 224 | Aus | 240 x 160 |
| | Schwarze Fläche neben schmalen Räumen im Breitbild füllen | Aus | Aus |

Die GBA-Musik braucht etwa 150 MB. Die Mod erzeugt sie im Hintergrund aus deiner ROM, wenn du sie das erste Mal einschaltest oder den GBA Mode
wählst. Du kannst dabei weiterspielen.

## Was kommt aus deiner ROM, was ist nachgebaut?

| Aus deiner ROM gelesen | In C# nach dem Original nachgebaut |
|---|---|
| Räume, Wände, Farben und welcher Gegner wo steht | Wie die Bosse, die vier Links und die neuen Gegner laufen und kämpfen |
| Grafik der Figuren, Schwerter, Menüs, Symbole und des Titelbilds | Die Rätsel im Palast, die Aufgabe des Holzfällers und die Wirbelattacke |
| Texte und Dungeon-Namen | Der Ablauf des Abspanns |
| Geräusche, Stimme und Musik | Die sichtbare Strömung im HD-Wasser, die es auf dem GBA nicht gibt |

Die geänderten Namen im Inventar kommen aus deiner ROM. Für Gespräche und Schilder steht im Code der Mod eine kurze Wortliste, zum Beispiel
„Zauberer“ und „Magier“. Dialoge aus dem Spiel enthält sie nicht.

## Verträglichkeit

- Braucht **Triforge 1.13.0 oder neuer**. Ältere Fassungen können die Mod nicht laden (sie braucht die Mod-Schnittstelle 14.42).
- Nur unter **Windows** getestet: während der Entwicklung meistens mit Triforge 1.11.0, diese Version mit 1.13.0.
- Der **Multiplayer** ist ungetestet.
- Unter Linux, macOS und Android noch nicht getestet. Wenn du sie dort ausprobierst, schreib bitte bei den [Issues](../../issues), wie es
  läuft.
- Meistens mit der Europa-ROM getestet. Die Fassungen USA und Japan sind nur in Teilen getestet.

## Bekannte Fehler

Diese Fehler stecken in der aktuellen Version 0.5.32:

- **Das Spiel kann hängen bleiben**, wenn du Start drückst, solange der Vogel der Flöte noch zu sehen ist. Warte, bis er weg ist, oder schalte
  im Menü der Mod unter **Neue Möglichkeiten** den **Vogel mit drei Flügelbildern** aus.
- Wirbelattacke: Nach einem Treffer, der Link zurückstößt (zum Beispiel bei Bossen), lässt sie sich nicht mehr steuern.
- Helmasaurus-König: Link dreht sich beim Schlag auf die Maske manchmal um.
- Helmasaurus-König: Das Auge verschwindet kurz vor dem Boss.
- Raubschleim: Ein fallen gelassener Schild hat das falsche Bild.
- Neuer Abspann: Die Überschriften und die Zahlen der Liste am Ende sitzen zu tief.
- Neuer Abspann: Trinexx fehlt der Panzer, dem Froststarrer der Eisblock.
- GBA-Geräusche: Viele gleiche Töne auf einmal, zum Beispiel bei Bienen, liegen laut übereinander.
- GBA-Geräusche mit der USA-ROM: Einige klingen falsch.
- Liegt der Gegenstand von X in Triforge 1.13 auf einer eigenen Taste, kennt die Mod diese Taste noch nicht. Das betrifft den Namen im
  Inventar und den Spiegel im Palast.

## Bekannte Lücken

- Enthält deine GBA-ROM die Sprache deines Spiels nicht, sprechen die neuen Figuren Englisch, und alle anderen Texte bleiben wie in deinem
  Spiel.
- Bei der Japan-ROM kann die Mod die Texte noch nicht lesen. Die neuen Figuren sagen dann kurze Sätze, die für die Mod geschrieben sind, und
  alle anderen Texte bleiben wie in deinem Spiel.
- Das Titelbild bewegt sich weiter wie auf dem Super Nintendo. Nur Schrift, Schwert und Hintergrund ändern sich.
- Wenn du im Palast von einem Raum in den nächsten gehst, wird das Bild kurz schwarz, statt weiterzuschieben.
- Die Liste im Abspann zählt nur, was du nach dem Einrichten der Mod machst.
- Dauergeräusche wie Regen und Wasserfälle bleiben wie auf dem Super Nintendo.
- Mit den GBA-Farben wird der Nebel im Skelettwald und im Verlorenen Wald nur heller, wenn Triforges Option **Open world** aus ist.
- Blitze in Bosskämpfen und das Ether-Medaillon flackern wie auf dem Super Nintendo.
- Die Raubschleime im Palast können dir den Schild wegnehmen. Die Läden des GBA, in denen man einen neuen kaufen kann, sind nicht dabei.
- In Parallel Worlds und Parallel Remodel gibt es den Palast nicht, weil die Pyramide dort eine andere ist.
- Nicht dabei: Four Swords, das neunte Flötenziel und der geänderte Raum im Eispalast.

## Einen Fehler melden

Bitte schreib ein [Issue](../../issues) und nenne deine Triforge-Version, dein Betriebssystem, deine GBA-Fassung und was wo passiert ist. Häng
**keine** ROM an, nichts aus dem Ordner `roms` und keinen Zwischenstand.

## Danke

- [Lejiww](https://github.com/Lejiww) für [Triforge](https://github.com/Lejiww/Triforge) und seine Mod-Schnittstelle
- [Claude](https://claude.com), die KI von Anthropic, mit der diese Mod gemacht ist

## Rechtliches

**Diese Mod macht ein Fan, kostenlos, ohne jede Verbindung zu Nintendo.** Sie ist nicht von Nintendo gemacht, genehmigt, bezahlt oder
unterstützt. *The Legend of Zelda*, *A Link to the Past*, *Four Swords*, ihre Figuren und der Game Boy Advance sind Marken und Werke von
Nintendo. Sie werden hier nur genannt, um zu erklären, wofür die Mod ist.

**Hier wird nichts aus dem Originalspiel verteilt.** Keine ROM, keine Grafik, keine Musik, keine Töne, keine Karten, keine Texte, keine
Spielstände und keine Datei, die aus dem Spiel entnommen ist, weder im Code noch in den Downloads.

**Du brauchst dein eigenes Spiel.** Die Mod liest die ROM, die du ihr gibst, und entpackt auf deinem Gerät, was sie braucht, nur für dich.
Gib diese Daten nicht weiter und frag nicht nach einer ROM. Anfragen, Links und Dateien werden gelöscht.

Hast du Rechte an etwas und findest, dass es hier nicht stehen sollte? Dann schreib bitte ein [Issue](../../issues).

Der eigene Code der Mod steht unter der [MIT-Lizenz](LICENSE). `Shaders/Triforge.fxh` stammt aus Triforge (MIT, Lejiww).
