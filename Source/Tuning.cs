namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>All tunable numbers of the mod. Values are design-approved or plan-ruled; see the plan's rulings ledger.</summary>
    public static class Tuning
    {
        /// <summary>Fraction of a mech's gestation stuff counts returned by shredding its corpse.</summary>
        public const float CorpseReturnFraction = 0.5f;

        /// <summary>Move speed factor = (anchorMass / materialMass) ^ MassSpeedExponent. Lighter is faster.</summary>
        public const float MassSpeedExponent = 0.35f;

        /// <summary>Body tint: Color.Lerp(vanillaColor, stuffColor, TintBlend). In-game feedback said
        /// 0.45 was too subtle — raised.</summary>
        public const float TintBlend = 0.75f;

        /// <summary>Damage taken scales by (anchorHpFactor / materialHpFactor), clamped to [MinDamageFactor, MaxDamageFactor].
        /// Wood (~1.54) must NOT be clamped, so the max sits above the weakest whitelisted material.</summary>
        public const float MinDamageFactor = 0.10f;
        public const float MaxDamageFactor = 3.0f;

        /// <summary>Enemy combat power is charged option.Cost * CombatPowerFactor, where
        /// CombatPowerFactor = 0.5 * hpRatio + 0.5 * armorSharpRatio, clamped to [MinCombatPowerFactor, MaxCombatPowerFactor].</summary>
        public const float MinCombatPowerFactor = 0.1f;
        public const float MaxCombatPowerFactor = 10f;

        // Enemy material gating for spawns that carry raid points (the worker path reads parms.points directly).
        // Materials carry their own unlockPoints in the whitelist XML.

        // Fallback gating for spawns without raid points (mech clusters, wandering packs, bossgroups):
        // the pawnkind's combat power is mapped to a points tier first.
        public const float FallbackTier1MaxCombatPower = 400f;   // below: gate at 400 points
        public const float FallbackTier2MaxCombatPower = 1500f;  // below: gate at 1200 points, else 3000 points
        public const float FallbackTier1Points = 400f;
        public const float FallbackTier2Points = 1200f;
        public const float FallbackTier3Points = 3000f;

        /// <summary>How many times the enemy worker re-rolls a cheaper material when the first roll is unaffordable.</summary>
        public const int EnemyRollRetries = 5;
    }
}
