using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    public class CompProperties_BSMR_Material : CompProperties
    {
        public CompProperties_BSMR_Material()
        {
            compClass = typeof(BSMR_CompMaterial);
        }
    }

    /// <summary>Lives on every mechanoid. Stores the build material; null material (or anchor material)
    /// means vanilla behavior — every hook is a no-op then. Anchor is resolved per pawn kind
    /// from its base gestation recipe (Ruling 13) and defaults to steel.</summary>
    public class BSMR_CompMaterial : ThingComp
    {
        private BSMR_MaterialDef materialDef;
        private BSMR_MaterialDef anchorDef;

        public BSMR_MaterialInfo Material => materialDef == null ? null : MaterialRegistry.For(materialDef.stuff);
        public BSMR_MaterialInfo Anchor
        {
            get
            {
                if (anchorDef == null) anchorDef = MaterialRegistry.AnchorFor(parent.def)?.def;
                return anchorDef == null ? null : MaterialRegistry.For(anchorDef.stuff);
            }
        }

        /// <summary>True when the material changes this pawn vs vanilla.</summary>
        public bool Active => Material != null && Anchor != null && Material != Anchor;

        public override void Initialize(CompProperties props)
        {
            base.Initialize(props);
            anchorDef = MaterialRegistry.AnchorFor(parent.def)?.def;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Defs.Look(ref materialDef, "BSMR_material");
        }

        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            if (respawningAfterLoad) return;
            if (Material == null)
                RollFallbackMaterial();
            if (Material != null)
            {
                TryRename();
                EquipMaterialWeapon();
            }
        }

        /// <summary>Set before spawn (enemy worker, gestation bill) or at fallback roll. Safe to call once.</summary>
        public void SetMaterial(BSMR_MaterialInfo info)
        {
            if (info == null) return;
            materialDef = info.def;
            ClearMaterialCaches();
        }

        /// <summary>Durability scaling (Ruling 1): damage taken x 1/HP-ratio, clamped. Runs pre-armor; EMP included (Ruling 15).</summary>
        public override void PostPreApplyDamage(ref DamageInfo dinfo, out bool absorbed)
        {
            if (parent is Pawn pawn && !pawn.Dead && Active && dinfo.Amount > 0f)
            {
                float factor = Mathf.Clamp(1f / Material.HpRatio(Anchor), Tuning.MinDamageFactor, Tuning.MaxDamageFactor);
                if (factor != 1f)
                    dinfo.SetAmount(dinfo.Amount * factor);
            }
            absorbed = false;
        }

        public override string CompInspectStringExtra()
        {
            if (Material == null)
                return Anchor == null ? null : "BSMR_MaterialInspect".Translate(Anchor.Adjective);
            return "BSMR_MaterialInspect".Translate(Material.Adjective);
        }

        /// <summary>Fallback for spawns that never went through the enemy worker (clusters, wandering packs,
        /// bossgroups, mixed groups): hostile-faction mechs with no material roll one, gated by a
        /// combat-power tier (Ruling 11).</summary>
        private void RollFallbackMaterial()
        {
            if (parent is not Pawn pawn || pawn.Faction != null && !pawn.Faction.HostileTo(Faction.OfPlayer))
                return;
            float gate = GatePointsFor(pawn.kindDef.combatPower);
            BSMR_MaterialInfo rolled = BSMR_EnemyRoll.RollMaterial(gate);
            if (rolled != null)
                SetMaterial(rolled);
        }

        private static float GatePointsFor(float combatPower)
        {
            if (combatPower < Tuning.FallbackTier1MaxCombatPower) return Tuning.FallbackTier1Points;
            if (combatPower < Tuning.FallbackTier2MaxCombatPower) return Tuning.FallbackTier2Points;
            return Tuning.FallbackTier3Points;
        }

        /// <summary>Rename to "scyther (plasteel)" — mechs carry a NameSingle of the kind label (Ruling 8).</summary>
        private void TryRename()
        {
            if (parent is not Pawn pawn || !Active) return;
            if (pawn.Name is not NameSingle single) return;
            string wanted = pawn.kindDef.label + " (" + Material.Adjective + ")";
            if (single.Name != wanted)
                pawn.Name = new NameSingle(wanted);
        }

        /// <summary>Swaps the mech's gun for its material clone (Task 6 fills this in).</summary>
        private void EquipMaterialWeapon()
        {
            BSMR_WeaponClones.EquipMaterialWeapon((Pawn)parent, this);
        }

        private void ClearMaterialCaches()
        {
            if (parent == null) return;
            foreach (StatDef stat in BSMR_StatParts.PatchedStats)
                stat.Worker.ClearCacheForThing(parent);
        }
    }

    /// <summary>Registry of stats this mod patches (filled by BSMR_ModSetup, Task 4).</summary>
    public static class BSMR_StatParts
    {
        public static readonly List<StatDef> PatchedStats = new List<StatDef>();
    }

    /// <summary>Commonality-weighted material roll, gated by points (shared by the comp fallback and the enemy worker).</summary>
    public static class BSMR_EnemyRoll
    {
        public static BSMR_MaterialInfo RollMaterial(float gatePoints)
        {
            BSMR_MaterialInfo result = null;
            float bestFit = float.MinValue;
            foreach (BSMR_MaterialInfo m in MaterialRegistry.All)
            {
                if (m.UnlockPoints > gatePoints) continue;
                // Weighted reservoir-style single pass: weight = commonality.
                float r = Mathf.Log(Rand.Value) / Mathf.Max(m.Commonality, 0.0001f);
                if (r > bestFit) { bestFit = r; result = m; }
            }
            return result;
        }
    }
}
