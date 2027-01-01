using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>The mech body render node: tints the drawn body toward the material's stuff color.
    /// Patched into the "Misc" render tree's Body node at load; no-ops for pawns without a
    /// material comp (drones and any non-mech Misc users).
    /// Tinting must happen in GraphicFor, NOT ColorFor: PawnRenderNode_AnimalPart.GraphicFor
    /// overrides the base and never consults ColorFor (verified against decompiled 1.7 source).</summary>
    public class BSMR_PawnRenderNode_MechBody : PawnRenderNode_AnimalPart
    {
        public BSMR_PawnRenderNode_MechBody(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree)
        {
        }

        public override Graphic GraphicFor(Pawn pawn)
        {
            Graphic graphic = base.GraphicFor(pawn);
            if (graphic == null) return null;
            BSMR_CompMaterial comp = pawn.GetComp<BSMR_CompMaterial>();
            if (comp == null || !comp.Active || comp.Material.Stuff.stuffProps == null) return graphic;
            Color tinted = Color.Lerp(graphic.Color, comp.Material.Color, Tuning.TintBlend);
            if (tinted == graphic.Color) return graphic;
            return graphic.GetColoredVersion(graphic.Shader, tinted, graphic.ColorTwo);
        }
    }
}
