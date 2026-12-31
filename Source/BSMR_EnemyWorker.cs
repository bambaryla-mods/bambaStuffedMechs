using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Replaces the vanilla worker on the four normal group kinds (Combat, Peaceful,
    /// Settlement, Settlement_RangedOnly). For all-mech hostile groups it replicates the vanilla
    /// points chooser, rolling a material per mech and charging its combat-power-adjusted cost —
    /// strong materials mean fewer mechs per raid (Ruling 5: mixed or friendly groups stay vanilla).</summary>
    public class BSMR_PawnGroupKindWorker : PawnGroupKindWorker_Normal
    {
        protected override void GeneratePawns(PawnGroupMakerParms parms, PawnGroupMaker groupMaker, List<Pawn> outPawns, bool errorOnZeroResults = true)
        {
            bool allMech = groupMaker.options.Count > 0
                && groupMaker.options.All(o => o.kind?.race?.race?.IsMechanoid ?? false);
            bool hostile = parms.faction != null && parms.faction.HostileTo(Faction.OfPlayer);
            if (!allMech || !hostile)
            {
                base.GeneratePawns(parms, groupMaker, outPawns, errorOnZeroResults);
                return;
            }
            if (!CanGenerateFrom(parms, groupMaker))
            {
                if (errorOnZeroResults)
                    Log.Error("Cannot generate pawns for " + parms.faction?.ToString() + " with " + parms.points + ". Defaulting to a single random cheap group.");
                return;
            }
            bool allowFood = parms.raidStrategy == null || parms.raidStrategy.pawnsCanBringFood || (parms.faction != null && !parms.faction.HostileTo(Faction.OfPlayer));
            Predicate<Pawn> validatorPostGear = parms.raidStrategy != null
                ? (Predicate<Pawn>)(p => parms.raidStrategy.Worker.CanUsePawn(parms.points, p, outPawns))
                : null;
            bool downedLeaderDone = false;
            foreach (BSMR_ChosenMech choice in ChooseMechOptionsByPoints(parms, groupMaker))
            {
                PawnKindDef kind = choice.option.Option.kind;
                PawnGenerationRequest request = new PawnGenerationRequest(kind, parms.faction, PawnGenerationContext.NonPlayer, parms.tile,
                    forceGenerateNewPawn: false, allowDead: false, parms.faction.deactivated, canGeneratePawnRelations: true,
                    mustBeCapableOfViolence: true, 1f, forceAddFreeWarmLayerIfNeeded: false, allowGay: true, allowPregnant: true,
                    allowFood, allowAddictions: true, parms.inhabitants, certainlyBeenInCryptosleep: false,
                    forceRedressWorldPawnIfFormerColonist: false, worldPawnFactionDoesntMatter: false, 0f, 0f, null, 1f, null,
                    validatorPostGear, null, null, null, null, null, null, null, null, null, parms.ideo,
                    forceNoIdeo: false, forceNoBackstory: false, forbidAnyTitle: false, forceDead: false, null, null,
                    choice.option.Xenotype);
                if (parms.raidAgeRestriction != null && parms.raidAgeRestriction.Worker.ShouldApplyToKind(choice.option.Option.kind))
                {
                    request.BiologicalAgeRange = parms.raidAgeRestriction.ageRange;
                    request.AllowedDevelopmentalStages = parms.raidAgeRestriction.developmentStage;
                }
                if (choice.option.Option.kind.pawnGroupDevelopmentStage.HasValue)
                    request.AllowedDevelopmentalStages = choice.option.Option.kind.pawnGroupDevelopmentStage.Value;
                if (!Find.Storyteller.difficulty.ChildRaidersAllowed && parms.faction != null && parms.faction.HostileTo(Faction.OfPlayer))
                    request.AllowedDevelopmentalStages = DevelopmentalStage.Adult;
                Pawn pawn = PawnGenerator.GeneratePawn(request);
                if (parms.forceOneDowned && !downedLeaderDone)
                {
                    pawn.health.forceDowned = true;
                    if (pawn.guest != null)
                        pawn.guest.Recruitable = true;
                    pawn.mindState.canFleeIndividual = false;
                    downedLeaderDone = true;
                }
                if (choice.material != null)
                    pawn.GetComp<BSMR_CompMaterial>()?.SetMaterial(choice.material);
                outPawns.Add(pawn);
            }
        }

        private struct BSMR_ChosenMech
        {
            public PawnGenOptionWithXenotype option;
            public BSMR_MaterialInfo material;
        }

        /// <summary>Copy of the vanilla (private) PawnWeightFactorByMostExpensivePawnCostFractionCurve —
        /// verified against decompiled 1.7 source; keep in sync if the game changes it.</summary>
        private static readonly SimpleCurve CostFractionWeightCurve = new SimpleCurve
        {
            new CurvePoint(0.2f, 0.01f),
            new CurvePoint(0.3f, 0.3f),
            new CurvePoint(0.5f, 1f)
        };

        /// <summary>Replicates PawnGroupMakerUtility.ChoosePawnGenOptionsByPoints, but per pick rolls a
        /// material and charges option.Cost * material.CombatPowerFactor(anchor). Affordability re-rolls
        /// up to EnemyRollRetries times, then falls back to the anchor (vanilla cost).</summary>
        private static List<BSMR_ChosenMech> ChooseMechOptionsByPoints(PawnGroupMakerParms parms, PawnGroupMaker groupMaker)
        {
            if (parms.seed.HasValue)
                Rand.PushState(parms.seed.Value);
            var result = new List<BSMR_ChosenMech>();
            var chosenOptions = new List<PawnGenOptionWithXenotype>();
            var affordable = new List<PawnGenOptionWithXenotype>();
            var anchors = new Dictionary<PawnKindDef, BSMR_MaterialInfo>();
            float remaining = parms.points;
            bool leaderChosen = false;
            float highestCost = -1f;
            while (true)
            {
                affordable.Clear();
                foreach (PawnGenOptionWithXenotype option in PawnGroupMakerUtility.GetOptions(parms, parms.faction.def, groupMaker.options, parms.points, remaining, null, chosenOptions, leaderChosen))
                {
                    if (option.Cost > remaining) continue;
                    if (option.Cost > highestCost) highestCost = option.Cost;
                    affordable.Add(option);
                }
                Func<PawnGenOptionWithXenotype, float> weightSelector = gr =>
                    !PawnGroupMakerUtility.PawnGenOptionValid(gr.Option, parms, chosenOptions)
                        ? 0f
                        : gr.SelectionWeight * CostFractionWeightCurve.Evaluate(gr.Cost / highestCost);
                if (!affordable.TryRandomElementByWeight(weightSelector, out PawnGenOptionWithXenotype pick))
                    break;
                BSMR_MaterialInfo anchor = anchors.TryGetValue(pick.Option.kind, out BSMR_MaterialInfo cached) ? cached
                    : (anchors[pick.Option.kind] = MaterialRegistry.AnchorFor(pick.Option.kind?.race) ?? MaterialRegistry.Steel);
                BSMR_MaterialInfo material = null;
                for (int attempt = 0; attempt <= Tuning.EnemyRollRetries; attempt++)
                {
                    material = BSMR_EnemyRoll.RollMaterial(parms.points);
                    if (material == null) break; // nothing gate-eligible at all -> anchor
                    if (material == anchor) { material = null; break; } // anchor = vanilla cost, no comp material
                    if (pick.Cost * material.CombatPowerFactor(anchor) <= remaining) break;
                    material = null; // unaffordable, retry
                }
                float cost = pick.Cost;
                if (material != null)
                    cost = pick.Cost * material.CombatPowerFactor(anchor);
                chosenOptions.Add(pick);
                result.Add(new BSMR_ChosenMech { option = pick, material = material });
                remaining -= cost;
                if (pick.Option.kind.factionLeader)
                    leaderChosen = true;
            }
            if (chosenOptions.Count == 1 && remaining > parms.points / 2f)
                Log.Warning($"Used only {parms.points - remaining} / {parms.points} points generating for {parms.faction} [BSMR material-adjusted]");
            if (parms.seed.HasValue)
                Rand.PopState();
            return result;
        }
    }
}
