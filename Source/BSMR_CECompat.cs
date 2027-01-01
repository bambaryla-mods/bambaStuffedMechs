using System.Reflection;
using RimWorld;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    public enum BSMR_CEPoolPolicy
    {
        /// <summary>Fresh material application: set the pool to the new (scaled) max.</summary>
        Fill,
        /// <summary>Old save backfill: the saved current value was measured against the vanilla max —
        /// carry its fraction over to the scaled max.</summary>
        RescaleFromDef,
        /// <summary>Re-attach scaled props after a load without touching the saved pool.</summary>
        Keep
    }

    /// <summary>Combat Extended compatibility, by reflection (no assembly reference — the mod loads
    /// fine without CE). CE's CompArmorDurability gives each mech a damage-absorbing armor durability
    /// pool whose max comes from the shared def-level props — so every material variant of a race
    /// would share one pool. Fix: each ThingComp instance has its own `props` field, so we hand the
    /// pawn a shallow clone of the def props with Durability/RegenValue/RepairValue scaled by the
    /// material's HpRatio (vs the pawn kind's anchor). curDurability is public and saved, so the
    /// pool itself persists. Props are not saved, so they are re-cloned on every load.
    /// Quirks (ledgered): (re)applying a material refills the pool; under CE the pool and the
    /// frame-hediff health scaling stack multiplicatively — tune via Tuning if it feels too strong.</summary>
    internal static class BSMR_CECompat
    {
        private static readonly FieldInfo PropsField = typeof(ThingComp).GetField("props");

        public static void ApplyArmorDurability(Pawn pawn, BSMR_CompMaterial comp, BSMR_CEPoolPolicy policy)
        {
            if (pawn == null || comp == null || !comp.Active || PropsField == null) return;
            ThingComp ceComp = null;
            foreach (ThingComp c in pawn.AllComps)
            {
                if (c.GetType().Name == "CompArmorDurability") { ceComp = c; break; }
            }
            if (ceComp == null) return; // CE not present or this race has no durability pool

            // The def-level props are always the original shared values, even after we clone.
            CompProperties defProps = null;
            foreach (CompProperties p in pawn.def.comps)
            {
                if (p.GetType().Name == "CompProperties_ArmorDurability") { defProps = p; break; }
            }
            if (defProps == null) return;
            System.Type propsType = defProps.GetType();
            FieldInfo durField = propsType.GetField("Durability");
            FieldInfo curField = ceComp.GetType().GetField("curDurability", BindingFlags.Public | BindingFlags.Instance);
            if (durField == null || curField == null) return;

            float origMax = (float)durField.GetValue(defProps);
            if (origMax <= 0f) return;
            float ratio = comp.Material.HpRatio(comp.Anchor);
            float newMax = origMax * ratio;

            // Shallow-clone the props (all public instance fields up the hierarchy) and scale the
            // pool + its regen/repair rates so percentage regen/repair speed stays material-neutral.
            object clone = System.Activator.CreateInstance(propsType);
            for (System.Type t = propsType; t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
                    f.SetValue(clone, f.GetValue(defProps));
            }
            durField.SetValue(clone, newMax);
            ScaleField(clone, propsType, "RegenValue", ratio);
            ScaleField(clone, propsType, "RepairValue", ratio);
            PropsField.SetValue(ceComp, clone);

            float cur = (float)curField.GetValue(ceComp);
            switch (policy)
            {
                case BSMR_CEPoolPolicy.Fill:
                    curField.SetValue(ceComp, newMax);
                    break;
                case BSMR_CEPoolPolicy.RescaleFromDef:
                    curField.SetValue(ceComp, cur / origMax * newMax);
                    break;
                case BSMR_CEPoolPolicy.Keep:
                    break; // saved curDurability was already measured against the scaled max
            }
        }

        private static void ScaleField(object props, System.Type propsType, string fieldName, float ratio)
        {
            FieldInfo f = propsType.GetField(fieldName);
            if (f != null && f.FieldType == typeof(float))
                f.SetValue(props, (float)f.GetValue(props) * ratio);
        }
    }
}
