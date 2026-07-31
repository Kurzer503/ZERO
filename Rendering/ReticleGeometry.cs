namespace ZERO.Rendering;

/// <summary>
/// Direct port of the BASE proportions table and computeG()/recompute() logic
/// from the confirmed reticle_gallery.html / control_panel_editor_mockup.html
/// mockups. Every number here was tuned and visually confirmed by Dirk in
/// those mockups - do NOT retune any of these without going back through the
/// mockup first, per the project's established design workflow.
/// </summary>
public static class ReticleBase
{
    public const double BaseS = 22.0;
    // the gallery mockup's canvas size that BaseS was originally tuned
    // against - ComputeGeometry rescales BaseS proportionally for whatever
    // render target size it's actually drawing into (preview thumbnail vs.
    // the real overlay window vs. whatever the WPF render surface ends up
    // being), so every reticle keeps identical proportions everywhere.
    public const double BaseCanvas = 220.0;

    public const double RingR = 4.2, RingT = 0.16, GapDeg = 78;
    public const double TickLen = 1.5, TickT = 0.22, TickGap = 1.2;
    public const double DotR = 0.4, DotRSmall = 0.24;
    public const double CrossLineT = 0.11;
    public const double ChevHW = 1.25, ChevH = 1.4, ChevT = 0.26;
    public const double PlusArmLen = 3.2, PlusArmT = 0.3;
    public const double MilArmLen = 4.6, MilArmT = 0.16, MilSpacing = 1.05, MilHashLen = 0.65, MilHashT = 0.16;
    public const double CornerHalf = 3.4, CornerArmLen = 1.3;
    public const double HitArrowSize = 1.2, HitArrowT = 0.22;
}

/// <summary>Resolved geometry for one reticle at a particular Size/Inner/Outer
/// scale and render-target size - the WPF equivalent of the mockup's live
/// `G` object rebuilt by recompute().</summary>
public readonly struct ReticleGeometry
{
    public double S { get; init; }
    public double RingR { get; init; }
    public double RingT { get; init; }
    public double GapDeg { get; init; }
    public double TickLen { get; init; }
    public double TickT { get; init; }
    public double TickGap { get; init; }
    public double DotR { get; init; }
    public double DotRSmall { get; init; }
    public double CrossLineT { get; init; }
    public double ChevHW { get; init; }
    public double ChevH { get; init; }
    public double ChevT { get; init; }
    public double PlusArmLen { get; init; }
    public double PlusArmT { get; init; }
    public double MilArmLen { get; init; }
    public double MilArmT { get; init; }
    public double MilSpacing { get; init; }
    public double MilHashLen { get; init; }
    public double MilHashT { get; init; }
    public double CornerHalf { get; init; }
    public double CornerArmLen { get; init; }
    public double HitArrowSize { get; init; }
    public double HitArrowT { get; init; }

    public static ReticleGeometry Compute(double sizeScale, double innerScale, double outerScale, double canvasSize)
    {
        // scale BaseS proportionally to whatever surface this is being drawn
        // into, so the same reticle keeps the exact same proportions at any
        // preview/overlay size - see the clipping bug this fixed in the
        // Controller+editor mockup (small preview/overlay canvases clipped
        // rings off the edge before this rescale was added).
        double effectiveBaseS = ReticleBase.BaseS * (canvasSize / ReticleBase.BaseCanvas);
        double s = effectiveBaseS * sizeScale;

        return new ReticleGeometry
        {
            S = s,
            RingR = s * ReticleBase.RingR,
            RingT = s * ReticleBase.RingT * outerScale,
            GapDeg = ReticleBase.GapDeg,
            TickLen = s * ReticleBase.TickLen,
            TickT = s * ReticleBase.TickT * outerScale,
            TickGap = s * ReticleBase.TickGap,
            DotR = s * ReticleBase.DotR * innerScale,
            DotRSmall = s * ReticleBase.DotRSmall * innerScale,
            CrossLineT = s * ReticleBase.CrossLineT * innerScale,
            ChevHW = s * ReticleBase.ChevHW,
            ChevH = s * ReticleBase.ChevH,
            ChevT = s * ReticleBase.ChevT * innerScale,
            PlusArmLen = s * ReticleBase.PlusArmLen,
            PlusArmT = s * ReticleBase.PlusArmT * innerScale,
            MilArmLen = s * ReticleBase.MilArmLen,
            MilArmT = s * ReticleBase.MilArmT * innerScale,
            MilSpacing = s * ReticleBase.MilSpacing,
            MilHashLen = s * ReticleBase.MilHashLen,
            MilHashT = s * ReticleBase.MilHashT * outerScale,
            CornerHalf = s * ReticleBase.CornerHalf,
            CornerArmLen = s * ReticleBase.CornerArmLen,
            HitArrowSize = s * ReticleBase.HitArrowSize,
            // matches the mockup: hit marker's arrow thickness rides the
            // same TickT*outerScale line weight as everything else, not its
            // own separate constant
            HitArrowT = s * ReticleBase.TickT * outerScale,
        };
    }
}
