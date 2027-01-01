using System.Linq;
using System.Text;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    public static class BSMR_DebugActions
    {
        [DebugAction("Bamba Stuffed Mechanoids", "Dump material table", allowedGameStates = AllowedGameStates.Playing)]
        private static void DumpMaterialTable()
        {
            var sb = new StringBuilder();
            sb.AppendLine("[BSMR] Material table (ratios vs Steel):");
            foreach (BSMR_MaterialInfo m in MaterialRegistry.All)
            {
                BSMR_MaterialInfo anchor = MaterialRegistry.Steel;
                sb.AppendLine($"{m.Stuff.defName}: unlock {m.UnlockPoints}, HP x{m.HpRatio(anchor):F2}, armor sharp x{m.ArmorSharpRatio(anchor):F2}, blunt x{m.ArmorBluntRatio(anchor):F2}, heat x{m.ArmorHeatRatio(anchor):F2}, melee dmg x{m.MeleeDamageRatio(anchor):F2}, speed x{m.SpeedRatio(anchor):F2}, flam offset {m.FlammabilityOffset(anchor):F2}, value x{m.MarketValueRatio(anchor):F2}, CP factor x{m.CombatPowerFactor(anchor):F2}, commonality {m.Commonality}");
            }
            Log.Message(sb.ToString());
        }

        [DebugAction("Bamba Stuffed Mechanoids", "Reroll material (selected mech)", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void RerollSelectedMaterial()
        {
            if (Find.Selector.SingleSelectedThing is not Pawn pawn || pawn.RaceProps == null || !pawn.RaceProps.IsMechanoid)
            {
                Messages.Message("Select a mechanoid first.", MessageTypeDefOf.RejectInput);
                return;
            }
            BSMR_CompMaterial comp = pawn.GetComp<BSMR_CompMaterial>();
            if (comp == null) return;
            FloatMenuUtility.MakeMenu(MaterialRegistry.All.Where(m => m != comp.Anchor),
                m => m.Stuff.label,
                m => () => comp.SetMaterial(m));
        }

        [DebugAction("Bamba Stuffed Mechanoids", "Spawn Scyther (each material)", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnScytherEachMaterial()
        {
            SpawnEachMaterial(Faction.OfPlayer);
        }

        [DebugAction("Bamba Stuffed Mechanoids", "Spawn enemy Scyther (each material)", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void SpawnEnemyScytherEachMaterial()
        {
            SpawnEachMaterial(Faction.OfMechanoids);
        }

        [DebugAction("Bamba Stuffed Mechanoids", "Log damage factor (selected mech)", actionType = DebugActionType.Action, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void LogDamageFactorSelected()
        {
            if (Find.Selector.SingleSelectedThing is not Pawn pawn || pawn.RaceProps == null || !pawn.RaceProps.IsMechanoid)
            {
                Messages.Message("Select a mechanoid first.", MessageTypeDefOf.RejectInput);
                return;
            }
            BSMR_CompMaterial comp = pawn.GetComp<BSMR_CompMaterial>();
            var sb = new StringBuilder();
            sb.AppendLine($"[BSMR] Damage factor probe for {pawn.LabelShort}:");
            sb.AppendLine(comp == null
                ? "  comp: MISSING (race def not injected?)"
                : $"  comp material: {comp.Material?.Stuff.defName ?? "none (anchor)"}, anchor: {comp.Anchor?.Stuff.defName ?? "?"}, active: {comp.Active}");
            if (pawn.health?.hediffSet != null)
            {
                foreach (Hediff h in pawn.health.hediffSet.hediffs)
                    sb.AppendLine($"  hediff: {h.def.defName}, stage null: {h.CurStage == null}, visible: {h.Visible}");
                var dinfo = new DamageInfo(DamageDefOf.Bullet, 10f);
                sb.AppendLine($"  HediffSet.FactorForDamage(Bullet): x{pawn.health.hediffSet.FactorForDamage(dinfo):F2}");
                sb.AppendLine($"  (expected: 1/HPratio clamped — plasteel ~0.36, wood ~1.54, steel 1.00)");
            }
            Log.Message(sb.ToString());
        }

        private static void SpawnEachMaterial(Faction faction)
        {
            Map map = Find.CurrentMap;
            IntVec3 center = map.Center;
            int i = 0;
            var sb = new StringBuilder("[BSMR] Spawned material Scythers — per-mech probe (factor = bullet damage taken, armor = ArmorRating_Sharp):");
            foreach (BSMR_MaterialInfo m in MaterialRegistry.All)
            {
                IntVec3 cell = CellFinder.RandomSpawnCellForPawnNear(center, map, 12);
                Pawn p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDef.Named("Mech_Scyther"), faction, PawnGenerationContext.NonPlayer));
                p.GetComp<BSMR_CompMaterial>()?.SetMaterial(m);
                GenSpawn.Spawn(p, cell, map);
                float factor = p.health.hediffSet.FactorForDamage(new DamageInfo(DamageDefOf.Bullet, 10f));
                float armor = p.GetStatValue(StatDefOf.ArmorRating_Sharp);
                sb.AppendLine($"  {m.Stuff.defName}: damage factor x{factor:F2}, armor sharp {armor.ToStringPercent()}");
                i++;
            }
            Log.Message(sb.ToString());
            Messages.Message($"Spawned {i} material Scythers ({faction?.Name}).", MessageTypeDefOf.SilentInput);
        }
    }
}
