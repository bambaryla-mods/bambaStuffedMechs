using System.Linq;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Single load-time setup: resolves the registry, injects comps into mechanoid race defs.
    /// Later tasks add weapon-clone and recipe-variant generation plus def patches here — one
    /// StaticConstructorOnStartup so ordering is explicit (plan Ruling on single setup class).</summary>
    [StaticConstructorOnStartup]
    public static class BSMR_ModSetup
    {
        static BSMR_ModSetup()
        {
            MaterialRegistry.ResolveAll();
            InjectMaterialComps();
        }

        private static void InjectMaterialComps()
        {
            int injected = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                if (def.race == null || !def.race.IsMechanoid) continue;
                if (def.comps != null && def.comps.Any(c => c is CompProperties_BSMR_Material)) continue;
                def.comps ??= new System.Collections.Generic.List<CompProperties>();
                def.comps.Add(new CompProperties_BSMR_Material());
                injected++;
            }
            Log.Message($"[BSMR] Material comp injected into {injected} mechanoid race defs.");
        }
    }
}
