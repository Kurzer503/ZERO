using System.Windows;
using System.Windows.Media;

namespace ZERO.Rendering;

/// <summary>
/// Direct port of the drawing primitives from reticle_gallery.html /
/// control_panel_editor_mockup.html (drawDot, drawChevron, drawTicks, ...)
/// from HTML5 Canvas 2D calls to WPF DrawingContext calls. The coordinate
/// math is unchanged - both Canvas and WPF's DrawingContext use a top-left
/// origin with y increasing downward, so every angle/offset formula from the
/// mockup carries over exactly as-is.
/// </summary>
public static class ReticleDrawing
{
    // ---------- color helpers ----------

    public static Color HexToColor(string hex)
    {
        hex = hex.TrimStart('#');
        byte r = Convert.ToByte(hex.Substring(0, 2), 16);
        byte g = Convert.ToByte(hex.Substring(2, 2), 16);
        byte b = Convert.ToByte(hex.Substring(4, 2), 16);
        return Color.FromRgb(r, g, b);
    }

    public static Color LerpColor(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromRgb(
            (byte)Math.Round(a.R + (b.R - a.R) * t),
            (byte)Math.Round(a.G + (b.G - a.G) * t),
            (byte)Math.Round(a.B + (b.B - a.B) * t));
    }

    /// <summary>hue in [0,360), fixed 100% saturation / 55% lightness - matches
    /// the mockup's Party Dot: `hsl(${hue},100%,55%)`.</summary>
    public static Color HueToPartyColor(double hue) => HslToColor(hue, 1.0, 0.55);

    private static Color HslToColor(double h, double s, double l)
    {
        h = ((h % 360) + 360) % 360;
        double c = (1 - Math.Abs(2 * l - 1)) * s;
        double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
        double m = l - c / 2;
        double r1, g1, b1;
        if (h < 60) { r1 = c; g1 = x; b1 = 0; }
        else if (h < 120) { r1 = x; g1 = c; b1 = 0; }
        else if (h < 180) { r1 = 0; g1 = c; b1 = x; }
        else if (h < 240) { r1 = 0; g1 = x; b1 = c; }
        else if (h < 300) { r1 = x; g1 = 0; b1 = c; }
        else { r1 = c; g1 = 0; b1 = x; }
        return Color.FromRgb(
            (byte)Math.Round((r1 + m) * 255),
            (byte)Math.Round((g1 + m) * 255),
            (byte)Math.Round((b1 + m) * 255));
    }

    // ---------- arc helper (WPF has no direct canvas-style ctx.arc) ----------

    private static StreamGeometry CreateArcGeometry(double cx, double cy, double r, double startRad, double endRad)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            var startPt = new Point(cx + r * Math.Cos(startRad), cy + r * Math.Sin(startRad));
            var endPt = new Point(cx + r * Math.Cos(endRad), cy + r * Math.Sin(endRad));
            double sweep = endRad - startRad;
            bool isLargeArc = Math.Abs(sweep) > Math.PI;
            ctx.BeginFigure(startPt, false, false);
            ctx.ArcTo(endPt, new Size(r, r), 0, isLargeArc, SweepDirection.Clockwise, true, false);
        }
        geo.Freeze();
        return geo;
    }

    // ---------- primitives ----------

    public static void DrawDot(DrawingContext dc, double cx, double cy, double r, Color color)
    {
        if (r <= 0) return;
        dc.DrawEllipse(new SolidColorBrush(color), null, new Point(cx, cy), r, r);
    }

    public static void DrawChevron(DrawingContext dc, double cx, double cy, in ReticleGeometry g, Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), g.ChevT) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawLine(pen, new Point(cx, cy), new Point(cx - g.ChevHW, cy + g.ChevH));
        dc.DrawLine(pen, new Point(cx, cy), new Point(cx + g.ChevHW, cy + g.ChevH));
    }

    public static void DrawTicks(DrawingContext dc, double cx, double cy, (double dx, double dy)[] dirs, Color color, double len, double t, double gap)
    {
        var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        foreach (var (dx, dy) in dirs)
        {
            dc.DrawLine(pen,
                new Point(cx + dx * gap, cy + dy * gap),
                new Point(cx + dx * (gap + len), cy + dy * (gap + len)));
        }
    }

    public static void DrawFullRing(DrawingContext dc, double cx, double cy, double r, double t, Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), t);
        dc.DrawEllipse(null, pen, new Point(cx, cy), r, r);
    }

    public static void DrawBrokenRing(DrawingContext dc, double cx, double cy, double r, double t, Color color, double gapDeg, double rotDeg)
    {
        double gapRad = gapDeg * Math.PI / 180, rot = rotDeg * Math.PI / 180;
        double gapCenter = Math.PI / 2 + rot;
        double start = gapCenter + gapRad / 2, end = gapCenter - gapRad / 2 + Math.PI * 2;
        var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, pen, CreateArcGeometry(cx, cy, r, start, end));
    }

    public static void DrawSpokes(DrawingContext dc, double cx, double cy, double innerR, double outerR, double t, Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        (double dx, double dy)[] dirs = { (0, -1), (0, 1), (-1, 0), (1, 0) };
        foreach (var (dx, dy) in dirs)
        {
            dc.DrawLine(pen, new Point(cx + dx * innerR, cy + dy * innerR), new Point(cx + dx * outerR, cy + dy * outerR));
        }
    }

    public static void DrawPlusSolid(DrawingContext dc, double cx, double cy, double armLen, double armT, Color color)
    {
        var brush = new SolidColorBrush(color);
        dc.DrawRectangle(brush, null, new Rect(cx - armT / 2, cy - armLen, armT, armLen * 2));
        dc.DrawRectangle(brush, null, new Rect(cx - armLen, cy - armT / 2, armLen * 2, armT));
    }

    public static void DrawDiamond(DrawingContext dc, double cx, double cy, double r, double t, Color color)
    {
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(new Point(cx, cy - r), false, true);
            ctx.LineTo(new Point(cx + r, cy), true, false);
            ctx.LineTo(new Point(cx, cy + r), true, false);
            ctx.LineTo(new Point(cx - r, cy), true, false);
        }
        geo.Freeze();
        var pen = new Pen(new SolidColorBrush(color), t) { LineJoin = PenLineJoin.Round };
        dc.DrawGeometry(null, pen, geo);
    }

    public static void DrawCornerBrackets(DrawingContext dc, double cx, double cy, double half, double armLen, double t, Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        (double sx, double sy)[] corners = { (-1, -1), (1, -1), (-1, 1), (1, 1) };
        foreach (var (sx, sy) in corners)
        {
            double x = cx + sx * half, y = cy + sy * half;
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(x - sx * armLen, y), false, false);
                ctx.LineTo(new Point(x, y), true, false);
                ctx.LineTo(new Point(x, y - sy * armLen), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }
    }

    public static void DrawMilTicksSplit(DrawingContext dc, double cx, double cy, double armLen, double armT, double hashT, Color armColor, Color hashColor, double spacing, double hashLen)
    {
        var armPen = new Pen(new SolidColorBrush(armColor), armT) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        var hashPen = new Pen(new SolidColorBrush(hashColor), hashT) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        (double dx, double dy)[] dirs = { (0, -1), (0, 1), (-1, 0), (1, 0) };
        foreach (var (dx, dy) in dirs)
        {
            dc.DrawLine(armPen, new Point(cx, cy), new Point(cx + dx * armLen, cy + dy * armLen));
            var (px0, py0) = dx == 0 ? (1.0, 0.0) : (0.0, 1.0); // perpendicular unit vector
            for (double d = spacing; d < armLen; d += spacing)
            {
                double px = cx + dx * d, py = cy + dy * d;
                dc.DrawLine(hashPen,
                    new Point(px - px0 * hashLen / 2, py - py0 * hashLen / 2),
                    new Point(px + px0 * hashLen / 2, py + py0 * hashLen / 2));
            }
        }
    }

    public static void DrawArcBrackets(DrawingContext dc, double cx, double cy, double r, double t, Color color, double spanDeg)
    {
        double span = spanDeg * Math.PI / 180;
        var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.DrawGeometry(null, pen, CreateArcGeometry(cx, cy, r, -span / 2, span / 2));
        dc.DrawGeometry(null, pen, CreateArcGeometry(cx, cy, r, Math.PI - span / 2, Math.PI + span / 2));
    }

    public static void DrawCrossLines(DrawingContext dc, double cx, double cy, double totalLen, double t, Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat };
        (double dx, double dy)[] dirs = { (0, -1), (0, 1), (-1, 0), (1, 0) };
        foreach (var (dx, dy) in dirs)
        {
            dc.DrawLine(pen, new Point(cx, cy), new Point(cx + dx * totalLen, cy + dy * totalLen));
        }
    }

    public static void DrawDiagonalArrows(DrawingContext dc, double cx, double cy, double ringR, double size, double t, Color color)
    {
        var pen = new Pen(new SolidColorBrush(color), t) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        double[] angles = { 45, 135, 225, 315 };
        foreach (var a in angles)
        {
            double rad = a * Math.PI / 180, dx = Math.Cos(rad), dy = Math.Sin(rad);
            double tipR = ringR - size * 0.15, tipX = cx + dx * tipR, tipY = cy + dy * tipR;
            double perpX = -dy, perpY = dx, baseR = tipR + size;
            double bx = cx + dx * baseR, by = cy + dy * baseR;
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(new Point(bx + perpX * size * 0.42, by + perpY * size * 0.42), false, false);
                ctx.LineTo(new Point(tipX, tipY), true, false);
                ctx.LineTo(new Point(bx - perpX * size * 0.42, by - perpY * size * 0.42), true, false);
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
        }
    }

    // traced from Dirk's reference image (classic rubber-duck silhouette),
    // normalized so the larger bounding dimension spans -0.5..0.5 - identical
    // point set to DUCK_PTS in the HTML mockups.
    private static readonly (double x, double y)[] DuckPts =
    {
        (-0.4977,-0.2559), (-0.5000,-0.2160), (-0.4624,-0.1596), (-0.4718,-0.1268), (-0.4577,-0.1009),
        (-0.4085,-0.0798), (-0.3169,-0.0822), (-0.2746,-0.0446), (-0.3756, 0.0469), (-0.4178, 0.1620),
        (-0.4155, 0.2277), (-0.3873, 0.3028), (-0.2840, 0.4014), (-0.1080, 0.4577), ( 0.1455, 0.4507),
        ( 0.3286, 0.3826), ( 0.4108, 0.3122), ( 0.4484, 0.2582), ( 0.4906, 0.1432), ( 0.5000, 0.0469),
        ( 0.4742,-0.0657), ( 0.4225,-0.1385), ( 0.3803,-0.1408), ( 0.3380,-0.0681), ( 0.2559,-0.0164),
        ( 0.1291,-0.0070), ( 0.0235,-0.0329), ( 0.1009,-0.1127), ( 0.1291,-0.2371), ( 0.0939,-0.3474),
        ( 0.0070,-0.4296), (-0.0798,-0.4577), (-0.2066,-0.4413), (-0.3028,-0.3685), (-0.3545,-0.2606),
        (-0.3991,-0.2488), (-0.4718,-0.2723),
    };

    /// <summary>"Bass's Folly" - the duck reticle, named after a friend's gamer tag.</summary>
    public static void DrawBassFolly(DrawingContext dc, double cx, double cy, double r, Color color)
    {
        double scale = r * 3.0; // keeps the same footprint ratio as the mockup
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            var first = DuckPts[0];
            ctx.BeginFigure(new Point(cx + first.x * scale, cy + first.y * scale), true, true);
            var segment = new List<Point>(DuckPts.Length - 1);
            for (int i = 1; i < DuckPts.Length; i++)
            {
                var p = DuckPts[i];
                segment.Add(new Point(cx + p.x * scale, cy + p.y * scale));
            }
            ctx.PolyLineTo(segment, true, false);
        }
        geo.Freeze();
        dc.DrawGeometry(new SolidColorBrush(color), null, geo);
    }
}
