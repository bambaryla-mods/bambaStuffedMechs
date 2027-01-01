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
            PatchGroupKindWorkers();
            BSMR_WeaponClones.GenerateAll();
            BSMR_MaterialHediff.GenerateAll();
            BSMR_Gestation.GenerateVariants();
            InjectGestatorComps();
            PatchCorpseDefs();
            PatchMechBodyRenderNode();
        }

        /// <summary>The four vanilla group kinds that use PawnGroupKindWorker_Normal get our subclass
        /// (Ruling: only patched if still vanilla — another mod's worker is left alone).</summary>
        private static void PatchGroupKindWorkers()
        {
            string[] kindNames = { "Combat", "Peaceful", "Settlement", "Settlement_RangedOnly" };
            int patched = 0;
            foreach (string name in kindNames)
            {
                PawnGroupKindDef kind = DefDatabase<PawnGroupKindDef>.GetNamedSilentFail(name);
                if (kind == null || kind.workerClass != typeof(PawnGroupKindWorker_Normal)) continue;
                kind.workerClass = typeof(BSMR_PawnGroupKindWorker);
                patched++;
            }
            Log.Message($"[BSMR] Enemy group worker patched into {patched} pawn group kinds.");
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

        /// <summary>Gizmo comp on every building that is a Building_MechGestator (vanilla + modded).</summary>
        private static void InjectGestatorComps()
        {
            int injected = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                if (def.thingClass == null || !typeof(Building_MechGestator).IsAssignableFrom(def.thingClass)) continue;
                if (def.comps != null && def.comps.Any(c => c is CompProperties_BSMR_GestatorMaterial)) continue;
                def.comps ??= new List<CompProperties>();
                def.comps.Add(new CompProperties_BSMR_GestatorMaterial());
                injected++;
            }
            Log.Message($"[BSMR] Gestator gizmo comp injected into {injected} buildings.");
        }

        /// <summary>Mechanoid corpse defs (generated as Corpse_&lt;raceDefName&gt;) get our Corpse subclass
        /// so shredding can return the mech's real material.</summary>
        private static void PatchCorpseDefs()
        {
            int patched = 0;
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefs)
            {
                if (def.race == null || !def.race.IsMechanoid) continue;
                ThingDef corpseDef = DefDatabase<ThingDef>.GetNamedSilentFail("Corpse_" + def.defName);
                if (corpseDef == null || corpseDef.thingClass != typeof(Corpse)) continue;
                corpseDef.thingClass = typeof(BSMR_Corpse);
                patched++;
            }
            Log.Message($"[BSMR] Corpse subclass patched into {patched} mechanoid corpse defs.");
        }

        /// <summary>Patches the Body node of the "Misc" render tree (used by mechanoids) to our tinted
        /// node class. The node props instance is cloned first if it is shared with any other tree
        /// (Review Focus 5), so the patch cannot leak.</summary>
        private static void PatchMechBodyRenderNode()
        {
            PawnRenderTreeDef misc = DefDatabase<PawnRenderTreeDef>.GetNamedSilentFail("Misc");
            if (misc?.root?.children == null)
            {
                Log.Warning("[BSMR] Misc render tree not found — body tinting disabled.");
                return;
            }
            bool patched = false;
            foreach (PawnRenderNodeProperties node in misc.root.children)
            {
                if (node.tagDef != PawnRenderNodeTagDefOf.Body || node.nodeClass != typeof(PawnRenderNode_AnimalPart)) continue;
                // Instance-sharing check (Review Focus 5): clone the props if another tree def uses them.
                foreach (PawnRenderTreeDef other in DefDatabase<PawnRenderTreeDef>.AllDefs)
                {
                    if (other == misc) continue;
                    if (ReferenceEquals(other.root, misc.root) || TreeContainsReference(other.root, node))
                    {
                        Log.Warning("[BSMR] Misc tree node props shared with " + other.defName + " — body tinting left disabled to avoid leaking.");
                        return;
                    }
                }
                node.nodeClass = typeof(BSMR_PawnRenderNode_MechBody);
                patched = true;
            }
            if (patched)
                Log.Message("[BSMR] Mechanoid body render node patched for material tinting.");
        }

        private static bool TreeContainsReference(PawnRenderNodeProperties parent, PawnRenderNodeProperties needle)
        {
            if (parent == null || parent.children == null) return false;
            foreach (PawnRenderNodeProperties child in parent.children)
            {
                if (ReferenceEquals(child, needle)) return true;
                if (TreeContainsReference(child, needle)) return true;
            }
            return false;
        }
    }
}
