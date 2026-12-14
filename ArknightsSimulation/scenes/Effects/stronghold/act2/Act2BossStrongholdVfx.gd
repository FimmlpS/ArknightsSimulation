extends Node2D

## Battle hook for the Act 2 Sami bosses' official Stronghold effects.
##
## Every key is a generated `<key>_stronghold.tscn` scene. The descriptor is
## only read for the root lifecycle fields from the skill contract:
##   `_isLoop`        → persistent loop / one-shot
##   `_spawnLocation` → which mount anchor the effect attaches to
##   `_delayToPlay` / `_delayToFinish` / `stats.duration` → one-shot lifetime
## Effects always fade out instead of popping, matching Stronghold's
## STOP_FADE / `_delayToFinish` behaviour.

@export_dir var scene_dir := ""
@export_dir var asset_dir := ""
@export var persistent_keys := PackedStringArray()
## Persistent keys drawn in front even when the same key has a behind layer.
@export var front_persistent_keys := PackedStringArray()
## Keys drawn behind the Spine model (via the scene's BehindVfxHost sibling).
@export var behind_keys := PackedStringArray()
## Invincibility-only layers; these can be hidden for a local MatrixPower holder.
@export var aura_keys := PackedStringArray()
@export var phase_two_keys := PackedStringArray()
@export var attack_start_keys := PackedStringArray()
@export var attack_hit_keys := PackedStringArray()
@export var skill_start_keys := PackedStringArray()
@export var skill_hit_keys := PackedStringArray()
## Once-per-cast target keys (not repeated for every multi-hit segment).
@export var skill_hit_once_keys := PackedStringArray()
@export var skill_hit_count := 1
@export var skill_hit_interval := 0.18
@export var death_keys := PackedStringArray()
@export var move_begin_keys := PackedStringArray()
@export var move_end_keys := PackedStringArray()

## A hit effect that is authored as a loop (e.g. Will's lasso hit buff) is
## shown for this long on the target instead of leaking for the whole fight.
@export var hit_effect_lifetime := 4.0
@export var attack_start_max_life := 0.0
@export var attack_hit_max_life := 1.2
@export var move_max_life := 0.0
## Fallback local offset for teleport effects when no Body/Center marker exists.
@export var move_offset := Vector2.ZERO
@export var skill_hit_max_life := 1.0
## Semantic placement relative to a target's feet (source mount points decide
## the rest): melee hits land on the body, ranged casts can arrive from above.
@export var attack_hit_offset := Vector2.ZERO
@export var skill_hit_offset := Vector2.ZERO
## Random spread around a player, so ranged debris rings the target instead of
## scattering across the whole screen.
@export var skill_hit_spread := 0.0
## Target-side effects use the standard unit calibration (220/260), not the boss scale.
@export var world_scale := 0.85
## Extra local offset for front_persistent_keys instances (e.g. eye height).
@export var front_offset := Vector2.ZERO

## Screen-space persistent layers (snow fog). They live in the combat VFX
## container, below units and their HP/power bars.
@export var fullscreen_keys := PackedStringArray()
@export var fullscreen_scale := 1.0
@export var fullscreen_alpha := 0.85
@export var fullscreen_fade := 1.8
@export var fullscreen_drift := 26.0
@export var fullscreen_drift_time := 13.0
## Vertical centre of the authored background plane, in effect units. Used to
## put that plane over the screen centre instead of the feet origin.
@export var fullscreen_center_y_units := 0.0

## Persistent loop placement/motion.
@export var persistent_scale := 1.0
@export var persistent_anchor := ""
@export var persistent_spin := 0.0
@export var persistent_pulse := 0.02
## Per-key size correction read from the source composition (large background
## planes in a grouped buff should not be scaled like the body ring).
@export var key_scales := {}
## Per-key authored background nodes to omit from a unit-fitting aura.
@export var key_skip_nodes := {}
## Positive node filter used by front_persistent_keys instances.
@export var key_only_nodes := {}
## Per-key local offset when parented to a bone anchor.
@export var key_offsets := {}

## WoodCrack-style afterimage row behind the owner. `afterimage_right` is the
## local +X direction; the bosses face left, so their trail is to the right.
@export var afterimage_keys := PackedStringArray()
@export var afterimage_enabled := false
@export var afterimage_right := true
@export var afterimage_interval := 0.42
@export var afterimage_spacing := 46.0
@export var afterimage_drift := 110.0
@export var afterimage_scale := 1.0
@export var afterimage_fade := 0.9
@export var afterimage_max_layers := 4
@export var afterimage_alpha_min := 0.10
@export var afterimage_alpha_max := 0.55
@export var afterimage_mirror := true

## One-shot diffusion pulse (WoodCrack's expanding frost rings).
@export var diffusion_keys := PackedStringArray()
@export var diffusion_scale := 1.0
@export var diffusion_max_life := 1.6

## Stronghold's gold skill/invincibility aura (`rings.js` `_aura`).
@export var invincible_on_start := false
## Cresson's official Stronghold invincibility aura, reused by other bosses.
const CRESSON_INVINCIBLE_AURA_SCENE := "res://ArknightsSimulation/scenes/Effects/stronghold/act2/cresson/enemy_smedzi_buff_02_hide_stronghold.tscn"
@export var invincible_aura_offset := Vector2(0, 100)
@export var invincible_aura_scale := 1.0
@export var aura_radius := 130.0
@export var aura_squash := 0.52

## Scene-wide wind/blizzard overlay (reuses another boss effect prefab).
@export_file("*.tscn") var blizzard_scene := ""
@export var blizzard_instances := 3
@export var blizzard_scale := 1.0
@export var blizzard_alpha := 0.45
@export var blizzard_speed := 0.0
@export var blizzard_skip_nodes := ""
@export var blizzard_only_nodes := ""
## Rotates the reused snow emitter so its native upward wind blows left -> right.
@export var blizzard_rotation_deg := 0.0
## Fraction of blizzard instances placed in front of the Spine (rest behind).
@export var blizzard_front_ratio := 0.25
## Shifts the whole blizzard left by this fraction of the screen width.
@export var blizzard_shift_left := 0.0

var _info_cache := {}
var _loops: Array[Node] = []
var _aura_nodes: Array[Node] = []
var _aura_visible := true
var _spin: Array = []
var _screen_overlays: Array[Node] = []
var _persistent_enabled := true
var _enabled := true
var _hp_ratio := 1.0
var _afterimage_timer := 0.0
var _afterimage_step := 0
var _aura: Node2D
var _front_container: Node
var _back_container: Node
var _followers: Array = []
var _blizzard: Array[Node2D] = []
var _blizzard_speed := 0.0
var _blizzard_width := 1280.0
var _blizzard_x_max := 1280.0

func _ready() -> void:
	call_deferred("_spawn_persistent")
	if invincible_on_start:
		set_invincible(true)

func _process(delta: float) -> void:
	for b in _blizzard:
		if is_instance_valid(b):
			b.position.x += _blizzard_speed * delta
			if b.position.x > _blizzard_x_max:
				b.position.x -= _blizzard_width
	for f in _followers:
		var n = f[0]
		var a = f[1]
		if is_instance_valid(n) and is_instance_valid(a):
			n.global_position = a.global_position + (f[2] as Vector2)
	for entry in _spin:
		var node = entry[0]
		if is_instance_valid(node):
			node.rotation_degrees += float(entry[1]) * delta
	if not _enabled or not afterimage_enabled or afterimage_keys.is_empty():
		return
	var intensity := clampf(1.0 - _hp_ratio, 0.0, 1.0)
	var interval := lerpf(afterimage_interval, afterimage_interval * 0.55, intensity)
	_afterimage_timer += delta
	if _afterimage_timer < interval:
		return
	_afterimage_timer = 0.0
	_spawn_afterimage_step(intensity)

func _spawn_persistent() -> void:
	# Cresson's BodyAnchor is a Spine bone follower created by the C# visual
	# patch just after the node enters the tree; wait one process frame so its
	# follower has written the bone position before reading marker.position.
	if persistent_anchor != "":
		await get_tree().process_frame
		await get_tree().process_frame
	var opts := {
		"persistent": true,
		"scale": persistent_scale,
		"anchor": persistent_anchor,
		"z": 0,
	}
	_spawn_group(persistent_keys, opts)
	var front_opts := opts.duplicate()
	front_opts["force_front"] = true
	_spawn_group(front_persistent_keys, front_opts)
	_spawn_group(aura_keys, opts)

func set_vfx_containers(front: Node, back: Node) -> void:
	# ST2's own front/behind VFX layers (same containers used by Shiv):
	# CombatVfxContainer (z -9) draws above SceneContainer (-10) and below UI (0).
	_front_container = front
	_back_container = back
	call_deferred("_setup_blizzard")

func _setup_blizzard() -> void:
	if blizzard_scene == "" or _front_container == null or not _blizzard.is_empty():
		return
	if not ResourceLoader.exists(blizzard_scene):
		return
	var vp := get_viewport().get_visible_rect().size
	_blizzard_width = vp.x
	var shift_x := -vp.x * clampf(blizzard_shift_left, 0.0, 1.0)
	_blizzard_x_max = shift_x + vp.x
	_blizzard_speed = blizzard_speed
	if _blizzard_speed <= 0.0:
		# Match the afterimage's average rightward drift.
		_blizzard_speed = afterimage_drift / maxf(afterimage_fade * 0.9, 0.1)
	var cover := maxf(vp.x / 1280.0, vp.y / 720.0) * blizzard_scale
	for i in maxi(1, blizzard_instances):
		var packed := load(blizzard_scene) as PackedScene
		if packed == null:
			continue
		var inst := packed.instantiate() as Node2D
		if inst == null:
			continue
		inst.name = "Blizzard%d" % i
		if "random_seed_offset" in inst:
			inst.random_seed_offset = (i + 1) * 104729
		if blizzard_skip_nodes != "" and "skip_nodes" in inst:
			inst.skip_nodes = blizzard_skip_nodes
		if blizzard_only_nodes != "" and "only_nodes" in inst:
			inst.only_nodes = blizzard_only_nodes
		if "z_max_relative" in inst:
			inst.z_max_relative = 0
		inst.z_as_relative = true
		inst.z_index = 0
		var total := maxi(1, blizzard_instances)
		var front_n := int(round(float(total) * clampf(blizzard_front_ratio, 0.0, 1.0)))
		# Bresenham split: front layers are spread evenly across the whole
		# width (never bunched on one side), so some always cross the boss.
		var is_front := front_n > 0 and ((i + 1) * front_n) / total > (i * front_n) / total
		var host: Node = _front_container if (is_front or _back_container == null) else _back_container
		host.add_child(inst, true)
		inst.scale = Vector2.ONE * cover
		inst.position = Vector2(shift_x + float(i) * vp.x / float(total), vp.y * 0.98)
		inst.rotation = deg_to_rad(blizzard_rotation_deg)
		inst.modulate.a = blizzard_alpha
		_blizzard.append(inst)

func _visual_scale() -> float:
	return absf((get_parent() as Node2D).scale.x) if get_parent() is Node2D else 1.0

func set_hp_ratio(value: float) -> void:
	_hp_ratio = clampf(value, 0.0, 1.0)

func set_aura_visible(on: bool) -> void:
	_aura_visible = on
	for node in _aura_nodes:
		if is_instance_valid(node):
			node.visible = on

func set_invincible(on: bool) -> void:
	if not on:
		if is_instance_valid(_aura):
			_fade_and_free(_aura, 0.35)
		_aura = null
		return
	if not _enabled or is_instance_valid(_aura):
		return
	var packed := load(CRESSON_INVINCIBLE_AURA_SCENE) as PackedScene
	if packed == null:
		return
	var inst := packed.instantiate() as Node2D
	if inst == null:
		return
	_aura = inst
	inst.name = "InvincibleAura"
	if "z_max_relative" in inst:
		inst.z_max_relative = 0
	inst.z_as_relative = true
	inst.z_index = 0
	# If the model has a bone anchor, the aura surrounds the body and follows
	# the Spine idle bob; otherwise it stays at the feet.
	var anchor := _anchor("BodyAnchor")
	if anchor == null:
		anchor = _anchor("BehindBodyAnchor")
	var vscale := _visual_scale()
	var off := invincible_aura_offset * vscale
	if _front_container != null:
		_front_container.add_child(inst, true)
		if anchor != null:
			inst.global_position = anchor.global_position + off
			_followers.append([inst, anchor, off])
		else:
			inst.global_position = global_position + off
	else:
		# No VFX containers: still draw above the Spine (absolute z=-1 is above
		# SceneContainer -10 and below the UI 0). Do not parent to the behind
		# bone anchor, which would put the aura behind the unit.
		add_child(inst)
		var base_pos := anchor.global_position if anchor != null else global_position
		inst.global_position = base_pos + off
		inst.z_as_relative = false
		inst.z_index = -1
	inst.scale = Vector2.ONE * (vscale * invincible_aura_scale)

func disable_vfx() -> void:
	_enabled = false
	for b in _blizzard:
		if is_instance_valid(b):
			b.queue_free()
	_blizzard.clear()
	_persistent_enabled = false
	afterimage_enabled = false
	set_invincible(false)
	set_aura_visible(false)
	clear_loops()
	_fade_overlays(0.5)

func _spawn_group(keys: PackedStringArray, opts: Dictionary = {}) -> void:
	for key in keys:
		var clean := str(key).strip_edges()
		if clean != "":
			_spawn_effect(clean, opts)

func _spawn_effect(key: String, opts: Dictionary) -> Node:
	if not _enabled and not bool(opts.get("force", false)):
		return null
	var path := scene_dir.path_join(key + "_stronghold.tscn")
	if not ResourceLoader.exists(path):
		push_warning("Act2BossStrongholdVfx: missing scene " + path)
		return null
	var packed := load(path) as PackedScene
	if packed == null:
		return null
	var inst := packed.instantiate() as Node2D
	if inst == null:
		return null
	inst.name = key
	var force_front := bool(opts.get("force_front", false))
	var skip := "" if force_front else str(key_skip_nodes.get(key, ""))
	if skip != "" and "skip_nodes" in inst:
		inst.skip_nodes = skip
	var only := str(key_only_nodes.get(key, "")) if force_front else ""
	if only != "" and "only_nodes" in inst:
		inst.only_nodes = only
	var world_space := bool(opts.get("world_space", false))
	# Boss-attached effects keep z=0 relative to the -10 SceneContainer and use
	# tree order (BehindVfxHost vs StrongholdVfx) for behind/front. World-space
	# target effects are placed at absolute z=-1, above units and below UI 0.
	if "z_max_relative" in inst:
		inst.z_max_relative = 0
	if world_space:
		inst.z_as_relative = false
		inst.z_index = -1
	else:
		inst.z_index = 0
	var info := _effect_info(key)
	# Source sorting order is the reference for Spine layering: order <= 0 is
	# behind the unit, positive orders are in front. Explicit behind_keys cover
	# mixed-order composites (e.g. Will's snow fog) that must sit behind.
	var behind := not force_front and (key in behind_keys or int(info.get("sort_max", 1)) <= 0)
	if not world_space:
		if behind:
			# Behind the Spine model: host sibling before Visuals, same relative z.
			inst.z_as_relative = true
			inst.z_index = 0
			inst.z_max_relative = 0
		else:
			# In front of the Spine model but below the UI layer (0): absolute -1,
			# matching the game's CombatVfxContainer layering (units live at -10).
			inst.z_as_relative = false
			inst.z_index = -1
			inst.z_max_relative = 0
	var spawn := int(info["spawn"])
	var anchor_name := str(opts.get("anchor", ""))
	var persistent := bool(opts.get("persistent", false))
	var anchor_node := _anchor(anchor_name) if anchor_name != "" else null
	var at = opts.get("at", null)
	var attach_to_anchor := persistent and anchor_node != null and not (at is Vector2)
	var use_container: Node = null
	if behind and _back_container != null:
		use_container = _back_container
	elif not behind and _front_container != null:
		use_container = _front_container
	var top_level := bool(opts.get("top_level", false))
	var effect_scale := float(opts.get("scale", 1.0)) * float(key_scales.get(key, 1.0))
	var vscale := _visual_scale()
	if use_container != null:
		# Same layering as vanilla Shiv: CombatVfxContainer above SceneContainer,
		# BackCombatVfxContainer below units, both below the z=0 UI.
		use_container.add_child(inst, true)
		inst.z_as_relative = true
		inst.z_index = 0
		if "z_max_relative" in inst:
			inst.z_max_relative = 0
		if attach_to_anchor:
			var off := (key_offsets.get(key, Vector2.ZERO) as Vector2) * vscale
			inst.global_position = anchor_node.global_position + off
			_followers.append([inst, anchor_node, off])
		elif at is Vector2:
			inst.global_position = at
		else:
			var local_off := _offset_for(spawn, anchor_name, false)
			if force_front:
				local_off += front_offset
			inst.global_position = global_transform * local_off
		if not world_space:
			effect_scale *= vscale
		else:
			effect_scale *= world_scale
	else:
		if attach_to_anchor:
			anchor_node.add_child(inst, true)
		elif behind:
			_behind_host().add_child(inst, true)
		else:
			add_child(inst, true)
		if top_level or world_space:
			inst.top_level = true
		if attach_to_anchor:
			inst.position = key_offsets.get(key, Vector2.ZERO)
		elif at is Vector2:
			inst.global_position = at + _offset_for(spawn, anchor_name, true)
		else:
			inst.position = _offset_for(spawn, anchor_name, false) + (front_offset if force_front else Vector2.ZERO)
		if world_space:
			effect_scale *= world_scale
		if top_level and not world_space and get_parent() is Node2D:
			effect_scale *= absf((get_parent() as Node2D).scale.x)
	var mirror := bool(opts.get("mirror_x", false))
	inst.scale = Vector2(-effect_scale if mirror else effect_scale, effect_scale)
	var alpha := float(opts.get("alpha", 1.0))
	inst.modulate.a = alpha
	var looping: bool = bool(info["loop"])
	if persistent:
		_loops.append(inst)
		if key in aura_keys:
			inst.visible = _aura_visible
			_aura_nodes.append(inst)
		if absf(persistent_spin) > 0.01:
			_spin.append([inst, persistent_spin])
		if persistent_pulse > 0.001:
			var base := inst.scale
			var pulse := inst.create_tween().set_loops()
			pulse.tween_property(inst, "scale", base * (1.0 + persistent_pulse), 1.3) \
				.from(base * (1.0 - persistent_pulse)).set_trans(Tween.TRANS_SINE)
			pulse.tween_property(inst, "scale", base * (1.0 - persistent_pulse), 1.3) \
				.set_trans(Tween.TRANS_SINE)
		return inst
	var life: float = hit_effect_lifetime if looping else float(info["lifetime"])
	if opts.has("max_life"):
		life = minf(life, float(opts["max_life"]))
	_arm_free(inst, life, float(opts.get("fade", minf(0.6, life * 0.6))))
	return inst

## CanvasItems detached with top_level (screen-space particle meshes) do not
## inherit their parent's modulate, so fading only the effect root would leave
## them at full brightness until queue_free snaps them away. Fade them too.
func _fade_canvas_items(inst: Node) -> Array:
	var items: Array = [inst]
	for n in inst.find_children("*", "", true, false):
		if n is CanvasItem and (n as CanvasItem).top_level:
			items.append(n)
	return items

func _arm_free(inst: Node, life: float, fade: float) -> void:
	var total := maxf(life, 0.05)
	var fade_time := clampf(fade, 0.01, total)
	var tween := create_tween().set_parallel(true)
	for item in _fade_canvas_items(inst):
		tween.tween_property(item, "modulate:a", 0.0, fade_time) \
			.set_delay(maxf(total - fade_time, 0.0))
	tween.chain().tween_callback(inst.queue_free)

func _fade_and_free(inst: Node, fade: float) -> void:
	if not is_instance_valid(inst):
		return
	var tween := create_tween().set_parallel(true)
	for item in _fade_canvas_items(inst):
		tween.tween_property(item, "modulate:a", 0.0, maxf(fade, 0.05))
	tween.chain().tween_callback(inst.queue_free)

## Descriptor root fields + duration, cached per key.
func _effect_info(key: String) -> Dictionary:
	if _info_cache.has(key):
		return _info_cache[key]
	var info := {"spawn": 1, "loop": false, "lifetime": 10.0}
	var path := asset_dir.path_join("prefabs/%s.json" % key)
	var f := FileAccess.open(path, FileAccess.READ)
	if f != null:
		var desc = JSON.parse_string(f.get_as_text())
		if desc is Dictionary:
			var root := {}
			for n in desc.get("nodes", []):
				for b in n.get("behaviours", []):
					var cls := str(b.get("class", ""))
					if cls == "ParticleEffect" or cls == "EmptyEffect":
						root = b.get("fields", {})
						break
				if not root.is_empty():
					break
			if not root.is_empty():
				info["spawn"] = int(root.get("_spawnLocation", 1))
				info["loop"] = int(root.get("_isLoop", 0)) != 0
				var stats: Dictionary = desc.get("stats", {})
				var duration_value = stats.get("duration", 0.0)
				var duration := 0.0 if duration_value == null else float(duration_value)
				info["lifetime"] = duration \
					+ float(root.get("_delayToPlay", 0.0)) \
					+ float(root.get("_delayToFinish", 0.0)) + 0.65
	_info_cache[key] = info
	return info

func _behind_host() -> Node2D:
	var parent := get_parent()
	if parent != null:
		var host := parent.get_node_or_null("BehindVfxHost") as Node2D
		if host != null:
			return host
	return self

func _anchor(name: String) -> Node2D:
	var node := get_node_or_null(name) as Node2D
	if node != null:
		return node
	var behind := _behind_host()
	if behind != self:
		node = behind.get_node_or_null(name) as Node2D
		if node != null:
			return node
	return null

func _offset_for(spawn: int, anchor_name: String, global_delta: bool) -> Vector2:
	if anchor_name != "":
		var named := _anchor(anchor_name)
		if named != null:
			return named.global_position - global_position if global_delta else named.position
	return _anchor_offset(spawn, global_delta)

## `_spawnLocation` → scene marker, mirroring the client's mount points.
## 1 FOOT, 2 HIT, 3/6 MUZZLE, 4 HEAD, 5/7 GROUND_CENTER, 8+ SPECIAL_n,
## 12 CAMERA.
func _anchor_offset(spawn: int, global_delta := false) -> Vector2:
	var marker: Node2D = null
	match spawn:
		1:
			marker = _anchor("FootAnchor")
		2:
			marker = _anchor("HitAnchor")
		3, 6:
			marker = _anchor("MuzzleAnchor")
			if marker == null:
				marker = _anchor("HeadAnchor")
		4:
			marker = _anchor("HeadAnchor")
		5, 7, 17, 26, 35:
			marker = _anchor("GroundAnchor")
		12:
			var center := get_viewport_rect().size * 0.5
			return to_local(get_viewport().get_canvas_transform().affine_inverse() * center)
		_:
			if spawn >= 8:
				var index := _special_index(spawn)
				marker = _anchor("Special%dAnchor" % index)
	if marker == null:
		marker = _anchor("FootAnchor")
	if marker == null:
		return Vector2.ZERO
	return marker.global_position - global_position if global_delta else marker.position

func _special_index(spawn: int) -> int:
	if spawn >= 8 and spawn <= 11:
		return spawn - 8
	if spawn >= 13 and spawn <= 16:
		return spawn - 9
	if spawn >= 18 and spawn <= 25:
		return spawn - 10
	if spawn >= 27 and spawn <= 34:
		return spawn - 11
	return 0

func play_attack_start() -> void:
	var opts := {}
	if attack_start_max_life > 0.0:
		opts["max_life"] = attack_start_max_life
	_spawn_group(attack_start_keys, opts)

func play_attack_hit() -> void:
	_spawn_group(attack_hit_keys, {"max_life": attack_hit_max_life})

func play_attack_hit_at(target_global: Vector2) -> void:
	_spawn_group(attack_hit_keys, {
		"at": target_global + attack_hit_offset,
		"world_space": true,
		"max_life": attack_hit_max_life,
	})

func play_skill_start() -> void:
	_spawn_group(skill_start_keys)

func _spawn_skill_hit_wave(at: Vector2) -> void:
	_spawn_group(skill_hit_keys, {
		"at": at,
		"world_space": true,
		"timed": true,
		"max_life": skill_hit_max_life,
	})

func play_skill_hit_at(target_global: Vector2) -> void:
	var at := target_global + skill_hit_offset
	if skill_hit_spread > 0.0:
		at += Vector2(randf_range(-skill_hit_spread, skill_hit_spread),
			randf_range(-skill_hit_spread, skill_hit_spread) * 0.55)
	_spawn_group(skill_hit_once_keys, {
		"at": at,
		"world_space": true,
		"timed": true,
		"max_life": skill_hit_max_life,
	})
	var count := maxi(1, skill_hit_count)
	for i in count:
		if i == 0:
			_spawn_skill_hit_wave(at)
		else:
			var timer := get_tree().create_timer(skill_hit_interval * float(i), false)
			timer.timeout.connect(func():
				if is_inside_tree():
					_spawn_skill_hit_wave(at)
			)

func play_phase_two() -> void:
	_spawn_group(phase_two_keys, {"timed": true})

func play_diffusion() -> void:
	_spawn_group(diffusion_keys, {
		"scale": diffusion_scale,
		"max_life": diffusion_max_life,
		"fade": 0.45,
		"z": -2,
	})

func _move_spawn_point() -> Vector2:
	# Teleport prefabs carry Cresson's eye ring (guangyun_01) at their origin;
	# spawn them at the Spine Body bone / CenterPos so the ring coincides with
	# the boss's own eye effect instead of sitting at its feet.
	var body := _anchor("BodyAnchor")
	if body != null:
		return global_transform * body.position
	var parent := get_parent()
	if parent != null:
		var center := parent.get_node_or_null("CenterPos") as Node2D
		if center != null:
			return global_transform * center.position
	return global_transform * move_offset

func play_move_begin() -> void:
	var opts := {"at": _move_spawn_point(), "top_level": true}
	if move_max_life > 0.0:
		opts["max_life"] = move_max_life
	_spawn_group(move_begin_keys, opts)

func play_move_end() -> void:
	var opts := {"at": _move_spawn_point()}
	if move_max_life > 0.0:
		opts["max_life"] = move_max_life
	_spawn_group(move_end_keys, opts)

## Screen fog lives in NCombatRoom.CombatVfxContainer (z = -9), so it never
## covers the enemy HP bar, power icons or intents.
func play_fullscreen(container: Control) -> void:
	if not _enabled or container == null:
		return
	for key in fullscreen_keys:
		var clean := str(key).strip_edges()
		if clean == "":
			continue
		var path := scene_dir.path_join(clean + "_stronghold.tscn")
		if not ResourceLoader.exists(path):
			continue
		var inst := (load(path) as PackedScene).instantiate() as Node2D
		if inst == null:
			continue
		inst.name = clean
		if "z_max_relative" in inst:
			inst.z_max_relative = -1
		inst.z_index = -1
		container.add_child(inst, true)
		var vp := container.get_viewport_rect().size
		var us := 260.0
		if "unit_scale" in inst:
			us = float(inst.unit_scale)
		var cover := maxf(vp.x / 960.0, vp.y / 720.0) * fullscreen_scale
		# The snow fog is authored from the unit's feet upward and carries a
		# large background plane; centre that plane on the screen.
		inst.position = Vector2(vp.x * 0.5, vp.y * 0.5 + fullscreen_center_y_units * us * cover)
		inst.scale = Vector2.ONE * cover
		_screen_overlays.append(inst)
		var fade := create_tween().set_parallel(true)
		for item in _fade_canvas_items(inst):
			item.modulate.a = 0.0
			fade.tween_property(item, "modulate:a", fullscreen_alpha, fullscreen_fade) \
				.set_trans(Tween.TRANS_SINE)
		if fullscreen_drift > 0.0:
			var drift := inst.create_tween().set_loops()
			drift.tween_property(inst, "position:x", vp.x * 0.5 + fullscreen_drift,
				fullscreen_drift_time).set_trans(Tween.TRANS_SINE)
			drift.tween_property(inst, "position:x", vp.x * 0.5 - fullscreen_drift,
				fullscreen_drift_time).set_trans(Tween.TRANS_SINE)

func _fade_overlays(fade: float) -> void:
	for overlay in _screen_overlays:
		if is_instance_valid(overlay):
			_fade_and_free(overlay, fade)
	_screen_overlays.clear()

func _spawn_afterimage_step(intensity: float) -> void:
	if afterimage_keys.is_empty():
		return
	var layers := maxi(1, 1 + int(round(intensity * float(afterimage_max_layers - 1))))
	_afterimage_step = (_afterimage_step % layers) + 1
	var direction := 1.0 if afterimage_right else -1.0
	var base_alpha := lerpf(afterimage_alpha_min, afterimage_alpha_max, intensity)
	var alpha := maxf(0.02, base_alpha * (1.0 - float(_afterimage_step - 1) * 0.16))
	for key in afterimage_keys:
		var inst := _spawn_effect(str(key), {
			"at": global_position,
			"top_level": true,
			"max_life": afterimage_fade,
			"fade": afterimage_fade * 0.65,
			"alpha": alpha,
			"scale": afterimage_scale,
			"mirror_x": afterimage_mirror,
			"z": -3,
		}) as Node2D
		if inst == null:
			continue
		# The source trail is emitted at the body and drifts behind it; tween
		# that motion instead of placing a fixed row of copies.
		var tw := inst.create_tween()
		tw.tween_property(inst, "position:x",
			inst.position.x + direction * afterimage_drift * (1.0 - 0.15 * float(_afterimage_step - 1)),
			afterimage_fade * 0.9).set_trans(Tween.TRANS_SINE).set_ease(Tween.EASE_OUT)

func play_death() -> void:
	_persistent_enabled = false
	afterimage_enabled = false
	set_invincible(false)
	set_aura_visible(false)
	clear_loops()
	_fade_overlays(0.8)
	# Match the teleport effects: death bursts are authored at the feet and
	# need the same half-body upward shift to sit on the body/eye.
	_spawn_group(death_keys, {"force": true, "at": _move_spawn_point()})

func clear_loops() -> void:
	_persistent_enabled = false
	for loop in _loops:
		if is_instance_valid(loop):
			_fade_and_free(loop, 0.6)
	_loops.clear()
	_spin.clear()
