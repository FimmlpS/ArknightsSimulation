# Stronghold FX runtime

Descriptor-driven Godot 4 runtime for Arknights Stronghold battle effects. It is
the shared pipeline used by the Act 2 Sami bosses and by the Muelsyse port; it
can be copied into any Godot 4 / Slay the Spire 2 project.

## Files

| File | Role |
|---|---|
| `StrongholdEffectPlayer.gd` | Builds the prefab hierarchy, projects 3D transforms with the battle-camera pinhole model, meshes, trails, transform + material clips, `skip_nodes`. |
| `StrongholdParticleSystem.gd` | CPU particle interpreter: emission rate/bursts at authored times, shape points, velocity/force/damping, colour/size/rotation curves, texture-sheet UVs, custom vertex streams, **stretched / velocity-aligned / mesh-style quads**. |
| `effect_fx_mix.gdshader`, `effect_fx_add.gdshader` | Torappu basic particle shader ports (alpha blend / additive). |
| `effect_fx_disturb_*.gdshader` | Dissolve / Disturb mesh shader ports. |
| `effect_fx_disturb_particle*.gdshader` | Dissolve / Disturb CPU-particle shader ports with `CUSTOM0/CUSTOM1` (`t0/t1/t2`). |

The player loads these files from **its own directory**, so the addon can live
anywhere (`res://addons/stronghold_fx/`, a module folder, …).

## Input data

Install the descriptor output of `arknights-effect-forge`:

```text
<asset-dir>/prefabs/<key>.json
<asset-dir>/tex/...            # or tex_clean/ (preferred)
<asset-dir>/mesh/...
<asset-dir>/catalog.json
```

Generate one scene per effect:

```text
[node name="<key>" type="Node2D"]
script = ExtResource(".../addons/stronghold_fx/StrongholdEffectPlayer.gd")
descriptor_path = "res://.../prefabs/<key>.json"
unit_scale = 260
```

`unit_scale` is the only project calibration: pixels per Unity unit at the
effect plane. Do not add per-effect scale offsets.

## Battle integration

The Act 2 implementation adds one `StrongholdVfx` node to each boss scene
(`ArknightsSimulation/scenes/Effects/stronghold/act2/Act2BossStrongholdVfx.gd`).
It owns lifecycle/anchors and calls the player; the pipeline itself is reusable
without that node.

## Effect generation & layering order

In this project the effect scenes and the runtime are generated/installed in
this order:

1. **Extract / clean / install** (`arknights-effect-forge`):
   - `extract_stronghold_fx.py --units <enemy_id>` → `fx/prefabs/*.json`, `fx/tex`, `fx/mesh`;
   - `clean_textures.py` → `tex_clean/` (preferred by the player);
   - `install_stronghold.py` writes per-key `<key>_stronghold.tscn` scenes and
     the shared runtime under `ArknightsSimulation/scenes/Effects/stronghold_fx/`
     (the `addons/stronghold_fx/` folder is the portable copy of the same
     runtime). In this project the battles reference the module copy so PCK
     export cannot drop it with `addons/*`.
2. **Effect scene**: every `<key>_stronghold.tscn` is one `Node2D` with
   `StrongholdEffectPlayer.gd`, `descriptor_path`, and `unit_scale`.
3. **Battle scene node order** (children of `NCreatureVisuals`):

```text
BehindVfxHost      # drawn before Spine: fog, afterimage, ground/behind layers
Visuals            # SpineSprite
StrongholdVfx      # Act2BossStrongholdVfx.gd: front layers + controller
```

   `BehindVfxHost` must stay before `Visuals`; `StrongholdVfx` must stay after
   `Visuals`. Do not add effect nodes directly to the scene root.
4. **Runtime spawn order**:
   - persistent loops → bone anchors (`BodyAnchor` / `BehindBodyAnchor`);
   - aura-only layers (`aura_keys`, hideable by local Matrix state);
   - phase-two / attack / skill / move / death one-shots on the matching event.
5. **Depth rule (ST2, same as vanilla Shiv)**:
   - SceneContainer (units + background) is at `-10`, UI is at `0`;
   - boss-attached **front** effects are added to `NCombatRoom.CombatVfxContainer`
     (`z = -9`, above SceneContainer, below UI) with child `z_max_relative = 0`;
   - **behind** effects are added to `NCombatRoom.BackCombatVfxContainer`
     (behind units) with child `z_max_relative = 0`;
   - `StrongholdVfx.set_vfx_containers(front, back)` receives both containers
     from `SimulationVisualPatch`; bone-following effects (BodyAnchor /
     BehindBodyAnchor) are re-positioned every frame to anchor.global_position;
   - target/world-space one-shots go to the front container at the target's
     `GlobalPosition`;
   - `InvincibleAura` also lives in the front container and follows its anchor;
   - source `m_SortingOrder` is the relative reference: `max order <= 0` → behind,
     `> 0` → front; mixed-order composites that should sit behind the unit are
     listed in `behind_keys` (e.g. Will's snow fog, WoodCrack's afterimage);
   - if no containers are provided (editor/demo), the fallback is
     `BehindVfxHost` before `Visuals` and absolute `z = -1` in front.

## Source references

- `Stronghold-Protocol/public/js/render/vfx/effect.js` — lifecycle, `STOP_FADE`, `_delayToFinish`.
- `.../psys.js` — particle modules and simulation.
- `.../geom.js` — billboard / stretched / mesh geometry and particle alignment.
- `.../glsl.js` — Torappu shader families.
- `Muelsyse/Muelsyse/scenes/Effects` — first working Godot port.

## Known approximation

Mesh particles currently use a textured quad (the extracted `builtin:Quad`
case) with source size/velocity alignment. Arbitrary extracted meshes and
sub-emitters are not yet drawn; the descriptor player keeps the data so a future
mesh path can use it.

## Exporting

If the project's export preset excludes `addons/*`, whitelist this addon
(`addons/stronghold_fx/*`) or remove the exclusion. Generated effect scenes
reference the player at `res://addons/stronghold_fx/`, so an exported pack that
drops the addon fails with `ERR_FILE_CORRUPT` when loading a `<key>_stronghold`
scene.
