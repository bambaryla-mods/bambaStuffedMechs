using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Single load-time setup: resolves the registry, injects comps into mechanoid race defs,
    /// and patches vanilla StatDefs with material StatParts. Later tasks add weapon-clone and
    /// recipe-variant generation plus def patches here — one StaticConstructorOnStartup so
    /// ordering is explicit (plan Ruling on single setup class).</summary>
    [StaticConstructorOnStartup]
    public static class BSMR_ModSetup
    {
        static BSMR_ModSetup()
        {
            MaterialRegistry.ResolveAll();
            InjectMaterialComps();
            PatchStatDefs();
        }

        private static void InjectMaterialComps()
        {
            int injected = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                if (def.race == null || !def.race.IsMechanoid) continue;
                if (def.comps != null && def.comps.Any(c => c is CompProperties_BSMR_Material)) continue;
                def.comps ??= new List<CompProperties>();
                def.comps.Add(new CompProperties_BSMR_Material());
                injected++;
            }
            Log.Message($"[BSMR] Material comp injected into {injected} mechanoid race defs.");
        }

        private static void PatchStatDefs()
        {
            Patch(StatDefOf.ArmorRating_Sharp, (m, a) => m.ArmorSharpRatio(a));
            Patch(StatDefOf.ArmorRating_Blunt, (m, a) => m.ArmorBluntRatio(a));
            Patch(StatDefOf.ArmorRating_Heat, (m, a) => m.ArmorHeatRatio(a));
            Patch(StatDefOf.MoveSpeed, (m, a) => m.SpeedRatio(a));
            Patch(StatDefOf.MeleeDamageFactor, (m, a) => m.MeleeDamageRatio(a));
            Patch(StatDefOf.Flammability, (m, a) => m.FlammabilityOffset(a), additive: true);
            Patch(StatDefOf.MarketValue, (m, a) => m.MarketValueRatio(a));
        }

        private static void Patch(StatDef stat, System.Func<BSMR_MaterialInfo, BSMR_MaterialInfo, float> selector, bool additive = false)
        {
            stat.parts ??= new List<StatPart>();
            stat.parts.Add(new BSMR_StatPart(selector, additive));
            BSMR_StatParts.PatchedStats.Add(stat);
        }
    }
}
