using RimWorld;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Material-variant weapon clones (generated at load) and the post-spawn equipment swap.
    /// Generation and swap are filled in by the weapon-clone task; the comp calls into here so the
    /// comp file has no forward dependency.</summary>
    public static class BSMR_WeaponClones
    {
        /// <summary>Swaps the pawn's mech gun for its material clone. No-op for anchor mechs, melee
        /// mechs without equipment, or when no clone exists.</summary>
        public static void EquipMaterialWeapon(Pawn pawn, BSMR_CompMaterial comp)
        {
            if (pawn == null || comp == null || !comp.Active) return;
            // Filled in by the weapon-clone task (Task 6).
        }
    }
}
