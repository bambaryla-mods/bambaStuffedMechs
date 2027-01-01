using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>One handwritten whitelist entry: a stuff ThingDef plus the raid-point threshold at which
    /// enemy mechs may start rolling it. Custom def class — XML must use the namespace-qualified node name.</summary>
    public class BSMR_MaterialDef : Def
    {
        public ThingDef stuff;
        public float unlockPoints;
    }

    /// <summary>A whitelist material with its ABSOLUTE stuff stats, read at load from whatever the loaded
    /// game defines (vanilla or Combat Extended). All ratios are computed later against a per-recipe anchor.</summary>
    public class BSMR_MaterialInfo
    {
        public BSMR_MaterialDef def;
        public ThingDef Stuff => def.stuff;

        public float UnlockPoints;

        // Absolute values.
        public float HpFactor = 1f;             // stuffProps.statFactors[MaxHitPoints]
        public float ArmorSharp;                // StuffPower_Armor_Sharp
        public float ArmorBlunt;
        public float ArmorHeat;
        public float SharpDamageMult = 1f;       // statBases[SharpDamageMultiplier], default 1
        public float FlammabilityFactor = 1f;   // stuffProps.statFactors[Flammability]
        public float MarketValueFactor = 1f;
        public float Mass = 1f;                 // statBases[Mass]
        public float Commonality = 1f;

        public Color Color => Stuff.stuffProps != null ? Stuff.stuffProps.color : Color.white;
        public string Adjective => Stuff.stuffProps != null && !Stuff.stuffProps.stuffAdjective.NullOrEmpty()
            ? Stuff.stuffProps.stuffAdjective
            : Stuff.label;

        // Ratios against an anchor material (per-recipe anchor, Ruling 13).
        public float HpRatio(BSMR_MaterialInfo anchor) => SafeDiv(HpFactor, anchor.HpFactor);
        public float ArmorSharpRatio(BSMR_MaterialInfo anchor) => SafeDiv(ArmorSharp, anchor.ArmorSharp);
        public float ArmorBluntRatio(BSMR_MaterialInfo anchor) => SafeDiv(ArmorBlunt, anchor.ArmorBlunt);
        public float ArmorHeatRatio(BSMR_MaterialInfo anchor) => SafeDiv(ArmorHeat, anchor.ArmorHeat);
        public float MeleeDamageRatio(BSMR_MaterialInfo anchor) => SafeDiv(SharpDamageMult, anchor.SharpDamageMult);
        public float MarketValueRatio(BSMR_MaterialInfo anchor) => SafeDiv(MarketValueFactor, anchor.MarketValueFactor);
        public float SpeedRatio(BSMR_MaterialInfo anchor)
        {
            float m = Mathf.Max(Mass, 0.01f);
            float a = Mathf.Max(anchor.Mass, 0.01f);
            return Mathf.Pow(a / m, Tuning.MassSpeedExponent);
        }

        /// <summary>Flammability is an offset (mech base armor/flam bases can be 0; Ruling 4).</summary>
        public float FlammabilityOffset(BSMR_MaterialInfo anchor) => FlammabilityFactor - anchor.FlammabilityFactor;

        /// <summary>Enemy combat-power factor: 0.5 * hp + 0.5 * armorSharp ratios, clamped (plan Task 5).</summary>
        public float CombatPowerFactor(BSMR_MaterialInfo anchor)
        {
            float f = 0.5f * HpRatio(anchor) + 0.5f * ArmorSharpRatio(anchor);
            return Mathf.Clamp(f, Tuning.MinCombatPowerFactor, Tuning.MaxCombatPowerFactor);
        }

        private static float SafeDiv(float v, float d) => Mathf.Abs(d) < 0.0001f ? 1f : v / d;
    }

    /// <summary>Resolves the whitelist and computes material stats. All lookups null-safe:
    /// a whitelist entry whose stuff def is missing (mod removed) is skipped with a warning.</summary>
    public static class MaterialRegistry
    {
        public static List<BSMR_MaterialInfo> All = new List<BSMR_MaterialInfo>();

        private static Dictionary<ThingDef, BSMR_MaterialInfo> byStuff;

        public static BSMR_MaterialInfo Steel { get; private set; }

        public static void ResolveAll()
        {
            All.Clear();
            byStuff = new Dictionary<ThingDef, BSMR_MaterialInfo>();
            foreach (BSMR_MaterialDef def in DefDatabase<BSMR_MaterialDef>.AllDefs)
            {
                if (def.stuff == null || def.stuff.stuffProps == null)
                {
                    // Expected for MayRequire entries whose defining mod is not loaded.
                    Log.Message($"[BSMR] Whitelist entry {def.defName} has no valid stuff — skipped (missing mod, or a broken reference logged above).");
                    continue;
                }
                var info = new BSMR_MaterialInfo { def = def, UnlockPoints = def.unlockPoints };
                ReadStats(info);
                if (byStuff.ContainsKey(def.stuff))
                {
                    Log.Warning($"[BSMR] Stuff {def.stuff.defName} appears twice in the whitelist — second entry skipped.");
                    continue;
                }
                byStuff[def.stuff] = info;
                All.Add(info);
                if (def.stuff == ThingDefOf.Steel)
                    Steel = info;
            }
            if (Steel == null)
                Log.Error("[BSMR] Steel is not in the material whitelist — it is the calibration anchor and must be present.");
            Log.Message("[BSMR] Resolved materials: " + string.Join(", ", All.Select(m => m.Stuff.defName)));
        }

        public static BSMR_MaterialInfo For(ThingDef stuff)
        {
            if (stuff == null || byStuff == null) return null;
            return byStuff.TryGetValue(stuff);
        }

        public static bool IsWhitelisted(ThingDef stuff) => For(stuff) != null;

        /// <summary>The anchor material for a pawn kind: the dominant stuff by count of its base gestation
        /// recipe (tie -> first listed), steel fallback (Ruling 13).</summary>
        public static BSMR_MaterialInfo AnchorFor(ThingDef mechRaceDef)
        {
            RecipeDef recipe = GestationRecipeFor(mechRaceDef);
            if (recipe != null)
            {
                BSMR_MaterialInfo best = null;
                float bestCount = -1f;
                foreach (IngredientCount ic in recipe.ingredients)
                {
                    if (!IsStuffLine(ic, out BSMR_MaterialInfo lineMaterial)) continue;
                    if (ic.GetBaseCount() > bestCount)
                    {
                        bestCount = ic.GetBaseCount();
                        best = lineMaterial;
                    }
                }
                if (best != null) return best;
            }
            return Steel;
        }

        /// <summary>The base gestation recipe producing this mech (products contain the pawn def).
        /// Vanilla gestation recipes attach to the gestator via the building's recipes list, NOT
        /// recipeUsers — so no recipeUsers gate here. Our generated variants are excluded.</summary>
        public static RecipeDef GestationRecipeFor(ThingDef mechRaceDef)
        {
            foreach (RecipeDef r in DefDatabase<RecipeDef>.AllDefs)
            {
                if (r.gestationCycles <= 0 || r.products == null) continue;
                if (r is BSMR_RecipeDefGestation) continue;
                if (r.products.Any(p => p.thingDef == mechRaceDef)) return r;
            }
            return null;
        }

        /// <summary>An ingredient line is a "stuff line" iff exactly whitelisted stuffs pass its filter
        /// and nothing else does. Single-material filters from vanilla recipes qualify (Steel, Plasteel).</summary>
        public static bool IsStuffLine(IngredientCount ic, out BSMR_MaterialInfo material)
        {
            material = null;
            int allowed = 0;
            foreach (BSMR_MaterialInfo m in All)
            {
                if (ic.filter.Allows(m.Stuff)) { allowed++; material = m; }
            }
            if (allowed == 0) return false;
            if (allowed > 1) { material = null; return false; } // category-style filter: not a 1:1 stuff line
            foreach (ThingDef td in DefDatabase<ThingDef>.AllDefs)
            {
                if (!td.IsStuff || !ic.filter.Allows(td)) continue;
                if (!IsWhitelisted(td)) { material = null; return false; } // allows a non-whitelisted stuff
            }
            return true;
        }

        /// <summary>Total stuff count of a gestation recipe's stuff lines (for corpse yields, Ruling 7).</summary>
        public static float TotalStuffCount(RecipeDef recipe)
        {
            if (recipe == null) return 0f;
            float total = 0f;
            foreach (IngredientCount ic in recipe.ingredients)
                if (IsStuffLine(ic, out _)) total += ic.GetBaseCount();
            return total;
        }

        private static void ReadStats(BSMR_MaterialInfo info)
        {
            ThingDef s = info.Stuff;
            info.HpFactor = GetFactor(s, StatDefOf.MaxHitPoints, 1f);
            info.FlammabilityFactor = GetFactor(s, StatDefOf.Flammability, 1f);
            info.MarketValueFactor = s.GetStatValueAbstract(StatDefOf.MarketValue); // per-unit stuff price (final-review I2: statBases, not statFactors)
            info.ArmorSharp = s.GetStatValueAbstract(StatDefOf.StuffPower_Armor_Sharp);
            info.ArmorBlunt = s.GetStatValueAbstract(StatDefOf.StuffPower_Armor_Blunt);
            info.ArmorHeat = s.GetStatValueAbstract(StatDefOf.StuffPower_Armor_Heat);
            info.SharpDamageMult = s.GetStatValueAbstract(StatDefOf.SharpDamageMultiplier);
            info.Mass = s.GetStatValueAbstract(StatDefOf.Mass);
            info.Commonality = s.stuffProps.commonality > 0f ? s.stuffProps.commonality : 1f;
        }

        private static float GetFactor(ThingDef stuff, StatDef stat, float defaultValue)
        {
            if (stuff.stuffProps?.statFactors != null)
            {
                foreach (StatModifier sm in stuff.stuffProps.statFactors)
                    if (sm.stat == stat) return sm.value;
            }
            return defaultValue;
        }
    }
}
