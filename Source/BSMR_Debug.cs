using System.Text;
using LudeonTK;
using RimWorld;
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
    }
}
