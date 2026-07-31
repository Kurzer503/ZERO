using System.Windows.Media;

namespace ZERO.Rendering;

/// <summary>
/// The 19 confirmed built-in reticles, direct port of the `RETICLES` array in
/// control_panel_editor_mockup.html. Order matches the mockup's prev/next
/// cycle order exactly. Do not reorder/rename ids without checking whether
/// any saved custom presets (Reticles/*.json, see ReticlePresetService)
/// reference a BaseId that would break.
/// </summary>
public static class ReticleCatalog
{
    /// <summary>Matches the mockup's GLOW constant ('#c9ffc0') used for Hit Marker's click-pulse.</summary>
    public static readonly Color Glow = ReticleDrawing.HexToColor("#c9ffc0");

    public static readonly IReadOnlyList<ReticleDefinition> All = new List<ReticleDefinition>
    {
        new()
        {
            Id = "1dot", Label = "1 Dot", HasInner = true, HasOuter = false,
            Draw = (dc, cx, cy, g, st, ic, oc) => ReticleDrawing.DrawDot(dc, cx, cy, g.DotR, ic),
        },
        new()
        {
            Id = "dotplus", Label = "Dot Plus", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotRSmall, ic);
                ReticleDrawing.DrawTicks(dc, cx, cy, new (double, double)[] { (0, -1), (0, 1), (-1, 0), (1, 0) }, oc, g.TickLen, g.TickT, g.TickGap);
            },
        },
        new()
        {
            Id = "chevron", Label = "Chevron", HasInner = true, HasOuter = false,
            Draw = (dc, cx, cy, g, st, ic, oc) => ReticleDrawing.DrawChevron(dc, cx, cy, g, ic),
        },
        new()
        {
            Id = "dot34circle", Label = "Dot 3/4 Circle", HasInner = true, HasOuter = true, InteractiveRotate = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotR, ic);
                ReticleDrawing.DrawBrokenRing(dc, cx, cy, g.RingR, g.RingT, oc, g.GapDeg, st.Rotation);
            },
        },
        new()
        {
            Id = "chevroncircle", Label = "Chevron Circle", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawChevron(dc, cx, cy, g, ic);
                ReticleDrawing.DrawBrokenRing(dc, cx, cy, g.RingR, g.RingT, oc, g.GapDeg, 0);
            },
        },
        new()
        {
            Id = "chevronflat", Label = "Chevron Flat", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawChevron(dc, cx, cy, g, ic);
                ReticleDrawing.DrawTicks(dc, cx, cy, new (double, double)[] { (-1, 0), (1, 0) }, oc, g.TickLen, g.TickT, g.TickGap);
            },
        },
        new()
        {
            Id = "tripledot", Label = "Triple Dot", HasInner = true, HasOuter = false,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                double r0 = g.DotR, r1 = g.DotR * 0.68, r2 = g.DotR * 0.42, gap = g.S * 0.42;
                double y0 = cy, y1 = y0 + r0 + gap + r1, y2 = y1 + r1 + gap + r2;
                ReticleDrawing.DrawDot(dc, cx, y0, r0, ic);
                ReticleDrawing.DrawDot(dc, cx, y1, r1, ic);
                ReticleDrawing.DrawDot(dc, cx, y2, r2, ic);
            },
        },
        new()
        {
            Id = "plus", Label = "Plus", HasInner = true, HasOuter = false,
            Draw = (dc, cx, cy, g, st, ic, oc) => ReticleDrawing.DrawPlusSolid(dc, cx, cy, g.PlusArmLen, g.PlusArmT, ic),
        },
        new()
        {
            Id = "dotcirclecross", Label = "Dot Circle Crosshair", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotR, ic);
                ReticleDrawing.DrawFullRing(dc, cx, cy, g.RingR, g.RingT, oc);
                ReticleDrawing.DrawSpokes(dc, cx, cy, g.RingR, g.RingR + g.RingT / 2 + g.S * 1.1, g.TickT, oc);
            },
        },
        new()
        {
            Id = "dotcircle", Label = "Dot Circle", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotRSmall, ic);
                ReticleDrawing.DrawFullRing(dc, cx, cy, g.RingR, g.RingT, oc);
            },
        },
        new()
        {
            Id = "dotflat", Label = "Dot Flat", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotR, ic);
                ReticleDrawing.DrawTicks(dc, cx, cy, new (double, double)[] { (-1, 0), (1, 0) }, oc, g.TickLen, g.TickT, g.TickGap);
            },
        },
        new()
        {
            Id = "hitmarker", Label = "Hit Marker", HasInner = false, HasOuter = true, InteractivePulse = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                double glowT = st.Down ? (Math.Sin(st.TimeMs / 110.0) * 0.5 + 0.5) : 0;
                var c = ReticleDrawing.LerpColor(oc, Glow, glowT);
                if (glowT > 0.05)
                {
                    // poor-man's glow: a wider, faded pass behind the real stroke,
                    // standing in for the mockup's ctx.shadowBlur (DrawingContext
                    // has no per-primitive shadow blur to draw directly against)
                    var glowColor = Color.FromArgb((byte)(140 * glowT), Glow.R, Glow.G, Glow.B);
                    ReticleDrawing.DrawDiagonalArrows(dc, cx, cy, g.RingR * 0.6, g.HitArrowSize, g.HitArrowT * (1 + 1.6 * glowT), glowColor);
                }
                ReticleDrawing.DrawDiagonalArrows(dc, cx, cy, g.RingR * 0.6, g.HitArrowSize, g.HitArrowT, c);
            },
        },
        new()
        {
            Id = "crosscircle", Label = "Cross Circle", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawFullRing(dc, cx, cy, g.RingR, g.RingT, oc);
                ReticleDrawing.DrawCrossLines(dc, cx, cy, g.RingR + g.S * 1.1, g.CrossLineT, ic);
            },
        },
        new()
        {
            Id = "cornerbrackets", Label = "Corner Brackets", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotR * 0.7, ic);
                ReticleDrawing.DrawCornerBrackets(dc, cx, cy, g.CornerHalf, g.CornerArmLen, g.TickT, oc);
            },
        },
        new()
        {
            Id = "diamond", Label = "Diamond", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotRSmall, ic);
                ReticleDrawing.DrawDiamond(dc, cx, cy, g.RingR * 0.92, g.RingT, oc);
            },
        },
        new()
        {
            Id = "miltick", Label = "Mil-Ticks Cross", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
                ReticleDrawing.DrawMilTicksSplit(dc, cx, cy, g.MilArmLen, g.MilArmT, g.MilHashT, ic, oc, g.MilSpacing, g.MilHashLen),
        },
        new()
        {
            Id = "bracketdot", Label = "Bracket Dot", HasInner = true, HasOuter = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotRSmall, ic);
                ReticleDrawing.DrawArcBrackets(dc, cx, cy, g.RingR * 0.85, g.RingT, oc, 70);
            },
        },
        new()
        {
            Id = "colorcycle", Label = "Party Dot", HasInner = false, HasOuter = false, AlwaysAnimate = true, NoColor = true,
            Draw = (dc, cx, cy, g, st, ic, oc) =>
            {
                double hue = (st.TimeMs / 25.0) % 360;
                ReticleDrawing.DrawDot(dc, cx, cy, g.DotR * 1.15, ReticleDrawing.HueToPartyColor(hue));
            },
        },
        new()
        {
            Id = "duck", Label = "Bass's Folly", HasInner = true, HasOuter = false, QuackSound = true,
            Draw = (dc, cx, cy, g, st, ic, oc) => ReticleDrawing.DrawBassFolly(dc, cx, cy, g.DotR, ic),
        },
    };

    public static ReticleDefinition ById(string id) =>
        All.FirstOrDefault(r => r.Id == id) ?? All[0];

    public static int IndexOf(string id)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Id == id) return i;
        return 0;
    }
}
