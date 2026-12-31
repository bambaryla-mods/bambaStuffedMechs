using System;
using RimWorld;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Applies a material ratio to a vanilla StatDef for comp-bearing mechs; a no-op for
    /// everything else (the "Misc" of the mod: pawns without the comp, items, abstract requests).
    /// The selector receives (material, anchor) so ratios are per-recipe-anchored (Ruling 13).</summary>
    public class BSMR_StatPart : StatPart
    {
        private readonly Func<BSMR_MaterialInfo, BSMR_MaterialInfo, float> selector;
        private readonly bool additive;

        public BSMR_StatPart(Func<BSMR_MaterialInfo, BSMR_MaterialInfo, float> selector, bool additive = false)
        {
            this.selector = selector;
            this.additive = additive;
            priority = 100f;
        }

        public override void TransformValue(StatRequest req, ref float val)
        {
            BSMR_CompMaterial comp = Comp(req);
            if (comp == null || !comp.Active) return;
            float f = selector(comp.Material, comp.Anchor);
            if (additive)
            {
                val += f;
                if (val < 0f) val = 0f; // Review Focus 9: clamp regardless of StatDef minValue
            }
            else
            {
                val *= f;
            }
        }

        public override string ExplanationPart(StatRequest req)
        {
            BSMR_CompMaterial comp = Comp(req);
            if (comp == null || !comp.Active) return null;
            float f = selector(comp.Material, comp.Anchor);
            if (Math.Abs(f - 1f) < 0.001f) return null;
            return "BSMR_StatPartExplain".Translate(comp.Material.Adjective, f.ToStringPercent());
        }

        private static BSMR_CompMaterial Comp(StatRequest req)
        {
            return req.Thing is Pawn p ? p.GetComp<BSMR_CompMaterial>() : null;
        }
    }
}
