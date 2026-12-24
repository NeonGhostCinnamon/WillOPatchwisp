using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace WillOPatchwisp;

public enum SeasonChoice
{
    Automatic,
    Spring,
    Summer,
    Autumn,
    Winter,
    Valentines,
    Easter,
    Halloween,
    Christmas,
    NewYear,
}

/// <summary>What the player has chosen for the theming; kept in the plugin's configuration.</summary>
public sealed class SeasonSettings
{
    public bool Decorated { get; set; } = true;
    public SeasonChoice Choice { get; set; } = SeasonChoice.Automatic;

    // Speed and opacity are percentages.
    public int Speed { get; set; } = 15;
    public int Opacity { get; set; } = 18;
    public int MinSize { get; set; } = 10;
    public int MaxSize { get; set; } = 20;
    public int MinAmount { get; set; } = 6;
    public int MaxAmount { get; set; } = 14;
    public bool Rotate { get; set; } = true;
    public HashSet<SeasonChoice> Off { get; set; } = new();
    public List<CustomHoliday> Holidays { get; set; } = new();

    /// <summary>The id of an own holiday being kept all year, or empty.</summary>
    public string Kept { get; set; } = "";
}

/// <summary>A holiday of the player's own: when it comes round each year, and what drifts past while it lasts.</summary>
public sealed class CustomHoliday
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "My holiday";
    public bool Enabled { get; set; } = true;

    public int StartMonth { get; set; } = 1;
    public int StartDay { get; set; } = 1;
    public int StartHour { get; set; }
    public int StartMinute { get; set; }
    public int EndMonth { get; set; } = 1;
    public int EndDay { get; set; } = 1;
    public int EndHour { get; set; } = 23;
    public int EndMinute { get; set; } = 59;

    public List<Vector4> Colours { get; set; } = new();

    // FontAwesome symbols, written "fa:number".
    public List<string> Icons { get; set; } = new();

    public bool Falls { get; set; } = true;
    public bool Garland { get; set; } = true;

    /// <summary>Whether it is on at this moment; one that ends before it starts runs over the new year.</summary>
    public bool Covers(DateTime now)
    {
        var at = (now.Month, now.Day, now.Hour, now.Minute);
        var from = (StartMonth, StartDay, StartHour, StartMinute);
        var to = (EndMonth, EndDay, EndHour, EndMinute);
        return from.CompareTo(to) <= 0
            ? at.CompareTo(from) >= 0 && at.CompareTo(to) <= 0
            : at.CompareTo(from) >= 0 || at.CompareTo(to) <= 0;
    }
}

/// <summary>
/// Little background items for the season, with a garland on holidays. The date is the
/// computer's; seasons are the northern hemisphere's, and any one can be kept all year instead.
/// </summary>
public static class Seasons
{
    public static SeasonSettings Settings { get; set; } = new();

    /// <summary>Saves the plugin's configuration.</summary>
    public static Action Save { get; set; } = () => { };

    private static bool Decorated => Settings.Decorated;
    private static int Speed => Settings.Speed;
    private static int Opacity => Settings.Opacity;
    private static int MinSize => Settings.MinSize;
    private static int MaxSize => Settings.MaxSize;
    private static int MinAmount => Settings.MinAmount;
    private static int MaxAmount => Settings.MaxAmount;
    private static bool Rotate => Settings.Rotate;
    private static HashSet<SeasonChoice> Off => Settings.Off;
    private static SeasonChoice Choice => Settings.Choice;

    // One of your own comes before the built-in ones while its time lasts.
    private static CustomHoliday? OwnNow()
    {
        var kept = Settings.Holidays.Find(h => h.Id == Settings.Kept);
        if (kept != null || Choice != SeasonChoice.Automatic)
            return kept;

        var now = DateTime.Now;
        return Settings.Holidays.Find(h => h.Enabled && h.Covers(now));
    }

    private static string Symbol(FontAwesomeIcon icon) => $"fa:{(int)icon}";

    // A symbol centred on a point.
    private static void Glyph(ImDrawListPtr list, Vector2 at, float height, string key, uint colour)
    {
        if (!key.StartsWith("fa:") || !int.TryParse(key[3..], out var icon))
            return;

        var half = new Vector2(height / 2f);
        list.AddText(UiBuilder.IconFont, height, at - half, colour, ((FontAwesomeIcon)icon).ToIconString());
    }

    private static readonly FontAwesomeIcon[] Choices =
    {
        FontAwesomeIcon.Star, FontAwesomeIcon.Heart, FontAwesomeIcon.Snowflake, FontAwesomeIcon.Leaf, FontAwesomeIcon.Seedling,
        FontAwesomeIcon.Sun, FontAwesomeIcon.Moon, FontAwesomeIcon.Ghost, FontAwesomeIcon.Gift, FontAwesomeIcon.Tree,
        FontAwesomeIcon.Egg, FontAwesomeIcon.Music, FontAwesomeIcon.BirthdayCake, FontAwesomeIcon.Cat, FontAwesomeIcon.Paw,
        FontAwesomeIcon.Fish, FontAwesomeIcon.Feather, FontAwesomeIcon.Crown, FontAwesomeIcon.Gem, FontAwesomeIcon.Cloud,
    };

    /// <summary>The theming's settings, for a popup: a fold-out under whatever is above.</summary>
    public static void Menu()
    {
        ImGui.Separator();
        if (!ImGui.TreeNode("Seasons and holidays"))
            return;

        var width = 190f * ImGuiHelpers.GlobalScale;
        var changed = false;
        bool Switch(string label, ref bool value)
        {
            var hit = ImGui.Checkbox(label, ref value);
            changed |= hit;
            return hit;
        }

        void Slide(string label, int value, int min, int max, Action<int> set)
        {
            ImGui.SetNextItemWidth(width);
            if (!ImGui.SliderInt(label, ref value, min, max))
                return;

            set(Math.Clamp(value, min, max));
            changed = true;
        }

        var on = Settings.Decorated;
        if (Switch("Decorations", ref on))
            Settings.Decorated = on;

        var seasons = Enum.GetValues<SeasonChoice>().Where(c => c != SeasonChoice.Automatic).ToArray();
        var kept = Settings.Holidays.FindIndex(h => h.Id == Settings.Kept);
        var chosen = kept >= 0 ? seasons.Length + 1 + kept : Array.IndexOf(seasons, Settings.Choice) + 1;
        var names = "Follow the date\0" + string.Concat(seasons.Select(c => $"Always {Name(c)}\0"))
            + string.Concat(Settings.Holidays.Select(h => $"Always {h.Name}\0"));
        ImGui.SetNextItemWidth(width);
        if (ImGui.Combo("Season##kept", ref chosen, names))
        {
            Settings.Kept = chosen > seasons.Length ? Settings.Holidays[chosen - seasons.Length - 1].Id : "";
            Settings.Choice = chosen > 0 && chosen <= seasons.Length ? seasons[chosen - 1] : SeasonChoice.Automatic;
            changed = true;
        }

        var rotate = Settings.Rotate;
        if (Switch("Rotate the items", ref rotate))
            Settings.Rotate = rotate;
        Slide("Opacity %", Settings.Opacity, 5, 100, v => Settings.Opacity = v);
        Slide("Speed %", Settings.Speed, 10, 400, v => Settings.Speed = v);
        Slide("Fewest items", Settings.MinAmount, 0, 60, v => (Settings.MinAmount, Settings.MaxAmount) = (v, Math.Max(v, Settings.MaxAmount)));
        Slide("Most items", Settings.MaxAmount, 1, 60, v => (Settings.MaxAmount, Settings.MinAmount) = (v, Math.Min(v, Settings.MinAmount)));
        Slide("Smallest", Settings.MinSize, 6, 48, v => (Settings.MinSize, Settings.MaxSize) = (v, Math.Max(v, Settings.MaxSize)));
        Slide("Largest", Settings.MaxSize, 6, 48, v => (Settings.MaxSize, Settings.MinSize) = (v, Math.Min(v, Settings.MinSize)));

        if (ImGui.TreeNode("Which ones are used"))
        {
            foreach (var season in seasons)
            {
                var used = !Settings.Off.Contains(season);
                if (!Switch($"{Name(season)}##used", ref used))
                    continue;

                if (used)
                    Settings.Off.Remove(season);
                else
                    Settings.Off.Add(season);
            }

            ImGui.TreePop();
        }

        if (ImGui.TreeNode("Your own holidays"))
        {
            changed |= OwnHolidays(width);
            ImGui.TreePop();
        }

        ImGui.TreePop();
        if (changed)
            Save();
    }

    private static bool OwnHolidays(float width)
    {
        var changed = false;
        if (ImGui.Button("New holiday"))
        {
            var today = DateTime.Today;
            Settings.Holidays.Add(new CustomHoliday
            {
                Name = $"My holiday {Settings.Holidays.Count + 1}", StartMonth = today.Month, StartDay = today.Day,
                EndMonth = today.Month, EndDay = today.Day,
                Colours = new() { Rgb(255, 138, 214), Rgb(255, 214, 102) },
                Icons = new() { Symbol(FontAwesomeIcon.Star) },
            });
            changed = true;
        }

        foreach (var holiday in Settings.Holidays.ToList())
        {
            ImGui.PushID(holiday.Id);
            if (ImGui.SmallButton("x"))
            {
                Settings.Holidays.Remove(holiday);
                if (Settings.Kept == holiday.Id)
                    Settings.Kept = "";
                changed = true;
                ImGui.PopID();
                continue;
            }

            ImGui.SameLine();
            if (ImGui.TreeNode($"{holiday.Name}###open"))
            {
                changed |= Edit(holiday, width);
                ImGui.TreePop();
            }

            ImGui.PopID();
        }

        return changed;
    }

    private static bool Edit(CustomHoliday holiday, float width)
    {
        var changed = false;
        var name = holiday.Name;
        ImGui.SetNextItemWidth(width);
        if (ImGui.InputText("Name", ref name, 40) && name.Trim().Length > 0)
        {
            holiday.Name = name;
            changed = true;
        }

        var on = holiday.Enabled;
        if (ImGui.Checkbox("On", ref on))
        {
            holiday.Enabled = on;
            changed = true;
        }

        // Month, day, hour and minute.
        var from = new[] { holiday.StartMonth, holiday.StartDay, holiday.StartHour, holiday.StartMinute };
        var to = new[] { holiday.EndMonth, holiday.EndDay, holiday.EndHour, holiday.EndMinute };
        ImGui.TextUnformatted("Month, day, hour, minute");
        if (Boxes("Starts", from, width))
        {
            (holiday.StartMonth, holiday.StartDay, holiday.StartHour, holiday.StartMinute) = (from[0], from[1], from[2], from[3]);
            changed = true;
        }

        if (Boxes("Ends", to, width))
        {
            (holiday.EndMonth, holiday.EndDay, holiday.EndHour, holiday.EndMinute) = (to[0], to[1], to[2], to[3]);
            changed = true;
        }

        for (var i = 0; i < holiday.Colours.Count; i++)
        {
            var colour = holiday.Colours[i];
            if (ImGui.ColorEdit4($"##colour{i}", ref colour, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoAlpha))
            {
                holiday.Colours[i] = colour with { W = 1f };
                changed = true;
            }

            ImGui.SameLine();
        }

        if (holiday.Colours.Count < 6 && ImGui.SmallButton("Add colour"))
        {
            holiday.Colours.Add(Rgb(255, 138, 214));
            changed = true;
        }

        if (holiday.Colours.Count > 1)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Remove colour"))
            {
                holiday.Colours.RemoveAt(holiday.Colours.Count - 1);
                changed = true;
            }
        }

        // Each symbol is a switch: lit ones are used.
        for (var i = 0; i < Choices.Length; i++)
        {
            var key = Symbol(Choices[i]);
            var used = holiday.Icons.Contains(key);
            ImGui.PushStyleColor(ImGuiCol.Text, used ? new Vector4(1f, 0.54f, 0.84f, 1f) : new Vector4(0.55f, 0.55f, 0.55f, 1f));
            ImGui.PushFont(UiBuilder.IconFont);
            var hit = ImGui.Button($"{Choices[i].ToIconString()}##{i}", new Vector2(30f * ImGuiHelpers.GlobalScale));
            ImGui.PopFont();
            ImGui.PopStyleColor();
            if (hit)
            {
                if (used)
                    holiday.Icons.Remove(key);
                else
                    holiday.Icons.Add(key);
                changed = true;
            }

            if (i % 7 != 6 && i < Choices.Length - 1)
                ImGui.SameLine();
        }

        var falls = holiday.Falls;
        if (ImGui.Checkbox("Items fall (off: they rise)", ref falls))
        {
            holiday.Falls = falls;
            changed = true;
        }

        var garland = holiday.Garland;
        if (ImGui.Checkbox("Garland along the top", ref garland))
        {
            holiday.Garland = garland;
            changed = true;
        }

        return changed;
    }

    private static bool Boxes(string label, int[] values, float width)
    {
        var limits = new[] { (1, 12), (1, 31), (0, 23), (0, 59) };
        var changed = false;
        for (var i = 0; i < 4; i++)
        {
            ImGui.SetNextItemWidth(width / 5f);
            if (ImGui.InputInt($"##{label}{i}", ref values[i], 0))
            {
                values[i] = Math.Clamp(values[i], limits[i].Item1, limits[i].Item2);
                changed = true;
            }

            ImGui.SameLine();
        }

        ImGui.TextUnformatted(label);
        return changed;
    }

    // Runs at the chosen speed, so changing it doesn't make the items jump.
    private static double clock, clockAt;

    private static float Clock()
    {
        var now = ImGui.GetTime();
        clock += (now - clockAt) * (Speed / 100.0);
        clockAt = now;
        return (float)clock;
    }

    public static string Name(SeasonChoice season) => season switch
    {
        SeasonChoice.Valentines => "Valentine's",
        SeasonChoice.NewYear => "New Year",
        _ => season.ToString(),
    };

    public static SeasonChoice Current => Choice != SeasonChoice.Automatic && !Off.Contains(Choice) ? Choice : On(DateTime.Today);

    public static SeasonChoice On(DateTime day)
    {
        var date = (day.Month, day.Day);
        if (date is (12, 31) or (1, <= 2) && !Off.Contains(SeasonChoice.NewYear))
            return SeasonChoice.NewYear;
        if (date is (12, <= 26) && !Off.Contains(SeasonChoice.Christmas))
            return SeasonChoice.Christmas;
        if (date is (10, >= 24) && !Off.Contains(SeasonChoice.Halloween))
            return SeasonChoice.Halloween;
        if (date is (2, >= 10 and <= 15) && !Off.Contains(SeasonChoice.Valentines))
            return SeasonChoice.Valentines;

        // Good Friday to Easter Monday.
        var fromEaster = (day.Date - Easter(day.Year)).Days;
        if (fromEaster is >= -2 and <= 1 && !Off.Contains(SeasonChoice.Easter))
            return SeasonChoice.Easter;

        var season = day.Month switch
        {
            3 or 4 or 5 => SeasonChoice.Spring,
            6 or 7 or 8 => SeasonChoice.Summer,
            9 or 10 or 11 => SeasonChoice.Autumn,
            _ => SeasonChoice.Winter,
        };
        return Off.Contains(season) ? SeasonChoice.Automatic : season;
    }

    // The usual calendar arithmetic for Easter Sunday.
    private static DateTime Easter(int year)
    {
        var golden = year % 19;
        var century = year / 100;
        var rest = year % 100;
        var moon = ((19 * golden) + century - (century / 4) - ((century - ((century + 8) / 25) + 1) / 3) + 15) % 30;
        var week = (32 + (2 * (century % 4)) + (2 * (rest / 4)) - moon - (rest % 4)) % 7;
        var shift = (golden + (11 * moon) + (22 * week)) / 451;
        var total = moon + week - (7 * shift) + 114;
        return new DateTime(year, total / 31, (total % 31) + 1);
    }

    private static (FontAwesomeIcon[] Shapes, Vector4[] Colours, bool Falls) Look(SeasonChoice season) => season switch
    {
        SeasonChoice.Spring => (new[] { FontAwesomeIcon.Seedling, FontAwesomeIcon.Leaf, FontAwesomeIcon.Feather },
            new[] { Rgb(140, 220, 150), Rgb(255, 180, 210) }, true),
        SeasonChoice.Summer => (new[] { FontAwesomeIcon.Sun, FontAwesomeIcon.IceCream, FontAwesomeIcon.Fish },
            new[] { Rgb(255, 210, 90), Rgb(255, 160, 190), Rgb(130, 200, 255) }, false),
        SeasonChoice.Autumn => (new[] { FontAwesomeIcon.Leaf },
            new[] { Rgb(230, 130, 60), Rgb(200, 90, 50), Rgb(225, 175, 70) }, true),
        SeasonChoice.Winter => (new[] { FontAwesomeIcon.Snowflake }, new[] { Rgb(210, 235, 255) }, true),
        SeasonChoice.Valentines => (new[] { FontAwesomeIcon.Heart }, new[] { Rgb(255, 120, 170), Rgb(235, 80, 110) }, false),
        SeasonChoice.Easter => (new[] { FontAwesomeIcon.Egg, FontAwesomeIcon.Seedling },
            new[] { Rgb(255, 200, 220), Rgb(190, 215, 255), Rgb(255, 235, 160) }, false),
        SeasonChoice.Halloween => (new[] { FontAwesomeIcon.Ghost, FontAwesomeIcon.Spider, FontAwesomeIcon.Cat, FontAwesomeIcon.Moon },
            new[] { Rgb(255, 150, 50), Rgb(190, 140, 255), Rgb(230, 230, 240) }, false),
        SeasonChoice.Christmas => (new[] { FontAwesomeIcon.Snowflake, FontAwesomeIcon.Snowflake, FontAwesomeIcon.Gift, FontAwesomeIcon.CandyCane, FontAwesomeIcon.Star, FontAwesomeIcon.Tree },
            new[] { Rgb(230, 240, 255), Rgb(235, 90, 90), Rgb(110, 210, 130) }, true),
        _ => (new[] { FontAwesomeIcon.Star, FontAwesomeIcon.GlassCheers },
            new[] { Rgb(255, 215, 100), Rgb(255, 130, 190), Rgb(130, 200, 255) }, true),
    };

    private static Vector4 Rgb(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f, 1f);

    private static bool Holiday(SeasonChoice season) => season >= SeasonChoice.Valentines;

    /// <summary>
    /// Faint shapes drifting behind the current window's contents, and a string of lights along its top on holidays.
    /// Call right after Begin, so everything else is drawn over them.
    /// </summary>
    public static void Decorate()
    {
        if (!Decorated)
            return;

        string[] shapes;
        Vector4[] colours;
        bool falls, garland;
        if (OwnNow() is { } own)
        {
            (falls, garland) = (own.Falls, own.Garland);
            shapes = own.Icons.Count > 0 ? own.Icons.ToArray() : new[] { Symbol(FontAwesomeIcon.Star) };
            colours = own.Colours.Count > 0 ? own.Colours.ToArray() : new[] { Vector4.One };
        }
        else
        {
            var season = Current;
            if (season == SeasonChoice.Automatic)
                return;

            var look = Look(season);
            (colours, falls, garland) = (look.Colours, look.Falls, Holiday(season));
            shapes = Array.ConvertAll(look.Shapes, Symbol);
        }

        var scale = ImGuiHelpers.GlobalScale;
        var from = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var list = ImGui.GetWindowDrawList();
        var time = Clock();
        var count = MaxAmount;
        // Each item makes trip after trip across the window, with a new place, shape, colour and pace each time.
        var window = ImGui.GetID("##seasonitems");
        for (var i = 0; i < count; i++)
        {
            var key = window + (i * 101);
            var seconds = 9f + (14f * Chance(key, 0, 1));
            var trip = (time / seconds) + Chance(key, 0, 2);
            var round = (int)MathF.Floor(trip);
            var along = trip - round;
            // Those above the fewest sit some trips out, so the number on show comes and goes.
            if (i >= MinAmount && Chance(key, round, 14) < 0.5f)
                continue;

            // Snow and leaves fall; hearts, ghosts and the like float up.
            var y = falls ? along : 1f - along;
            var x = Chance(key, round, 3) * size.X;
            var sway = MathF.Sin((time * (0.4f + Chance(key, round, 4))) + (6.3f * Chance(key, round, 5)))
                * (4f + (16f * Chance(key, round, 6))) * scale;
            var drift = (Chance(key, round, 7) - 0.5f) * 0.35f * size.X * along;
            // Fades in and out at the ends of its trip, so none pops into view.
            var fade = Math.Clamp(Math.Min(along, 1f - along) * 6f, 0f, 1f);
            var colour = colours[(int)(Chance(key, round, 8) * colours.Length)] with { W = Opacity / 100f * fade };
            var first = list.VtxBuffer.Size;
            var height = (MinSize + ((MaxSize - MinSize) * Chance(key, round, 9))) * scale;
            var at = from + new Vector2(x + sway + drift, y * size.Y);
            Glyph(list, at, height, shapes[(int)(Chance(key, round, 10) * shapes.Length)], ImGui.GetColorU32(colour));
            if (Rotate)
            {
                // Either way round, each at its own rate, from its own starting angle.
                var turn = (Chance(key, round, 11) < 0.5f ? -1f : 1f) * (0.8f + (2.2f * Chance(key, round, 12)));
                Turn(list, first, (time * turn) + (6.3f * Chance(key, round, 13)));
            }
        }

        if (garland)
            Garland(list, from, size.X, scale, time, shapes, colours);
    }

    // A sagging string along the top, with the holiday's shapes swinging from it and lights between them.
    private static void Garland(ImDrawListPtr list, Vector2 from, float width, float scale, float time,
        string[] shapes, Vector4[] colours)
    {
        var strength = Opacity / 18f;
        var swags = Math.Max(2, (int)(width / (46f * scale)));
        var span = width / swags;
        var wire = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.18f * strength));
        Vector2 At(float x) => from + new Vector2(x, (2f + (7f * MathF.Sin(MathF.PI * Part(x / span)))) * scale);

        var last = At(0f);
        for (var x = 4f * scale; x <= width; x += 4f * scale)
        {
            var next = At(x);
            list.AddLine(last, next, wire, 1f * scale);
            last = next;
        }

        var size = 11f * scale;
        for (var i = 0; i < swags; i++)
        {
            var colour = colours[i % colours.Length];
            var swing = MathF.Sin((time * 1.6f) + i) * 1.5f * scale;
            var hang = At((i + 0.5f) * span);
            Glyph(list, hang + new Vector2(swing, size / 2f), size, shapes[i % shapes.Length],
                ImGui.GetColorU32(colour with { W = Math.Min(0.55f * strength, 1f) }));
            var glow = 0.35f + (0.2f * MathF.Sin((time * 2f) + (i * 1.7f)));
            list.AddCircleFilled(At((i + 0.02f) * span) + new Vector2(0f, 2f * scale), 2.4f * scale,
                ImGui.GetColorU32(colours[(i + 1) % colours.Length] with { W = Math.Min(glow * strength, 1f) }));
        }
    }

    // Text can't be drawn at an angle, so the corners just added are turned about their middle afterwards.
    private static void Turn(ImDrawListPtr list, int first, float angle)
    {
        var vertices = list.VtxBuffer;
        var last = vertices.Size;
        if (last <= first)
            return;

        var low = new Vector2(float.MaxValue);
        var high = new Vector2(float.MinValue);
        for (var i = first; i < last; i++)
        {
            low = Vector2.Min(low, vertices[i].Pos);
            high = Vector2.Max(high, vertices[i].Pos);
        }

        var middle = (low + high) / 2f;
        var (sin, cos) = MathF.SinCos(angle);
        for (var i = first; i < last; i++)
        {
            var from = vertices[i].Pos - middle;
            vertices.Ref(i).Pos = middle + new Vector2((from.X * cos) - (from.Y * sin), (from.X * sin) + (from.Y * cos));
        }
    }

    // Different every time the plugin loads.
    private static readonly int Seed = Environment.TickCount;

    // A number from 0 up to 1 that stays the same for one item's trip.
    private static float Chance(long item, int trip, int what)
    {
        var mixed = unchecked((uint)((item * 73856093) ^ (trip * 19349663L) ^ (what * 83492791L) ^ Seed));
        mixed = unchecked((mixed ^ (mixed >> 16)) * 0x45d9f3b);
        mixed = unchecked((mixed ^ (mixed >> 16)) * 0x45d9f3b);
        return ((mixed ^ (mixed >> 16)) % 10000) / 10000f;
    }

    private static float Part(float value) => value - MathF.Floor(value);
}
