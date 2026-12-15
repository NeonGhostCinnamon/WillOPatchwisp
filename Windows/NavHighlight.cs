using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace WillOPatchwisp.Windows;

/// <summary>
/// The selected nav tab: a pale pink tint with a pink edge. It slides to the tab you pick, and a few sparkles
/// twinkle around it when you pick one.
/// </summary>
internal sealed class NavHighlight
{
    // Where the sparkles sit, as fractions of the tab's width and height (from its top-left).
    private static readonly (float X, float Y)[] Spots = { (0.92f, 0.20f), (0.80f, 0.85f), (0.06f, 0.15f), (0.50f, -0.05f), (0.98f, 0.50f) };
    private const float SparkleSeconds = 0.8f;
    private const float SparkleGap = 0.07f;

    private float top;
    private float height;
    private bool placed;
    private string? lastKey;
    private double sparkleStart = double.NegativeInfinity;

    /// <summary>Draws the highlight for the selected row. Call it once per nav row; only the selected one draws.</summary>
    public void Row(ImDrawListPtr dl, string key, bool on, Vector2 pos, float width, float rowHeight)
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
        }

        // Ease towards the selected row, so the tint slides rather than jumps.
        var k = 1f - MathF.Exp(-ImGui.GetIO().DeltaTime * 14f);
        top += (pos.Y - top) * k;
        height += (rowHeight - height) * k;

        var tint = new Vector2(pos.X, top);
        dl.AddRectFilled(tint, tint + new Vector2(width, height), ImGui.GetColorU32(Theme.Pink with { W = 0.12f }), Theme.R(2));
        dl.AddRectFilled(tint, tint + new Vector2(2f * scale, height), ImGui.GetColorU32(Theme.Pink), Theme.R(1));

        var elapsed = ImGui.GetTime() - sparkleStart;
        for (var i = 0; i < Spots.Length; i++)
        {
            var t = (elapsed - i * SparkleGap) / SparkleSeconds;
            if (t < 0 || t > 1)
                continue;

            var fade = (float)Math.Sin(Math.PI * t);
            var size = (2.5f + 3f * fade) * scale;
            var c = new Vector2(pos.X + width * Spots[i].X, top + height * Spots[i].Y);
            var col = ImGui.GetColorU32(new Vector4(1f, 0.82f, 0.91f, fade));
            dl.AddLine(c - new Vector2(size, 0), c + new Vector2(size, 0), col, 1f * scale);
            dl.AddLine(c - new Vector2(0, size), c + new Vector2(0, size), col, 1f * scale);
            dl.AddCircleFilled(c, 1f * scale, col);
        }
    }
}
