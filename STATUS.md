# Endless Battle — Project Status (`HeroAdventure 1U` Integration)

## Phase 1: Asset Pipeline — COMPLETE (Zero Unity CLI Calls)
- **Copied assets:** 232 files total (`116` albedo sheets + `116` paired `*_N.png` normal maps) from `D:\HeroAdventure_Assets_1U` into `Assets/Sprites/Characters/HeroAdventure1U/`.
- **Ignored source directories/files:** `Audio_Preview`, `Previews`, `Refs`, `*Comfy*`, and non-`V2` CrystalElves sheets.
- **Dimension & normal pairing verification:** `116/116` albedos have exact integer `frameCount = width / height` and a paired `*_N.png` normal map (`0` issues).
- **Importer script created:** `Assets/Scripts/Editor/HeroAdventure1UAssetImporter.cs`
  - MenuItem: `EndlessBattle/Assets/Import HeroAdventure 1U Sprites`
  - Method: `EndlessBattle.EditorTools.HeroAdventure1UAssetImporter.ImportAll()`
  - Configures `*_N.png` as `NormalMap` (`sRGB=false`, `Point`, `Uncompressed`, `mipmapEnabled=false`, `Clamp`).
  - Reads raw PNG IHDR dimensions (`cellSize = height`, `frameCount = width / height`), configures albedo strips as `Sprite` / `Multiple` / `Point` / `Uncompressed` / `PPU = 32` / `BottomCenter (0.5, 0)` pivot, slices via `ISpriteEditorDataProvider` + `ISpriteNameFileIdDataProvider` with deterministic names `<SheetName>_0 .. <SheetName>_(N-1)`, and attaches `SecondarySpriteTexture("_NormalMap", normalTex)`.
- **Catalog importer guard:** `Assets/Scripts/Editor/DataCatalogImporter.cs` (`EnsurePixelSpriteImports`) now skips any asset under `Assets/Sprites/Characters/HeroAdventure1U/` or already set to `SpriteImportMode.Multiple` so it never reverts strips back to `Single`.
- **Monster catalogs:** Updated all `25` existing `Assets/Data/Catalog/Monsters/*/data.json` and created `3` new CrystalElves entries (`mon_astral_ranger`, `mon_crystal_blade`, `mon_shard_golem`) — `28/28` verified against files on disk.

---

## Shader Upgrade Notes (`Assets/Shaders/SpriteSolidWhite.shader`)
- Preserved shader name `EndlessBattle/SpriteSolidWhite`, premultiplied alpha blending (`Blend One OneMinusSrcAlpha`), and `_WhiteFlashAmount` lerp to pure white for hit/death flash.
- Added `[PerRendererData] _NormalMap ("Normal Map", 2D) = "bump" {}` (bound automatically from each sprite's `_NormalMap` secondary sprite texture).
- Added tunable lighting properties:
  - `_LightDir ("Light Direction", Vector) = (0.35, 0.75, 0.55, 0)`
  - `_AmbientColor ("Ambient Color", Color) = (0.78, 0.78, 0.84, 1)`
  - `_RimStrength ("Rim Strength", Range(0, 1)) = 0.18`
  - `_NormalStrength ("Normal Strength", Range(0, 2)) = 0.9`
- Tangent-space normal shading accounts for `_Flip` X/Y so flipped sprites stay lit consistently.
- Safe ambient floor (`max(_AmbientColor.rgb, (0.65, 0.65, 0.70))`) guarantees sprites never render pitch black without 2D Light objects; sprites without a `_NormalMap` fall back cleanly to `"bump"`.

---

## HeroAdventure 1U Asset Mapping & Prefab Contract

### Hero (1)
| Unit | Folder (`Assets/Sprites/Characters/HeroAdventure1U/...`) | Sheets (albedo + `*_N.png`) | Cell | Frames |
| --- | --- | --- | --- | --- |
| Hero Knight | `Heroes/Hero_Knight/` | `Soldier_Idle`, `Soldier_Walk`, `Soldier_Attack01`, `Soldier_AttackDefense`, `Soldier_Hurt`, `Soldier_Death` | 32×32 | Idle 2, Walk 4, Attack01 4, AttackDefense 3, Hurt 2, Death 3 |

### Bosses (5)
| Catalog ID | Asset Name | Folder | Idle Sheet (`spritePath`) | Cell / Frames | Target Prefab (`visualPrefabPath`) |
| --- | --- | --- | --- | --- | --- |
| `mon_ancient_hydra` | `Monster_AncientHydra` | `Bosses/Boss_AncientHydra/` | `Boss_AncientHydra_Idle.png` | 64×64 / 2f each | `Assets/Prefabs/Characters/Enemies/Boss_AncientHydra.prefab` |
| `mon_lich_lord` | `Monster_LichLord` | `Bosses/Boss_LichLord/` | `Boss_LichLord_Idle.png` | 64×64 / 2f each | `Assets/Prefabs/Characters/Enemies/Boss_LichLord.prefab` |
| `mon_magma_golem` | `Monster_MagmaGolem` | `Bosses/Boss_MagmaGolem/` | `Boss_MagmaGolem_Idle.png` | 64×64 / 2f each | `Assets/Prefabs/Characters/Enemies/Boss_MagmaGolem.prefab` |
| `mon_orc_warlord` | `Monster_OrcWarlord` | `Bosses/Boss_OrcWarlord/` | `Boss_OrcWarlord_Idle.png` | 64×64 / 2f each | `Assets/Prefabs/Characters/Enemies/Boss_OrcWarlord.prefab` |
| `mon_storm_dragon` | `Monster_StormDragon` | `Bosses/Boss_StormDragon/` | `Boss_StormDragon_Idle.png` | 64×64 / 2f each | `Assets/Prefabs/Characters/Enemies/Boss_StormDragon.prefab` |

All 5 bosses include: `*_Idle`, `*_Walk`, `*_Attack`, `*_Death` (+ `*_N.png`), each `128×64` (2 frames of `64×64`).

### Standard Mobs — `_SF` 4f Sheets (18)
| Catalog ID | Asset Name | Folder | Idle Sheet (`spritePath`) | Cell / Frames | Target Prefab (`visualPrefabPath`) |
| --- | --- | --- | --- | --- | --- |
| `mon_beholder_eye` | `Monster_BeholderEye` | `Mobs/BeholderEye/` | `BeholderEye_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_BeholderEye.prefab` |
| `mon_dark_cultist` | `Monster_DarkCultist` | `Mobs/DarkCultist/` | `DarkCultist_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_DarkCultist.prefab` |
| `mon_dark_spearman` | `Monster_DarkSpearman` | `Mobs/DarkSpearman/` | `DarkSpearman_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_DarkSpearman.prefab` |
| `mon_death_knight_horse` | `Monster_DeathKnightHorse` | `Mobs/DeathKnightHorse/` | `DeathKnightHorse_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_DeathKnightHorse.prefab` |
| `mon_flame_skull` | `Monster_FlameSkull` | `Mobs/FlameSkull/` | `FlameSkull_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_FlameSkull.prefab` |
| `mon_forest_bat` | `Monster_ForestBat` | `Mobs/ForestBat/` | `ForestBat_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_ForestBat.prefab` |
| `mon_giant_war_bear` | `Monster_GiantWarBear` | `Mobs/GiantWarBear/` | `GiantWarBear_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_GiantWarBear.prefab` |
| `mon_goblin_boar_rider` | `Monster_GoblinBoarRider` | `Mobs/GoblinBoarRider/` | `GoblinBoarRider_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_GoblinBoarRider.prefab` |
| `mon_grim_reaper` | `Monster_GrimReaper` | `Mobs/GrimReaper/` | `GrimReaper_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_GrimReaper.prefab` |
| `mon_hellhound` | `Monster_Hellhound` | `Mobs/Hellhound/` | `Hellhound_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_Hellhound.prefab` |
| `mon_imp_blade` | `Monster_ImpBlade` | `Mobs/ImpBlade/` | `ImpBlade_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_ImpBlade.prefab` |
| `mon_orc_warrior` | `Monster_OrcWarrior` | `Mobs/OrcWarrior/` | `OrcWarrior_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_OrcWarrior.prefab` |
| `mon_skeleton_archer` | `Monster_SkeletonArcher` | `Mobs/SkeletonArcher/` | `SkeletonArcher_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_SkeletonArcher.prefab` |
| `mon_skeleton_footman` | `Monster_SkeletonFootman` | `Mobs/SkeletonFootman/` | `SkeletonFootman_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_SkeletonFootman.prefab` |
| `mon_skeleton_halberdier` | `Monster_SkeletonHalberdier` | `Mobs/SkeletonHalberdier/` | `SkeletonHalberdier_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_SkeletonHalberdier.prefab` |
| `mon_tower_shield_knight` | `Monster_TowerShieldKnight` | `Mobs/TowerShieldKnight/` | `TowerShieldKnight_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_TowerShieldKnight.prefab` |
| `mon_werewolf_swordsman` | `Monster_WerewolfSwordsman` | `Mobs/WerewolfSwordsman/` | `WerewolfSwordsman_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_WerewolfSwordsman.prefab` |
| `mon_winged_demon` | `Monster_WingedDemon` | `Mobs/WingedDemon/` | `WingedDemon_Idle_SF.png` | 32×32 / 4f each | `Assets/Prefabs/Characters/Enemies/Enemy_WingedDemon.prefab` |

All 18 `_SF` mobs include: `*_Idle_SF`, `*_Walk_SF`, `*_Attack_SF`, `*_Death_SF` (+ `*_SF_N.png`), each `128×32` (4 frames of `32×32`).

### Special 2f Mobs (2)
| Catalog ID | Asset Name | Folder | Sheets (albedo + `*_N.png`) | Cell / Frames | Target Prefab (`visualPrefabPath`) |
| --- | --- | --- | --- | --- | --- |
| `mon_toxic_slime` | `Monster_ToxicSlime` | `Mobs/ToxicSlime/` | `Demon_A_Idle`, `Demon_A_Attack01`, `Demon_A_Death` | 32×32 / 2f each | `Assets/Prefabs/Characters/Enemies/Enemy_ToxicSlime.prefab` |
| `mon_goblin_raider` | `Monster_GoblinRaider` | `Mobs/GoblinRaider/` | `Orc_Idle`, `Orc_Attack01`, `Orc_Death` | 32×32 / 2f each | `Assets/Prefabs/Characters/Enemies/Enemy_GoblinRaider.prefab` |

### New Faction: CrystalElves — `_V2` ONLY (3)
| Catalog ID | Asset Name | Role / Tier | Folder | Idle Sheet (`spritePath`) | Cell / Frames | Target Prefab (`visualPrefabPath`) |
| --- | --- | --- | --- | --- | --- | --- |
| `mon_astral_ranger` | `Monster_AstralRanger` | Ranged Elf / `High` | `Factions/CrystalElves/AstralRanger/` | `AstralRanger_Idle_V2.png` | 32×32 / Idle 4, Walk 6, Attack 6, Death 4 | `Assets/Prefabs/Characters/Enemies/Enemy_AstralRanger.prefab` |
| `mon_crystal_blade` | `Monster_CrystalBlade` | Melee Elf / `Ground` | `Factions/CrystalElves/CrystalBlade/` | `CrystalBlade_Idle_V2.png` | 32×32 / Idle 4, Walk 6, Attack 6, Death 4 | `Assets/Prefabs/Characters/Enemies/Enemy_CrystalBlade.prefab` |
| `mon_shard_golem` | `Monster_ShardGolem` | Tanky Elf / `Ground` | `Factions/CrystalElves/ShardGolem/` | `ShardGolem_Idle_V2.png` | 32×32 / Idle 4, Walk 6, Attack 6, Death 4 | `Assets/Prefabs/Characters/Enemies/Enemy_ShardGolem.prefab` |

All 3 CrystalElves include: `*_Idle_V2` (128×32), `*_Walk_V2` (192×32), `*_Attack_V2` (192×32), `*_Death_V2` (128×32) + paired `*_V2_N.png`.
