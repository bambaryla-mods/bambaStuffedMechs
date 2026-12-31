using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Replaces the thingClass of every mechanoid corpse def at load. For mechs with a
    /// non-anchor material and a gestation recipe, the vanilla stuff yields (steel/plasteel lines from
    /// the race def's butcherProducts) are replaced by Tuning.CorpseReturnFraction of the recipe's
    /// total stuff count in the mech's real material, scaled by butchery efficiency and difficulty
    /// yield like the vanilla line (Ruling 7). Everything else shreds exactly as vanilla.</summary>
    public class BSMR_Corpse : Corpse
    {
        public override IEnumerable<Thing> ButcherProducts(Pawn butcher, float efficiency)
        {
            BSMR_CompMaterial comp = InnerPawn?.GetComp<BSMR_CompMaterial>();
            if (comp == null || !comp.Active)
            {
                foreach (Thing t in base.ButcherProducts(butcher, efficiency))
                    yield return t;
                yield break;
            }
            RecipeDef recipe = MaterialRegistry.GestationRecipeFor(InnerPawn.def);
            float totalStuff = MaterialRegistry.TotalStuffCount(recipe);
            if (totalStuff <= 0f)
            {
                // Kinds without a gestation recipe (bosses, some modded mechs) shred vanilla (Ruling 7).
                foreach (Thing t in base.ButcherProducts(butcher, efficiency))
                    yield return t;
                yield break;
            }
            foreach (Thing t in base.ButcherProducts(butcher, efficiency))
            {
                if (MaterialRegistry.IsWhitelisted(t.def)) continue; // drop the vanilla stuff lines
                yield return t;
            }
            float yieldCount = Tuning.CorpseReturnFraction * totalStuff * efficiency
                * Find.Storyteller.difficulty.butcherYieldFactor;
            int count = Mathf.RoundToInt(yieldCount);
            if (count > 0)
            {
                Thing thing = ThingMaker.MakeThing(comp.Material.Stuff);
                thing.stackCount = count;
                yield return thing;
            }
        }
    }
}
