using System.Reflection;
using RimWorld;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Combat Extended compatibility, by reflection (no assembly reference — the mod loads
    /// fine without CE). CE's CompArmorDurability gives each mech a damage-absorbing armor durability
    /// pool; its max comes from the shared def-level props, so every material variant of a race would
    /// share one pool. The per-pawn field curDurability is public and saved, so the material scales
    /// the pool by setting it relative to the def max (plasteel 2.8x, wood 0.65x).
    /// Quirk (ledgered): the pool refills when a material is (re)applied; under CE the pool and the
    /// frame-hediff health scaling stack multiplicatively — tune via Tuning if it feels too strong.</summary>
    internal static class BSMR_CECompat
    {
        public static void ApplyArmorDurability(Pawn pawn, BSMR_CompMaterial comp)
        {
            if (pawn == null || comp == null || !comp.Active) return;
            ThingComp ceComp = null;
            foreach (ThingComp c in pawn.AllComps)
            {
                if (c.GetType().Name == "CompArmorDurability") { ceComp = c; break; }
            }
            if (ceComp == null) return; // CE not present or this race has no durability pool

            PropertyInfo maxProp = ceComp.GetType().GetProperty("maxDurability");
            FieldInfo curField = ceComp.GetType().GetField("curDurability", BindingFlags.Public | BindingFlags.Instance);
            if (maxProp == null || curField == null) return;
            float max = (float)maxProp.GetValue(ceComp);
            if (max <= 0f) return;
            curField.SetValue(ceComp, max * comp.Material.HpRatio(comp.Anchor));
        }
    }
}
