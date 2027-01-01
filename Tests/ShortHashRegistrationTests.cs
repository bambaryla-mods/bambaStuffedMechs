using System;
using System.Collections.Generic;
using System.Linq;
using BambaStuffedMechanoidsReimagined;
using Verse;

namespace BSMR.Tests
{
    /// <summary>Short-hash registration for runtime-generated defs. Background: Verse 1.7's
    /// ShortHashGiver tracks assigned hashes in a private taken-set; Replace Stuff and other
    /// def generators hash through Verse's own GiveShortHash and assume that set is complete.
    /// Our generated defs must therefore (1) get deterministic hashes (GenText.StableStringHash,
    /// not string.GetHashCode, which is randomized per process) and (2) be recorded in Verse's
    /// taken-set, so later generators never land on our hashes.</summary>
    internal static class ShortHashRegistrationTests
    {
        public static void Run()
        {
            Test("registered hash is recorded in Verse's taken set", RegisteredHashIsRecordedInVerseTakenSet);
            Test("Verse-path def registered later never collides with ours", VersePathDefAfterRegisterNeverCollides);
            Test("registered hash is deterministic (StableStringHash, not per-process random)", RegisteredHashIsStable);
            Test("def carrying a cloned source hash is re-hashed and recorded", ClonedShortHashIsRehashedAndRecorded);
            Test("subclass def (e.g. CE LaserBeamDefCE clone) hashes against the database-type set", SubclassDefHashesAgainstDatabaseTypeSet);
        }

        // Each test gets its own Def subclass so the taken-sets and DefDatabases stay isolated.

        private class TestDefRecorded : Def { }
        private class TestDefCollision : Def { }
        private class TestDefStable : Def { }
        private class TestDefClone : Def { }

        /// <summary>Combat Extended defines laser projectiles as ThingDef subclasses
        /// (CombatExtended.Lasers.LaserBeamDefCE); CloneByReflection creates clones of that
        /// subclass. The clone must still hash against DefDatabase&lt;ThingDef&gt;'s taken set —
        /// Verse always hashes by database type, never the runtime subclass.</summary>
        private class LaserProjectileDef : ThingDef { }

        private static void RegisteredHashIsRecordedInVerseTakenSet()
        {
            var def = new TestDefRecorded { defName = "BSMR_Test_Recorded" };
            BSMR_DefRegistration.Register(def);
            Assert(def.shortHash != 0, "registered def must have a nonzero short hash");
            HashSet<ushort> set = TakenSetFor(typeof(TestDefRecorded));
            Assert(set != null, "Verse's taken-set must exist for the def type after registration");
            Assert(set.Contains(def.shortHash), $"hash {def.shortHash} must be recorded in Verse's taken-set");
        }

        private static void VersePathDefAfterRegisterNeverCollides()
        {
            var defA = new TestDefCollision { defName = "BSMR_Test_Collision_A" };
            BSMR_DefRegistration.Register(defA);

            // Craft a defName whose Verse-computed hash exactly equals ours, then hash it the
            // way Replace Stuff does: through Verse's own GiveShortHash with the official set.
            string collidingName = DefNameWithStableHash(defA.shortHash);
            var defB = new TestDefCollision { defName = collidingName };
            GiveShortHashViaVerse(defB, typeof(TestDefCollision));

            Assert(defB.shortHash != defA.shortHash,
                $"a Verse-path def landing on our hash ({defA.shortHash}) must be bumped away — " +
                "this is exactly the MapFileCompressor 'Hash collision between' error from the Player.log");
        }

        private static void RegisteredHashIsStable()
        {
            var def = new TestDefStable { defName = "BSMR_Test_Stable" };
            BSMR_DefRegistration.Register(def);
            ushort expected = (ushort)(GenText.StableStringHash(def.defName) % 65535);
            Assert(def.shortHash == expected,
                $"hash must come from StableStringHash ({expected}), not string.GetHashCode ({def.shortHash}) — " +
                "GetHashCode is randomized per process, so hashes change every session");
        }

        private static void ClonedShortHashIsRehashedAndRecorded()
        {
            // CloneByReflection copies every field, so clones carry the source def's hash.
            // Verse's GiveShortHash refuses defs that already have a hash ("already has short hash").
            var source = new TestDefClone { defName = "BSMR_Test_Source" };
            BSMR_DefRegistration.Register(source);
            var clone = new TestDefClone { defName = "BSMR_Test_Clone" };
            clone.shortHash = source.shortHash;

            BSMR_DefRegistration.Register(clone);
            Assert(clone.shortHash != source.shortHash, "clone must get its own hash, not keep the source's");
            HashSet<ushort> set = TakenSetFor(typeof(TestDefClone));
            Assert(set.Contains(clone.shortHash), "clone's hash must be recorded in Verse's taken-set");
        }

        private static void SubclassDefHashesAgainstDatabaseTypeSet()
        {
            // An XML-era def hashed the way Verse does at startup: through GiveShortHash with the
            // taken set of its DATABASE type (ThingDef).
            var xmlDef = new ThingDef { defName = "BSMR_Test_Subclass_XmlDef" };
            GiveShortHashViaVerse(xmlDef, typeof(ThingDef));

            // Our clone whose runtime type is a ThingDef subclass, with a defName crafted to
            // raw-hash exactly onto xmlDef's hash.
            var clone = new LaserProjectileDef { defName = DefNameWithStableHash(xmlDef.shortHash) };
            BSMR_DefRegistration.Register((ThingDef)clone);

            Assert(clone.shortHash != xmlDef.shortHash,
                "subclass clone must be bumped away via the database-type (ThingDef) set — hashing it " +
                "against a fresh set for the subclass is how the CE laser clones collided in-game");
            Assert(TakenSetFor(typeof(ThingDef)).Contains(clone.shortHash),
                "subclass clone's hash must be recorded in the ThingDef taken-set");
        }

        // --- Verse-side helpers (the same reflection Replace Stuff uses in production) ---

        private static void GiveShortHashViaVerse(Def def, Type databaseType)
        {
            var method = typeof(ShortHashGiver).GetMethod("GiveShortHash",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var dict = TakenHashesPerDeftype();
            if (!dict.TryGetValue(databaseType, out var set))
            {
                set = new HashSet<ushort>();
                dict[databaseType] = set;
            }
            method.Invoke(null, new object[] { def, databaseType, set });
        }

        private static Dictionary<Type, HashSet<ushort>> TakenHashesPerDeftype()
        {
            var field = typeof(ShortHashGiver).GetField("takenHashesPerDeftype",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            return (Dictionary<Type, HashSet<ushort>>)field.GetValue(null);
        }

        private static HashSet<ushort> TakenSetFor(Type defType)
        {
            return TakenHashesPerDeftype().TryGetValue(defType, out var set) ? set : null;
        }

        private static string DefNameWithStableHash(ushort target)
        {
            for (int i = 0; i < 10_000_000; i++)
            {
                string candidate = $"BSMR_Test_Collide_{i}";
                if ((ushort)(GenText.StableStringHash(candidate) % 65535) == target)
                    return candidate;
            }
            throw new Exception($"no defName found with stable hash {target}");
        }

        private static void Test(string name, Action body)
        {
            try
            {
                body();
                Console.WriteLine($"PASS {name}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"FAIL {name}: {ex.Message}");
                _failures.Add(name);
            }
        }

        private static readonly List<string> _failures = new List<string>();

        public static IReadOnlyList<string> Failures => _failures;

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
    }
}
