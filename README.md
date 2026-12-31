# Bamba Stuffed Mechanoids Reimagined

Mechanoids get RimWorld's stuff system: the material a mech is built from defines it.

Every gestator gets a **Gestate with material** gizmo: pick a material, pick a mechanoid kind, and a gestation bill is added that consumes that material instead of steel and plasteel. The mech that comes out is built from it:

- **Armor** (sharp/blunt/heat), **durability**, **melee damage**, **ranged damage**, **move speed**, **flammability** and **market value** all scale with the material's real stuff stats. A plasteel Scyther is ~2.8x tougher, noticeably faster and hits harder; a wooden one is cheap, slow-ish, flammable, and dies fast — but the same raid budget fields several of them.
- The body is **tinted** with the material's color and the name shows it: "scyther (plasteel)".
- **Enemy mechs get materials too**: rolled per mech, weighted by material rarity and gated by raid strength. Strong raids can afford a few expensive plasteel or uranium machines; weak ones come as swarms of cheap chaff. Combat power scales with the material, so premium machines cost a raid real points.
- Shredding a material mech corpse **returns its real material** — half of its gestation cost's worth. Killing that plasteel Centipede the raid brought is a genuine loot jackpot.
- Vanilla recipes stay untouched: a player who never touches the gizmo gestates exactly as before, and a steel mech is exactly a vanilla mech.

Works with modded materials automatically — stat values are computed from whatever the loaded game (or Combat Extended) defines.

## Adding materials (for modders)

The whitelist lives in `Defs/BSMR_Materials.xml`. To add a material, patch in an entry:

```xml
<Operation Class="PatchOperationAdd">
  <xpath>/Defs</xpath>
  <value>
    <li Class="BambaStuffedMechanoidsReimagined.BSMR_MaterialDef">
      <defName>BSMR_Material_MyStuff</defName>
      <stuff>MyStuffDefName</stuff>
      <unlockPoints>800</unlockPoints>
    </li>
  </value>
</Operation>
```

- Custom def classes must use the **namespace-qualified node name** (`BambaStuffedMechanoidsReimagined.BSMR_MaterialDef`) — the 1.7 loader resolves only full type names plus short names in vanilla namespaces.
- `unlockPoints` is the raid-point threshold before enemy mechs can start rolling this material.
- Stat values are computed at load from the stuff def itself (`StuffPower_Armor_*`, `MaxHitPoints` factor, `SharpDamageMultiplier`, mass, flammability, market value factor, commonality) — no per-material tuning needed. Combat Extended's rebalanced values flow through automatically.
- **Removing a whitelist entry breaks saves** that hold the generated weapon or recipe defs for it. Adding entries is always safe.

## Known limitations

- **Health tab numbers**: durability scaling works by scaling incoming damage (no per-pawn body-part HP hook exists without Harmony), so the health tab still shows vanilla part hit points. A plasteel mech still survives ~2.8x longer.
- **Market value scales** with the material's per-unit price, which nudges colony wealth up slightly when you field premium mechs.
- **Attack cooldowns** are not scaled by material (no per-pawn hook for body-tool cooldown; ranged warmup stays vanilla).
- **Beam-type mech guns** (e.g. the beamstrider's graser) keep vanilla damage — beam verbs carry no cloneable projectile damage.
- **Resurrected mechs** (mech serum) come back as steel.
- **Bosses** (War queen, Diabolus, Apocryphon) roll materials via the combat-power tier fallback rather than raid points.
- Boss corpses without a gestation recipe shred vanilla steel.

## Compatibility

- Requires Biotech (mechanoids). No Harmony, no dependencies — everything rides vanilla extension points (ThingComps, StatParts, render node classes, load-time def generation and def field patching).
- Modded mechanoid races (e.g. VFE-Mechanoids) are covered automatically; modded materials join via the whitelist patch above.

## In-game test checklist

1. Load with vanilla + Biotech; no errors in the log; look for the `[BSMR]` setup lines (comps injected, weapon clones, recipe variants generated, corpse defs, render node).
2. Gestate a Scyther without touching the gizmo: identical cost and stats to vanilla.
3. Gizmo → plasteel Scyther: bill consumes 150 plasteel; result is tinted pale, named "scyther (plasteel)", survives ~2.8x longer against the same DPS, faster, more armor, harder-hitting; bandwidth unchanged.
4. Gizmo → wooden Tessun: cheap, brown, flammable (catches fire), dies fast.
5. Gizmo → silver/gold/jade: the bill consumes exactly the nominal count (75+75), not 10x.
6. Early enemy raid: wooden/stone/steel mechs in larger numbers.
7. Late enemy raid (>1200 pts): some plasteel mechs present and rarer; >2000 pts can roll uranium.
8. Shred a plasteel enemy corpse: returns ~half its gestation counts in plasteel; wooden corpse → wood, no steel.
9. Save/load mid-gestation of a variant bill: resumes correctly; save/load a material mech: material, tint, name, stats persist.
10. Work mech (lifter) in uranium: slower, tougher; work speed unchanged.
11. Debug actions: "Spawn Scyther (each material)" — all 12 spawn, distinctly tinted. Note: "Reroll material (selected)" changes stats but not name/weapon (known minor).

## Credits

By [Bamba](https://github.com/bambaryla-mods). Licensed CC BY-NC-SA 4.0.
