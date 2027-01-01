using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Durability scaling (Ruling 1, revised): a permanent invisible "material frame" hediff
    /// per material, whose stage carries damageFactors for every damage def, scaling all incoming
    /// damage by 1/HP-ratio. This rides vanilla's own damage-factor path (Pawn.PreApplyDamage ->
    /// health.FactorForDamage -> HediffSet.FactorForDamage); the ThingComp PostPreApplyDamage hook is
    /// never invoked in 1.7's pawn damage chain (verified against decompiled source).
    /// The factor uses the global Steel anchor, like weapon clones (per-kind anchors only differ for
    /// modded non-steel recipes).</summary>
    public static class BSMR_MaterialHediff
    {
        private static readonly Dictionary<ThingDef, HediffDef> frameHediffByStuff = new();

        public static void GenerateAll()
        {
            frameHediffByStuff.Clear();
            BSMR_MaterialInfo anchor = MaterialRegistry.Steel;
            foreach (BSMR_MaterialInfo m in MaterialRegistry.All)
            {
                if (m == anchor) continue;
                float factor = Mathf.Clamp(1f / m.HpRatio(anchor), Tuning.MinDamageFactor, Tuning.MaxDamageFactor);
                var def = new HediffDef
                {
                    defName = $"BSMR_Frame_{m.Stuff.defName}",
                    label = "BSMR_FrameLabel".Translate(m.Adjective),
                    description = "BSMR_FrameDescription".Translate(m.Adjective),
                    hediffClass = typeof(Hediff),
                    isBad = false,
                    stages = new List<HediffStage>()
                };
                var stage = new HediffStage { label = def.label, becomeVisible = false };
                foreach (DamageDef dd in DefDatabase<DamageDef>.AllDefs)
                    stage.damageFactors.Add(new DamageFactor { damageDef = dd, factor = factor });
                def.stages.Add(stage);
                Register(def);
                frameHediffByStuff[m.Stuff] = def;
            }
            Log.Message($"[BSMR] Generated {frameHediffByStuff.Count} material frame hediffs.");
        }

        /// <summary>Idempotent: ensures the pawn carries exactly the frame hediff for its material
        /// (or none for anchor/vanilla mechs). Adding/removing hediffs clears the damage-factor cache.</summary>
        public static void Apply(Pawn pawn, BSMR_CompMaterial comp)
        {
            if (pawn?.health?.hediffSet == null || comp == null) return;
            HediffDef wanted = comp.Active && frameHediffByStuff.TryGetValue(comp.Material.Stuff, out HediffDef def) ? def : null;
            Hediff existing = pawn.health.hediffSet.hediffs.FirstOrDefault(h => frameHediffByStuff.ContainsValue(h.def));
            if (existing != null && existing.def == wanted) return;
            if (existing != null) pawn.health.RemoveHediff(existing);
            if (wanted != null) pawn.health.AddHediff(HediffMaker.MakeHediff(wanted, pawn));
        }

        private static void Register(HediffDef def)
        {
            if (DefDatabase<HediffDef>.GetNamedSilentFail(def.defName) != null)
            {
                Log.Error($"[BSMR] Duplicate generated def name {def.defName} — skipped.");
                return;
            }
            ushort hash = (ushort)(Mathf.Abs(def.defName.GetHashCode()) % 65535);
            while (DefDatabase<HediffDef>.AllDefs.Any(d => d != def && d.shortHash == hash))
                hash++;
            def.shortHash = hash;
            DefDatabase<HediffDef>.Add(def);
        }
    }
}
