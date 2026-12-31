using Verse;
using UnityEngine;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>The mech body render node: tints the drawn body toward the material's stuff color.
    /// Patched into the "Misc" render tree's Body node at load; no-ops for pawns without a
    /// material comp (drones and any non-mech Misc users).</summary>
    public class BSMR_PawnRenderNode_MechBody : PawnRenderNode_AnimalPart
    {
        public BSMR_PawnRenderNode_MechBody(Pawn pawn, PawnRenderNodeProperties props, PawnRenderTree tree)
            : base(pawn, props, tree)
        {
        }

        public override Color ColorFor(Pawn pawn)
        {
            Color color = base.ColorFor(pawn);
            BSMR_CompMaterial comp = pawn.GetComp<BSMR_CompMaterial>();
            if (comp == null || !comp.Active) return color;
            if (comp.Material.Stuff.stuffProps == null) return color;
            return Color.Lerp(color, comp.Material.Color, Tuning.TintBlend);
        }
    }
}
