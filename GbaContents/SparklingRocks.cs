using System.Reflection;
using Triforge.Api;

namespace GbaContents;

/// <summary>
/// Die funkelnden Steine, die es nur auf dem GBA gibt: Figur F4 (Europa 112684, USA 111674, Japan 112620) und ihr Wuerfel (11296C, 11195C, 112908), in allen drei
/// Fassungen dieselben Befehle. Geht Link draussen von Bild zu Bild, funkelt mit halber Wahrscheinlichkeit einer der kleinen hellen Steine, in der Schattenwelt ein
/// Schaedel. Jeder Schlag mit dem Schwert holt etwas heraus: neun gruene Rubine, einen blauen, einen roten, danach brennende Bomben. Gut vier Sekunden nach dem
/// ersten Treffer ist Schluss. Die Bilder hat auch das SNES-Spiel geladen: der Stein ist der hochgehobene, das Funkeln die kleine Truemmerart 5.
/// </summary>
internal sealed class SparklingRocks(GbaContentsMod mod, ModContext ctx)
{
    private const int Outside = 9, Special = 11, Menu = 14;
    private const int Rock = 0x20F, RockPicture = 0x44, RockColors = 6, GlintColors = 2;
    private const int Green = 0xD9, Blue = 0xDA, Red = 0xDB, Bomb = 0x4A;
    private const int Pause = 16, Steady = 7, Lasts = 255, Glows = 31;
    private const int Knock = 8;                                                     // Ton 1C der ROM ist 08 im ersten Kanal des SNES-Spiels

    // die Bildwechsel, an deren Ende das Spiel die Figuren des Gebiets aufstellt (CC8A8, gerufen aus 72E24 und 74FD0): nach dem Gang ueber den Rand und
    // nach den ueberblendeten in den Verlorenen Waeldern, nicht beim Verlassen eines Hauses, mit der Floete oder dem Spiegel
    private static readonly int[] s_arrivals = { 0x06, 0x14, 0x18, 0x25 };
    private static readonly int[] s_glints = { 0x83, 0xC7, 0x80, 0xB7 };             // 17465D, das letzte zuerst
    private static readonly MethodInfo s_reach = Inner.Method("Sprite", "Player_SetupActionHitBox", 1), s_meet = Inner.Method("Sprite", "CheckIfHitBoxesOverlap", 1),
        s_values = Inner.Method("Sprite", "SpritePrep_LoadProperties", 1);

    private sealed class Stone { public int X, Y, Place, Area, Floor, Wait, Flash, Ends, Hits; }
    private sealed class Glint { public int X, Y, Left; }

    private readonly List<Glint> _lights = new();
    private readonly PictureStyle _front = new() { InFront = true };
    private Stone _stone;
    private int _module, _step, _area, _rest, _watched = -1;

    /// <summary>Der Schalter im Menue: neuer Inhalt, ab Werk an (<see cref="Presets"/>).</summary>
    public bool On { get => Test && Game.Launch.Get("GBA_STEINE") != "schalter" || ctx.Settings.Get("SparklingRocks", true); set => ctx.Settings.Set("SparklingRocks", value); }
    public static bool Works => s_reach != null && s_meet != null && s_values != null;

    // Testschalter --GBA_STEINE=1: an, und alles steht im Log; "immer": der Stein, der Link am naechsten ist, funkelt von allein; "schalter": nur das Log
    private static readonly bool Test = Game.Launch.Has("GBA_STEINE"), Always = Test && Game.Launch.Get("GBA_STEINE") == "immer";

    public void Forget() { _stone = null; _lights.Clear(); }

    /// <summary>Jedes Bild, nachdem das Spiel Link bewegt hat.</summary>
    public void Frame()
    {
        var m = Game.Memory;
        int module = (int)m.main_module_index, step = (int)m.submodule_index, area = m.overworld_screen_index, was = _module, before = _step, left = _area;
        (_module, _step, _area) = (module, step, area);
        if (Game.World.IsIndoors || module is not (Outside or Special or Menu) || !On || !Works) { Forget(); return; }
        // auf Triforges nahtloser Karte gibt es keinen Bildwechsel: dort stehen die Figuren da, sobald Link die Grenze ueberschreitet
        bool walked = (was, before, module, step) == (Outside, 0, Outside, 0) && left != area;
        if (walked || was is Outside or Special && module != Menu && (was, before) != (module, step) && s_arrivals.Contains(before)) Arrive();
        bool runs = module != Menu && step == 0 && m.flag_unk1 == 0;
        if (Always && runs && _stone == null && ++_rest > 60) Nearest();
        if (module != Menu) { foreach (var light in _lights) light.Left--; _lights.RemoveAll(l => l.Left <= 0); }
        if (_stone != null) Live(_stone, runs);
        if (_watched >= 0 && (m.Get_sprite_state(_watched) == 0 || m.Get_sprite_C(_watched) != 1)) { ctx.Log($"STEINE Bombe {_watched} explodiert, Zeit {m.Get_sprite_delay_aux1(_watched)}, Zustand {m.Get_sprite_state(_watched)}"); _watched = -1; }
        if (_watched >= 0 && m.frame_counter % 16 == 0) ctx.Log($"STEINE Bombe {_watched}: Typ {m.Get_sprite_type(_watched):X2} Zeit {m.Get_sprite_delay_aux1(_watched)} Treffer {m.Get_sprite_hit_timer(_watched)} Schutz {m.Get_sprite_delay_aux3(_watched)}");
        Draw();
    }

    // ---------------------------------------------------------------- der Wuerfel (11296C)

    private void Arrive()
    {
        var m = Game.Memory;
        _stone = null;
        if (Game.Random.Next(2) == 0 && !Always) { if (Test) ctx.Log($"STEINE Gebiet {m.overworld_screen_index:X2}: diesmal keiner"); return; }
        // Spalte fuer Spalte zu suchen waere langsam: je Bild von 256 x 256 sieht das Spiel nur in zwei Spalten nach, der erste passende Stein gilt
        int screens = (m.overworld_offset_mask_y & 0x200) != 0 ? 16 : 4, column = m.frame_counter & 7;
        for (int screen = 0; screen < screens; screen++)
            for (int row = 0; row < 16; row++)
                for (int half = 0; half < 16; half += 8)
                {
                    int across = (screen & 1) * 16 + (screen >> 2 & 1) * 32 + column + half, down = (screen >> 1 & 1) * 16 + (screen >> 3) * 32 + row;
                    if (Place(down * 64 + across)) return;
                }
        if (Test) ctx.Log($"STEINE Gebiet {m.overworld_screen_index:X2}, Spalte {column}: kein Stein dort");
    }

    private bool Place(int place)
    {
        var m = Game.Memory;
        if (m.Get_overworld_tileattr(place) != Rock) return false;
        _stone = new Stone { X = At(place).X, Y = At(place).Y, Place = place, Area = m.overworld_screen_index, Floor = m.link_is_on_lower_level };
        if (Test) ctx.Log($"STEINE Gebiet {_stone.Area:X2}, Spalte {m.frame_counter & 7}: Stein bei {_stone.X},{_stone.Y}, Link {m.link_x_coord},{m.link_y_coord}, {(Far(_stone) ? "zu weit weg" : "im Bild")}");
        return true;
    }

    private static (int X, int Y) At(int place) => (((place & 63) + (Game.Memory.overworld_offset_base_x >> 1)) * 16, ((place >> 6) + (Game.Memory.overworld_offset_base_y >> 4)) * 16);

    private void Nearest()
    {
        var m = Game.Memory;
        _rest = 0;
        foreach (int place in Enumerable.Range(0, 4096).Where(i => m.Get_overworld_tileattr(i) == Rock)
            .OrderBy(i => Math.Abs(At(i).X - m.link_x_coord) + Math.Abs(At(i).Y - m.link_y_coord)).Take(1)) Place(place);
    }

    // ---------------------------------------------------------------- der Stein (112684)

    private void Live(Stone s, bool runs)
    {
        var m = Game.Memory;
        if (runs)
        {
            if (s.Wait > 0) s.Wait--;
            if (s.Flash > 0) s.Flash--;
            if (s.Ends > 0) s.Ends--;
        }
        if (s.Area != m.overworld_screen_index || s.Wait <= Steady && Far(s)) { End("nicht mehr im Bild"); return; }
        if (!runs) return;
        if ((m.frame_counter & 3) == 0) _lights.Add(new Glint { X = s.X + Game.Random.Next(16) - 2, Y = s.Y + Game.Random.Next(16) - 2, Left = Glows });
        if (s.Ends == 1) { End($"die Zeit ist um nach {s.Hits} Treffern"); return; }
        if (m.Get_overworld_tileattr(s.Place) != Rock) { End("der Stein ist weg"); return; }
        if (s.Wait == 0 && Struck(s)) Give(s);
    }

    private void End(string why)
    {
        if (Test) ctx.Log($"STEINE zu Ende: {why}");
        (_stone, _rest) = (null, 0);
    }

    // mehr als 64 Punkte ausserhalb des Bildes verschwindet er sofort, wie jede Figur draussen; im Breitbild gehoeren die Seiten zum Bild. Auf der nahtlosen
    // Karte laeuft das Bild ueber den Rand des Gebiets hinaus, im Original nicht: es zaehlt der Ausschnitt des Originals, damit die Chance dieselbe bleibt
    private static bool Far(Stone s)
    {
        var m = Game.Memory;
        int left = m.overworld_offset_base_x * 8, top = m.overworld_offset_base_y, size = (m.overworld_offset_mask_y & 0x200) != 0 ? 1024 : 512, sides = Game.Graphics.View.Current.Sides;
        int x = s.X - Math.Clamp((int)m.BG2HOFS_copy2, left, left + size - 256), y = s.Y - Math.Clamp((int)m.BG2VOFS_copy2, top, top + size - 224);
        return x < -64 - sides || x >= 304 + sides || y is < -64 or >= 304;
    }

    // mitten im Hieb, mit dem gehaltenen Schwert oder im Wirbel, und die Flaeche des Schwerts beruehrt ihn (C5724; Trefferflaeche 0: 2 | 0, 12 x 14)
    private static bool Struck(Stone s)
    {
        var m = Game.Memory;
        if ((int)m.button_b_frames is not (5 or 10 or 11 or 12 or 0x90) || m.link_is_on_lower_level != s.Floor || (m.player_oam_y_offset & 255) == 0x80) return false;
        var kind = s_reach.GetParameters()[0].ParameterType;
        var both = new[] { Activator.CreateInstance(kind.IsByRef ? kind.GetElementType() : kind) };
        s_reach.Invoke(null, both);
        void Put(string field, int value) { var at = both[0].GetType().GetField(field); at.SetValue(both[0], Convert.ChangeType(value, at.FieldType)); }
        int x = s.X + 2;
        Put("r4_spr_xlo", x & 255); Put("r10_spr_xhi", x >> 8); Put("r6_spr_xsize", 12);
        Put("r5_spr_ylo", s.Y & 255); Put("r11_spr_yhi", s.Y >> 8); Put("r7_spr_ysize", 14);
        return s_meet.Invoke(null, both) is true;
    }

    private void Give(Stone s)
    {
        var m = Game.Memory;
        int kind = s.Hits < 9 ? Green : s.Hits == 9 ? Blue : s.Hits == 10 ? Red : Bomb, way = m.link_direction_facing >> 1 & 3;
        int across = (way == 2 ? -8 : way == 3 ? 8 : 0) + Game.Random.Next(32) - 15, down = (way == 0 ? -8 : way == 1 ? 8 : 0) + Game.Random.Next(32) - 15, up = Game.Random.Next(8) + 0x18;
        // die Bombe ist Figur 4A, sonst ein Soldat: als solcher wuerde das Schwert sie im ersten Bild treffen und zuenden. Sie kommt deshalb als Rubin und ist sofort Bombe
        var made = Game.Sprites[(SpriteId)(kind == Bomb ? Green : kind)].Spawn(s.X, s.Y, p =>
        {
            int at = p.Slot;
            if (kind == Bomb)
            {
                m.Set_sprite_type(at, Bomb);
                s_values.Invoke(null, new object[] { at });
                m.Set_sprite_C(at, 1);                                               // brennt
                m.Set_sprite_flags3(at, (byte)(m.Get_sprite_flags3(at) & 0xEE | 0x18));
                m.Set_sprite_oam_flags(at, 8);
                m.Set_sprite_delay_aux1(at, 0xFF);
                m.Set_sprite_health(at, 0xFF);
                if (Test) _watched = at;
            }
            (p.VelocityX, p.VelocityY, p.VelocityZ) = (across, down, up);
            m.sprite_stunned[at] = 0xFF;
            m.sprite_delay_aux3[at] = m.sprite_delay_aux4[at] = 0x20;                // so lange nicht aufzuheben, und das Schwert zuendet die Bombe nicht
        });
        if (made == null) return;
        if (kind == Bomb) Deeds.Tell("dry");
        int from = s.X - m.BG2HOFS_copy2 - 80;
        if (m.sound_effect_1 == 0) m.sound_effect_1 = (byte)(Knock | (from < 0 ? 0x80 : from < 80 ? 0 : 0x40));
        (s.Wait, s.Flash) = (Pause, Pause);
        if (s.Ends == 0) s.Ends = Lasts;
        s.Hits++;
        if (Test) ctx.Log($"STEINE Treffer {s.Hits}: {kind:X2} mit {across},{down},{up}, Schlagbild {m.button_b_frames:X}, noch {s.Ends}");
    }

    // ---------------------------------------------------------------- die Bilder

    // der Boden steht in Triforge eine Zeile hoeher als die Figuren, auf dem GBA nicht: deshalb - 1
    private void Draw()
    {
        if (_stone is { Wait: > Steady and < Pause } s)
        {
            bool gray = mod.Colors.Hits;
            var rock = Game.Graphics.SpriteChars(RockPicture, 16, gray ? RockColors : RockColors ^ s.Flash & 7, false);
            Game.Graphics.DrawWorld(gray ? rock.Recolor(BossLooks.Struck(RockColors)) : rock, 0, s.X + (s.Flash & 1) * 2, s.Y - 1, _front);
        }
        if (_lights.Count == 0) return;
        var shown = new ModImage[s_glints.Length];
        foreach (var light in _lights)
        {
            int at = light.Left >> 3;
            Game.Graphics.DrawWorld(shown[at] ??= Game.Graphics.SpriteChars(s_glints[at], 8, GlintColors, false), 0, light.X, light.Y - 1, 2);
        }
    }
}
