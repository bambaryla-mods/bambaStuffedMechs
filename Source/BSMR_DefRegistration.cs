using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Single registration point for runtime-generated defs. Guards against duplicate
    /// defNames (RimWorld's fallback appends a random suffix, which would make defNames unstable
    /// across sessions and break save references) and assigns short hashes.</summary>
    public static class BSMR_DefRegistration
    {
        /// <summary>Hashes the def through Verse's own ShortHashGiver, like Replace Stuff and other
        /// runtime def generators do. This keeps hashes deterministic (GenText.StableStringHash —
        /// string.GetHashCode is randomized per process) and records them in Verse's taken-hash
        /// set, so any def generator running after us (e.g. Replace Stuff's _ReplaceStuff frames,
        /// which hash through the same set) is bumped away instead of colliding. Colliding hashes
        /// are what MapFileCompressor logs as "Hash collision between" on every map load.</summary>
        public static void Register<T>(T def) where T : Def
        {
            if (DefDatabase<T>.GetNamedSilentFail(def.defName) != null)
            {
                Log.Error($"[BSMR] Duplicate generated def name {def.defName} — skipped.");
                return;
            }
            // CloneByReflection copies every field, so clones arrive carrying the source def's
            // hash — and Verse's GiveShortHash refuses defs that already have one.
            def.shortHash = 0;
            if (!GiveShortHashViaVerse(def))
                GiveShortHashFallback<T>(def);
            DefDatabase<T>.Add(def);
        }

        private static readonly MethodInfo giveShortHashMethod = typeof(ShortHashGiver).GetMethod(
            "GiveShortHash", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo takenHashesField = typeof(ShortHashGiver).GetField(
            "takenHashesPerDeftype", BindingFlags.NonPublic | BindingFlags.Static);

        private static bool GiveShortHashViaVerse(Def def)
        {
            if (giveShortHashMethod == null || takenHashesField == null)
            {
                Log.Warning("[BSMR] Verse's ShortHashGiver API not found — falling back to local hash assignment.");
                return false;
            }
            var dict = (Dictionary<Type, HashSet<ushort>>)takenHashesField.GetValue(null);
            if (!dict.TryGetValue(def.GetType(), out var taken))
            {
                taken = new HashSet<ushort>();
                dict[def.GetType()] = taken;
            }
            giveShortHashMethod.Invoke(null, new object[] { def, def.GetType(), taken });
            return true;
        }

        /// <summary>Used only if Verse's internal hash API changes shape: deterministic hash with a
        /// collision check against everything registered so far (same as Verse's own bumping).</summary>
        private static void GiveShortHashFallback<T>(Def def) where T : Def
        {
            ushort hash = (ushort)(GenText.StableStringHash(def.defName) % 65535);
            while (hash == 0 || DefDatabase<T>.AllDefs.Any(d => d != def && d.shortHash == hash))
                hash++;
            def.shortHash = hash;
        }
    }
}
