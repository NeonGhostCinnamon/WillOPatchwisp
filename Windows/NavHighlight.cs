using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace WillOPatchwisp.Windows;

/// <summary>
/// The selected nav tab: a pale pink tint with a pink edge. It slides to the tab you pick, and a few sparkles
/// appear at random spots when you pick one (never over the text), turning left or right as they fade.
/// </summary>
internal sealed class NavHighlight
{
    private const float SparkleSeconds = 0.9f;
    private static readonly Random Rng = new();

    private float top;
    private float height;
    private bool placed;
    private string? lastKey;
    private double sparkleStart = double.NegativeInfinity;
    private readonly List<(Vector2 Offset, float Size, float Delay, float Turn)> sparks = new();

    /// <summary>
    /// Draws the highlight for the selected row. Call it once per nav row; only the selected one draws.
    /// The text runs from textLeft across textWidth, and is textHeight tall, centred in the row.
    /// </summary>
    public void Row(ImDrawListPtr dl, string key, bool on, Vector2 pos, float width, float rowHeight,
                    float textLeft, float textWidth, float textHeight)
    {
        if (!on)
            return;

        var scale = ImGuiHelpers.GlobalScale;
        if (!placed)
        {
            top = pos.Y;
            height = rowHeight;
            lastKey = key;
            placed = true;
        }
        else if (key != lastKey)
        {
            lastKey = key;
            sparkleStart = ImGui.GetTime();
            Scatter(width, rowHeight, textLeft, textWidth, textHeight, scale);
        }

        // Ease towards the selected row, so the tint slides rather than jumps.
        var k = 1f - MathF.Exp(-ImGui.GetIO().DeltaTime * 14f);
        top += (pos.Y - top) * k;
        height += (rowHeight - height) * k;

        var tint = new Vector2(pos.X, top);
        dl.AddRectFilled(tint, tint + new Vector2(width, height), ImGui.GetColorU32(Theme.Pink with { W = 0.12f }), Theme.R(2));
        dl.AddRectFilled(tint, tint + new Vector2(2f * scale, height), ImGui.GetColorU32(Theme.Pink), Theme.R(1));

        var elapsed = ImGui.GetTime() - sparkleStart;
        foreach (var (offset, sz, delay, turn) in sparks)
        {
            var phase = (float)((elapsed - delay) / SparkleSeconds);
            if (phase < 0 || phase > 1)
                continue;

            var fade = MathF.Sin(MathF.PI * phase);
            var r = (2.5f + 3f * fade) * sz * scale;
            var angle = turn * phase;
            var c = new Vector2(pos.X, top) + offset * scale;
            var col = ImGui.GetColorU32(new Vector4(1f, 0.82f, 0.91f, fade));
            DrawStar(dl, c, r, angle, col);
        }
    }

    /// <summary>
    /// New random spots each time a tab is picked: to the right of the word, or in the thin strip above or
    /// below it, so the sparkles never cover the text. Each one turns left or right by a random amount.
    /// </summary>
    private void Scatter(float width, float rowHeight, float textLeft, float textWidth, float textHeight, float scale)
    {
        sparks.Clear();
        var textRight = textLeft + textWidth;
        var textTop = (rowHeight - textHeight) / 2f;
        var textBottom = textTop + textHeight;
        var count = Rng.Next(5, 8);
        for (var i = 0; i < count; i++)
        {
            Vector2 offset;
            if (Rng.Next(2) == 0)
            {
                // Right of the word.
                var x = textRight + 8f * scale + (float)Rng.NextDouble() * MathF.Max(4f * scale, width - textRight - 16f * scale);
                var y = (float)Rng.NextDouble() * rowHeight;
                offset = new Vector2(x, y) / scale;
            }
            else
            {
                // The strip above or below the word.
                var x = 8f * scale + (float)Rng.NextDouble() * MathF.Max(1f, width - 16f * scale);
                float y;
                if (Rng.Next(2) == 0)
                    y = (float)Rng.NextDouble() * MathF.Max(1f, textTop - 2f * scale);
                else
                    y = textBottom + 2f * scale + (float)Rng.NextDouble() * MathF.Max(1f, rowHeight - textBottom - 4f * scale);
                offset = new Vector2(x, y) / scale;
            }

            var size = 0.8f + (float)Rng.NextDouble() * 0.6f;
            var delay = (float)Rng.NextDouble() * 0.35f;
            var turn = (15f + (float)Rng.NextDouble() * 25f) * MathF.PI / 180f * (Rng.Next(2) == 0 ? -1f : 1f);
            sparks.Add((offset, size, delay, turn));
        }
    }

    /// <summary>
    /// A four-point sparkle with curved, pinched sides, filled as one shape. Turned by angle (radians).
    /// </summary>
    private static void DrawStar(ImDrawListPtr dl, Vector2 c, float r, float angle, uint col)
    {
        const int steps = 6;
        var inner = r * 0.2f;
        var pts = new System.Collections.Generic.List<Vector2>();
        for (var arm = 0; arm < 4; arm++)
        {
            var tip = angle + arm * MathF.PI / 2f;
            var p0 = c + new Vector2(MathF.Cos(tip - MathF.PI / 4f), MathF.Sin(tip - MathF.PI / 4f)) * inner;
            var p2 = c + new Vector2(MathF.Cos(tip + MathF.PI / 4f), MathF.Sin(tip + MathF.PI / 4f)) * inner;
            var t = c + new Vector2(MathF.Cos(tip), MathF.Sin(tip)) * r;
            // Pinch control points sit near the centre, so each side curves inwards.
            var k1 = c + new Vector2(MathF.Cos(tip - MathF.PI / 8f), MathF.Sin(tip - MathF.PI / 8f)) * inner * 0.6f;
            var k2 = c + new Vector2(MathF.Cos(tip + MathF.PI / 8f), MathF.Sin(tip + MathF.PI / 8f)) * inner * 0.6f;
            for (var i = 0; i < steps; i++)
                pts.Add(Quad(p0, k1, t, i / (float)steps));
            for (var i = 0; i < steps; i++)
                pts.Add(Quad(t, k2, p2, i / (float)steps));
        }
        // The star is star-shaped around its centre, so a fan of triangles fills it exactly.
        for (var i = 0; i < pts.Count; i++)
            dl.AddTriangleFilled(c, pts[i], pts[(i + 1) % pts.Count], col);
    }

    private static Vector2 Quad(Vector2 a, Vector2 k, Vector2 b, float s)
    {
        var u = 1f - s;
        return u * u * a + 2f * u * s * k + s * s * b;
    }
}
