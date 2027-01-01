using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>A generated gestation recipe variant: base recipe with every stuff line swapped 1:1
    /// to the chosen material (Ruling 12). Hidden from the vanilla bill menu (no recipeUsers);
    /// created as bills only by the gestator gizmo.</summary>
    public class BSMR_RecipeDefGestation : RecipeDef
    {
        public ThingDef stuff;
    }

    /// <summary>Load-time generation and lookup of recipe variants.</summary>
    public static class BSMR_Gestation
    {
        /// <summary>base recipe -> (stuff def -> variant)</summary>
        private static readonly Dictionary<RecipeDef, Dictionary<ThingDef, BSMR_RecipeDefGestation>> variants = new();

        public static void GenerateVariants()
        {
            variants.Clear();
            // Vanilla gestation recipes attach to the gestator via the building's recipes list, not
            // recipeUsers (final-review C1) — iterate ALL gestation recipes producing mechs.
            var bases = DefDatabase<RecipeDef>.AllDefs
                .Where(r => r.gestationCycles > 0
                    && r.products != null && r.products.Any(p => p.thingDef?.race?.IsMechanoid == true))
                .ToList();
            int count = 0;
            foreach (RecipeDef baseRecipe in bases)
            {
                var perMaterial = new Dictionary<ThingDef, BSMR_RecipeDefGestation>();
                foreach (BSMR_MaterialInfo material in MaterialRegistry.All)
                {
                    BSMR_RecipeDefGestation variant = CloneRecipe(baseRecipe, material);
                    if (variant == null) continue;
                    perMaterial[material.Stuff] = variant;
                    count++;
                }
                if (perMaterial.Count > 0)
                    variants[baseRecipe] = perMaterial;
            }
            Log.Message($"[BSMR] Generated {count} gestation recipe variants.");
        }

        public static RecipeDef VariantFor(RecipeDef baseRecipe, ThingDef stuff)
        {
            return variants.TryGetValue(baseRecipe, out var perMaterial) && perMaterial.TryGetValue(stuff, out var v)
                ? v
                : null;
        }

        public static IEnumerable<RecipeDef> BaseRecipesFor(ThingDef gestatorDef)
        {
            // ThingDef.AllRecipes = the building's own recipes list + recipes whose recipeUsers
            // contains it — covers the vanilla gestator and modded ones alike (final-review C1).
            return gestatorDef.AllRecipes.Where(r =>
                r.gestationCycles > 0
                && r.products != null && r.products.Any(p => p.thingDef?.race?.IsMechanoid == true));
        }

        private static BSMR_RecipeDefGestation CloneRecipe(RecipeDef source, BSMR_MaterialInfo material)
        {
            // Clone into OUR subclass (final-review C2): a source-typed instance cannot be cast,
            // so copy every RecipeDef-chain field onto a new BSMR_RecipeDefGestation.
            var clone = new BSMR_RecipeDefGestation();
            for (Type t = typeof(RecipeDef); t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                    f.SetValue(clone, f.GetValue(source));
            }
            clone.stuff = material.Stuff;
            clone.defName = $"BSMR_Recipe_{source.defName}_{material.Stuff.defName}";
            clone.label = source.label + " (" + material.Adjective + ")";
            clone.recipeUsers = null; // hidden from the vanilla bill menu
            clone.modContentPack = source.modContentPack;
            var newIngredients = new List<IngredientCount>();
            foreach (IngredientCount ic in source.ingredients)
            {
                if (MaterialRegistry.IsStuffLine(ic, out _))
                {
                    var rebuilt = new IngredientCount();
                    // Final-review I1: recipes count ingredients by VOLUME (IngredientValueGetter_Volume),
                    // and smallVolume stuffs (silver/gold/jade) take 10x their nominal count per unit of
                    // volume. To consume exactly the base COUNT of the material (1:1 swap, Ruling 12),
                    // pre-divide by the material's volume-per-unit.
                    rebuilt.SetBaseCount(ic.GetBaseCount() * material.Stuff.VolumePerUnit);
                    rebuilt.filter.SetAllow(material.Stuff, true);
                    newIngredients.Add(rebuilt);
                }
                else
                {
                    newIngredients.Add(ic);
                }
            }
            clone.ingredients = newIngredients;
            Register(clone);
            return clone;
        }

        private static void Register<T>(T def) where T : Def
        {
            if (DefDatabase<T>.GetNamedSilentFail(def.defName) != null)
            {
                Log.Error($"[BSMR] Duplicate generated def name {def.defName} — skipped.");
                return;
            }
            ushort hash = (ushort)(Mathf.Abs(def.defName.GetHashCode()) % 65535);
            while (DefDatabase<T>.AllDefs.Any(d => d != def && d.shortHash == hash))
                hash++;
            def.shortHash = hash;
            DefDatabase<T>.Add(def);
        }
    }

    /// <summary>Gestation bill on a variant recipe. The material is fixed on the bill at creation
    /// (Ruling 14); CreateProducts tags the newborn mech with the recipe's material pre-spawn.</summary>
    public class BSMR_BillMechGestation : Bill_ProductionMech
    {
        public BSMR_BillMechGestation(RecipeDef recipe) : base(recipe) { }
        public BSMR_BillMechGestation() { }

        public override Thing CreateProducts()
        {
            Thing thing = base.CreateProducts();
            if (thing is Pawn pawn && recipe is BSMR_RecipeDefGestation gest)
            {
                BSMR_MaterialInfo info = MaterialRegistry.For(gest.stuff);
                if (info != null)
                    pawn.GetComp<BSMR_CompMaterial>()?.SetMaterial(info);
            }
            return thing;
        }
    }

    public class CompProperties_BSMR_GestatorMaterial : CompProperties
    {
        public CompProperties_BSMR_GestatorMaterial()
        {
            compClass = typeof(BSMR_CompGestatorMaterial);
        }
    }

    /// <summary>Lives on every gestator (vanilla and modded). Gizmo: pick material, pick mech kind,
    /// bill added and bound through the vanilla Dialog_MechBillConfig flow.</summary>
    public class BSMR_CompGestatorMaterial : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo g in base.CompGetGizmosExtra())
                yield return g;
            if (parent is not Building_MechGestator) yield break;
            yield return new Command_Action
            {
                defaultLabel = "BSMR_GestatorGizmoLabel".Translate(),
                defaultDesc = "BSMR_GestatorGizmoDesc".Translate(),
                icon = TexCommand.Draft,
                action = () => OpenMaterialMenu((Building_MechGestator)parent)
            };
        }

        private static void OpenMaterialMenu(Building_MechGestator gestator)
        {
            var options = new List<FloatMenuOption>();
            foreach (BSMR_MaterialInfo m in MaterialRegistry.All)
            {
                BSMR_MaterialInfo captured = m;
                options.Add(new FloatMenuOption("BSMR_MaterialOption".Translate(m.Adjective), () => OpenKindMenu(gestator, captured)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void OpenKindMenu(Building_MechGestator gestator, BSMR_MaterialInfo material)
        {
            var options = new List<FloatMenuOption>();
            foreach (RecipeDef r in BSMR_Gestation.BaseRecipesFor(gestator.def))
            {
                RecipeDef captured = r;
                if (r.researchPrerequisite != null && !r.researchPrerequisite.IsFinished) continue;
                options.Add(new FloatMenuOption(r.LabelCap + " (" + material.Adjective + ")", () => AddBill(gestator, captured, material)));
            }
            if (options.Count == 0)
            {
                Messages.Message("BSMR_NoRecipes".Translate(), gestator, MessageTypeDefOf.RejectInput);
                return;
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void AddBill(Building_MechGestator gestator, RecipeDef baseRecipe, BSMR_MaterialInfo material)
        {
            Bill_Mech bill;
            BSMR_MaterialInfo anchor = MaterialRegistry.AnchorFor(baseRecipe.products[0].thingDef);
            if (material == anchor)
            {
                bill = (Bill_Mech)baseRecipe.MakeNewBill();
            }
            else if (BSMR_Gestation.VariantFor(baseRecipe, material.Stuff) is BSMR_RecipeDefGestation variant)
            {
                bill = new BSMR_BillMechGestation(variant);
            }
            else
            {
                Messages.Message("BSMR_NoVariant".Translate(material.Adjective), gestator, MessageTypeDefOf.RejectInput);
                return;
            }
            gestator.BillStack.AddBill(bill);
            Messages.Message("BSMR_BillAdded".Translate(bill.Label), gestator, MessageTypeDefOf.PositiveEvent);
            Find.WindowStack.Add(new Dialog_MechBillConfig(bill, gestator.Position));
        }
    }
}
