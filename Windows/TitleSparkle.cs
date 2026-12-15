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
            DrawStar(dl, c, r, 0f, col);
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

    /// <summary>
    /// A four-point star: two solid convex arms crossed, with curved sides that taper to points.
    /// Filled as whole shapes, so there are no seams. Turned by angle (radians).
    /// </summary>
    private static void DrawStar(ImDrawListPtr dl, Vector2 c, float r, float angle, uint col)
    {
        const int n = 32;
        const float p = 1.3f;
        var halfWidth = r * 0.22f;
        for (var arm = 0; arm < 2; arm++)
        {
            var rot = angle + arm * MathF.PI / 2f;
            var cs = MathF.Cos(rot);
            var sn = MathF.Sin(rot);
            var pts = new Vector2[n];
            for (var i = 0; i < n; i++)
            {
                var t = 2f * MathF.PI * i / n;
                var ct = MathF.Cos(t);
                var st = MathF.Sin(t);
                var x = halfWidth * MathF.Sign(ct) * MathF.Pow(MathF.Abs(ct), 2f / p);
                var y = r * MathF.Sign(st) * MathF.Pow(MathF.Abs(st), 2f / p);
                pts[i] = c + new Vector2(x * cs - y * sn, x * sn + y * cs);
            }
            dl.AddConvexPolyFilled(ref pts[0], n, col);
        }
    }
}
