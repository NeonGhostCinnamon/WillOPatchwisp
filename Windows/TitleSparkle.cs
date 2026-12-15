using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace WillOPatchwisp.Windows;

/// <summary>
/// The title card's sparkle and hint: hold the mouse button on the title and, after a short pause, it says
/// "It's movin' time!" and a few sparkles twinkle at random spots around the header.
/// </summary>
internal sealed class TitleSparkle
{
    private const double HoldSeconds = 0.25;
    private const float Cycle = 1.1f;
    private static readonly Random Rng = new();

    private double holdStart = double.NaN;
    private readonly List<(Vector2 Offset, float Size, float Delay)> sparks = new();

    /// <summary>Call every frame with the header's top-left and bottom-right in screen space.</summary>
    public void Update(ImDrawListPtr dl, Vector2 min, Vector2 max, bool overHeader)
    {
        if (!overHeader || !ImGui.IsMouseDown(ImGuiMouseButton.Left))
        {
            holdStart = double.NaN;
            sparks.Clear();
            return;
        }

        var now = ImGui.GetTime();
        if (double.IsNaN(holdStart))
            holdStart = now;
        if (now - holdStart < HoldSeconds)
            return;

        var scale = ImGuiHelpers.GlobalScale;
        var size = max - min;
        if (sparks.Count == 0)
            Scatter(size, scale);

        var elapsed = (float)(now - holdStart);
        foreach (var (offset, sz, delay) in sparks)
        {
            var phase = ((elapsed + delay) % Cycle) / Cycle;
            var fade = MathF.Sin(MathF.PI * phase);
            if (fade <= 0f)
                continue;

            var c = min + offset;
            var r = (2f + 3f * fade) * sz * scale;
            var col = ImGui.GetColorU32(new Vector4(1f, 0.82f, 0.91f, fade));
            dl.AddLine(c - new Vector2(r, 0), c + new Vector2(r, 0), col, 1f * scale);
            dl.AddLine(c - new Vector2(0, r), c + new Vector2(0, r), col, 1f * scale);
            dl.AddCircleFilled(c, 1f * scale, col);
        }

        ImGui.SetTooltip("It's movin' time!");
    }

    /// <summary>New random spots, on the edges of the header, each time a hold starts.</summary>
    private void Scatter(Vector2 size, float scale)
    {
        var count = Rng.Next(5, 8);
        for (var i = 0; i < count; i++)
        {
            var along = (float)Rng.NextDouble();
            var offset = Rng.Next(4) switch
            {
                0 => new Vector2(along * size.X, -4f * scale),
                1 => new Vector2(size.X + 2f * scale, along * size.Y),
                2 => new Vector2(along * size.X, size.Y + 2f * scale),
                _ => new Vector2(-4f * scale, along * size.Y),
            };
            var sz = 0.8f + (float)Rng.NextDouble() * 0.6f;
            var delay = (float)Rng.NextDouble() * Cycle;
            sparks.Add((offset, sz, delay));
        }
    }
}
