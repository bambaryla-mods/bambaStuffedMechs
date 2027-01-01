using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace BambaStuffedMechanoidsReimagined
{
    /// <summary>Generates a material clone of every gun a mechanoid pawnkind can equip, scaling projectile
    /// damage and armor penetration by the material's damage ratio, and swaps a mech's gun post-spawn.
    /// Clone damage ratios use the Steel anchor (equal to every vanilla kind's per-recipe anchor;
    /// per-kind anchoring lives in the StatParts, Ruling 13).</summary>
    public static class BSMR_WeaponClones
    {
        /// <summary>source gun def -> (stuff def -> clone def)</summary>
        private static readonly Dictionary<ThingDef, Dictionary<ThingDef, ThingDef>> clonesBySource = new();

        /// <summary>source projectile def -> (stuff def -> clone def). Multiple mech guns share
        /// projectiles; each (projectile, material) pair clones exactly once.</summary>
        private static readonly Dictionary<ThingDef, Dictionary<ThingDef, ThingDef>> projectileClones = new();

        public static void GenerateAll()
        {
            clonesBySource.Clear();
            projectileClones.Clear();
            var mechWeaponTags = new HashSet<string>();
            foreach (PawnKindDef kind in DefDatabase<PawnKindDef>.AllDefs)
            {
                if (kind.race?.race?.IsMechanoid != true || kind.weaponTags.NullOrEmpty()) continue;
                foreach (string tag in kind.weaponTags) mechWeaponTags.Add(tag);
            }
            if (mechWeaponTags.Count == 0) return;

            var anchor = MaterialRegistry.Steel;
            int guns = 0;
            foreach (ThingDef gun in DefDatabase<ThingDef>.AllDefs.ToList())
            {
                if (gun.weaponTags.NullOrEmpty() || !gun.weaponTags.Any(mechWeaponTags.Contains)) continue;
                if (!gun.Verbs.Any(v => v.defaultProjectile != null)) continue; // beam/melee guns skipped (Ruling 16 note)
                var perMaterial = new Dictionary<ThingDef, ThingDef>();
                foreach (BSMR_MaterialInfo material in MaterialRegistry.All)
                {
                    if (material == anchor) continue;
                    ThingDef clone = CloneGun(gun, material, anchor);
                    if (clone == null) continue;
                    perMaterial[material.Stuff] = clone;
                    guns++;
                }
                if (perMaterial.Count > 0)
                    clonesBySource[gun] = perMaterial;
            }
            Log.Message($"[BSMR] Generated {guns} material weapon clones.");
        }

        /// <summary>Swaps the pawn's mech gun for its material clone. No-op for anchor mechs,
        /// melee mechs, or guns without a clone.</summary>
        public static void EquipMaterialWeapon(Pawn pawn, BSMR_CompMaterial comp)
        {
            if (pawn?.equipment?.Primary == null || comp == null || !comp.Active) return;
            ThingWithComps gun = pawn.equipment.Primary;
            if (!clonesBySource.TryGetValue(gun.def, out var perMaterial)) return;
            if (!perMaterial.TryGetValue(comp.Material.Stuff, out ThingDef clone)) return;
            if (gun.def == clone) return;
            Thing newGun = ThingMaker.MakeThing(clone);
            pawn.equipment.Remove(gun);
            pawn.equipment.AddEquipment((ThingWithComps)newGun);
        }

        public static ThingDef CloneFor(ThingDef sourceGun, ThingDef stuff)
        {
            return clonesBySource.TryGetValue(sourceGun, out var perMaterial) && perMaterial.TryGetValue(stuff, out ThingDef clone)
                ? clone
                : null;
        }

        private static ThingDef CloneGun(ThingDef source, BSMR_MaterialInfo material, BSMR_MaterialInfo anchor)
        {
            float damageRatio = material.MeleeDamageRatio(anchor);
            if (Math.Abs(damageRatio - 1f) < 0.001f) return null; // no difference to show
            ThingDef clone = (ThingDef)CloneByReflection(source);
            clone.defName = Sanitize($"BSMR_Gun_{source.defName}_{material.Stuff.defName}");
            clone.label = source.label + " (" + material.Adjective + ")";
            clone.weaponTags = new List<string>(); // never generated on pawns — only our swap equips clones
            clone.tradeability = Tradeability.None;
            clone.modContentPack = source.modContentPack;
            var newVerbs = new List<VerbProperties>();
            foreach (VerbProperties verb in source.Verbs)
            {
                VerbProperties verbClone = (VerbProperties)CloneByReflection(verb);
                if (verb.defaultProjectile != null)
                {
                    // Projectiles are ThingDefs (thingClass Bullet etc.); damage lives in def.projectile
                    // as PRIVATE fields (damageAmountBase/armorPenetrationBase, -1 = use damageDef default).
                    // Shared projectiles clone once per material (in-game log: duplicate defNames).
                    if (!projectileClones.TryGetValue(verb.defaultProjectile, out var projPerMaterial))
                    {
                        projPerMaterial = new Dictionary<ThingDef, ThingDef>();
                        projectileClones[verb.defaultProjectile] = projPerMaterial;
                    }
                    if (!projPerMaterial.TryGetValue(material.Stuff, out ThingDef projClone))
                    {
                        projClone = (ThingDef)CloneByReflection(verb.defaultProjectile);
                        projClone.projectile = (ProjectileProperties)CloneByReflection(verb.defaultProjectile.projectile);
                        int dmg = GetPrivateInt(projClone.projectile, "damageAmountBase");
                        if (dmg > 0)
                            SetPrivateField(projClone.projectile, "damageAmountBase", Mathf.RoundToInt(dmg * damageRatio));
                        float ap = GetPrivateFloat(projClone.projectile, "armorPenetrationBase");
                        if (ap > 0f)
                            SetPrivateField(projClone.projectile, "armorPenetrationBase", ap * damageRatio);
                        projClone.defName = Sanitize($"BSMR_Proj_{verb.defaultProjectile.defName}_{material.Stuff.defName}");
                        projClone.label = verb.defaultProjectile.label + " (" + material.Adjective + ")";
                        projClone.modContentPack = source.modContentPack;
                        Register(projClone);
                        projPerMaterial[material.Stuff] = projClone;
                    }
                    verbClone.defaultProjectile = projClone;
                }
                newVerbs.Add(verbClone);
            }
            SetPrivateField(clone, "verbs", newVerbs);
            Register(clone);
            return clone;
        }

        private static void Register<T>(T def) where T : Def
        {
            // Refuse duplicates outright: RimWorld's fallback appends a random suffix, which would
            // make defNames unstable across sessions and break save references.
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

        private static string Sanitize(string name)
        {
            var sb = new System.Text.StringBuilder(name.Length);
            foreach (char c in name)
                sb.Append(char.IsLetterOrDigit(c) || c == '_' ? c : '_');
            return sb.ToString();
        }

        /// <summary>Shallow-copy every instance field (including inherited) — clone def fields already
        /// hold resolved references, so no ResolveReferences pass (plan Ruling 17).</summary>
        private static object CloneByReflection(object source)
        {
            object clone = Activator.CreateInstance(source.GetType());
            for (Type t = source.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    f.SetValue(clone, f.GetValue(source));
                }
            }
            return clone;
        }

        private static void SetPrivateField(object target, string fieldName, object value)
        {
            for (Type t = target.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) { f.SetValue(target, value); return; }
            }
        }

        private static int GetPrivateInt(object target, string fieldName)
        {
            for (Type t = target.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return (int)f.GetValue(target);
            }
            return -1;
        }

        private static float GetPrivateFloat(object target, string fieldName)
        {
            for (Type t = target.GetType(); t != null && t != typeof(object); t = t.BaseType)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null) return (float)f.GetValue(target);
            }
            return -1f;
        }
    }
}
