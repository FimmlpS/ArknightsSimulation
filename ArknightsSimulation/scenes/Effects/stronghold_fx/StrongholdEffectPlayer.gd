extends Node2D

## Descriptor-driven player for the `fx/prefabs/<key>.json` format produced by
## Stronghold-Protocol's tools/local-extract/fx.py.
##
## Rendering follows the official web runtime (public/js/render/vfx):
##   - every node keeps its full Unity TRS (position / quaternion / scale);
##   - meshes are projected with the battle camera's pinhole model, so quads,
##     mesh ribbons and 3D-rotated layers keep their authored perspective;
##   - particles emit from the authored ShapeModule (mesh shapes included) and
##     use the source Initial / Emission / Velocity / Color / Size / Rotation /
##     Force / ClampVelocity modules;
##   - materials use ports of the Torappu particle shader families "basic" and
##     "Disturb(CustomData) / Dissolve(CustomData)" (see glsl.js), including the
##     ×2 main colour, UV ST, UV scroll, weight/disturb/dissolve passes.

const BASE := "res://ArknightsSimulation/scenes/Effects/stronghold_fx/"
const TEX_DIR := BASE + "tex/"
const MESH_DIR := BASE + "mesh/"
const QUAD := "res://ArknightsSimulation/scenes/Effects/stronghold_fx/mesh/_builtin_quad.json"

var fx_mix: Shader
var fx_add: Shader
var fx_disturb_mix: Shader
var fx_disturb_add: Shader
var fx_cvs_mix: Shader
var fx_cvs_add: Shader
var fx_anchor_mix: Shader
var fx_anchor_add: Shader
var fx_origin_mix: Shader
var fx_origin_add: Shader
var fx_ram_mix: Shader
var fx_ram_add: Shader
var particle_script: Script

@export_file("*.json") var descriptor_path := ""
## Root of the installed effect assets (prefabs/, tex/, mesh/). Empty derives
## it from descriptor_path (its grandparent), so a module folder can move.
@export var asset_base := ""
## Pixels per Unity unit at the effect plane (the only project-wide scale).
@export var unit_scale := 100.0
## Camera distance in Unity units; sets the amount of perspective.
@export var cam_depth := 16.0
@export var autoplay := true
## Debug filter: comma-separated node names to build (empty = every node).
@export var only_nodes := ""
## Comma-separated node names to skip (large authored background planes).
@export var skip_nodes := ""
## Added to each particle system's deterministic seed (lets tiled copies differ).
@export var random_seed_offset := 0
## Small billboard particles simulate in canvas-global space, so when the
## emitter's bone swings the particles stay behind and form a trail. Large
## single glows/wings keep the source local space.
@export var force_world_particles := true
## Use the CPU particle system (per-particle texture-sheet frames, bursts).
## CPU particle system (texture-sheet frames, bursts, CVS).
## Cross-effect depth bucket. The effects of one descriptor keep their authored
## sorting order inside the bucket; different effects can be placed behind the
## unit (ground), with it, or over it without a 3D viewport.
@export_enum("Default", "Ground", "Behind", "Over", "Front") var depth_bucket := 0
const BUCKET_Z := [0, -1600, -800, 800, 1600]
## Multiplies the authored bucket/order z before it is written to CanvasItem.z_index.
## Set to 0 to flatten all items onto z=0 and rely on the parent container / tree
## order for depth (battle integration: keeps VFX below the UI canvas).
@export var z_scale := 1.0
## Upper clamp for the written z_index (relative to the parent chain). The battle
## canvas keeps the world at SceneContainer.ZIndex = -10 and the UI at 0, so
## relative z must stay <= 8 to remain below the UI. Values above the clamp keep
## their authored order through sibling/tree order (equal z draws in tree order).
@export var z_max_relative := 9999

var desc := {}
var asset_dir := ""
var nodes: Array[Node2D] = []
var world: Array[Transform3D] = []
var base_local: Array[Transform3D] = []
var local_now: Array[Transform3D] = []
var clip_data: Array = []
var anim_nodes := {}
var mesh_records: Array = []
var particle_records: Array = []
var mat_records: Array = []
var _white_texture_cache: Texture2D
var trail_records: Array = []
var z_items: Array = []
var time := 0.0

func _ready() -> void:
	_load_runtime()
	if descriptor_path != "":
		load_descriptor(descriptor_path)

## Load the shaders / particle script from the player's own folder, so the
## installed module can live anywhere (the installer copies all of them).
func _load_runtime() -> void:
	var self_script := get_script() as Script
	var dir: String = self_script.resource_path.get_base_dir() + "/"
	fx_mix = load(dir + "effect_fx_mix.gdshader")
	fx_add = load(dir + "effect_fx_add.gdshader")
	fx_disturb_mix = load(dir + "effect_fx_disturb_mix.gdshader")
	fx_disturb_add = load(dir + "effect_fx_disturb_add.gdshader")
	fx_cvs_mix = load(dir + "effect_fx_disturb_particle.gdshader")
	fx_cvs_add = load(dir + "effect_fx_disturb_particle_add.gdshader")
	fx_anchor_mix = load(dir + "effect_fx_disturb_anchor_mix.gdshader")
	fx_anchor_add = load(dir + "effect_fx_disturb_anchor_add.gdshader")
	fx_origin_mix = load(dir + "effect_fx_disturb_origin_mix.gdshader")
	fx_origin_add = load(dir + "effect_fx_disturb_origin_add.gdshader")
	fx_ram_mix = load(dir + "effect_fx_ram_mix.gdshader")
	fx_ram_add = load(dir + "effect_fx_ram_add.gdshader")
	particle_script = load(dir + "StrongholdParticleSystem.gd")

func _asset_dir() -> String:
	if asset_dir != "":
		return asset_dir
	if asset_base != "":
		asset_dir = asset_base if asset_base.ends_with("/") else asset_base + "/"
	elif descriptor_path.contains("/prefabs/"):
		asset_dir = descriptor_path.get_base_dir().get_base_dir() + "/"
	else:
		asset_dir = BASE
	return asset_dir

func _quad_path() -> String:
	var p := _asset_dir() + "mesh/_builtin_quad.json"
	return p if FileAccess.file_exists(p) else QUAD

func load_descriptor(path: String) -> void:
	var f := FileAccess.open(path, FileAccess.READ)
	if f == null:
		push_error("StrongholdEffectPlayer: " + path)
		return
	desc = JSON.parse_string(f.get_as_text())
	_build()

func _build() -> void:
	var list: Array = desc.get("nodes", [])
	# A skipped node hides its whole subtree (e.g. a static water plane's
	# children), while the node objects still exist for parent links.
	var skip_ids := {}
	if skip_nodes != "":
		var names := {}
		for part in skip_nodes.split(","):
			names[part.strip_edges()] = true
		for i in list.size():
			if names.has(str((list[i] as Dictionary).get("name", ""))):
				skip_ids[i] = true
		for i in list.size():
			var pv = (list[i] as Dictionary).get("parent", -1)
			var p := int(pv) if pv != null else -1
			while p >= 0:
				if skip_ids.has(p):
					skip_ids[i] = true
					break
				var pp = (list[p] as Dictionary).get("parent", -1)
				p = int(pp) if pp != null else -1
	world.resize(list.size())
	base_local.resize(list.size())
	local_now.resize(list.size())
	for i in list.size():
		var n: Dictionary = list[i]
		var nd := Node2D.new()
		nd.name = _safe(str(n.get("name", "n%d" % i)))
		var p: Array = n.get("pos", [0, 0, 0])
		var s: Array = n.get("scale", [1, 1, 1])
		var q: Array = n.get("rot", [0, 0, 0, 1])
		var local := Transform3D(
			Basis(Quaternion(float(q[0]), float(q[1]), float(q[2]), float(q[3])))
				* Basis.from_scale(Vector3(float(s[0]), float(s[1]), float(s[2]))),
			Vector3(float(p[0]), float(p[1]), float(p[2])))
		base_local[i] = local
		local_now[i] = local
		var pv = n.get("parent", -1)
		var parent_i: int = int(pv) if pv != null else -1
		if parent_i >= 0:
			world[i] = world[parent_i] * local
		else:
			world[i] = local
		var parent: Node = self if parent_i < 0 else nodes[parent_i]
		parent.add_child(nd)
		nd.position = _project(world[i].origin)
		nodes.append(nd)
		if n.get("active", true) == false:
			continue
		if skip_ids.has(i):
			continue
		if only_nodes != "":
			var allowed := false
			for part in only_nodes.split(","):
				if part.strip_edges() == str(n.get("name", "")):
					allowed = true
					break
			if not allowed:
				continue
		if n.has("meshRenderer") and n.has("meshFilter"):
			_add_mesh(n, world[i])
		if n.has("particleSystem"):
			_add_particles(n, world[i])
		if n.has("trailRenderer"):
			_add_trail(n, world[i])
		if n.has("lineRenderer"):
			_add_line(n, world[i])
	_parse_clips()

## Decoded Animator clips (only a few weapon effects use them): a list of
## per-node property curves. `localEulerAnglesRaw.*` is the usual case.
## Unity's Animator path hash is the standard CRC32 of the node path (no
## root prefab name). Some extracted clips carry only `pathHash` (node/path
## null), e.g. Reed2 Summer's water-wing Xform clip; resolve them by path.
func _crc32(text: String) -> int:
	var crc := 0xFFFFFFFF
	for b in text.to_utf8_buffer():
		crc ^= int(b)
		for _j in 8:
			if (crc & 1) != 0:
				crc = ((crc >> 1) ^ 0xEDB88320) & 0xFFFFFFFF
			else:
				crc = (crc >> 1) & 0xFFFFFFFF
	return (crc ^ 0xFFFFFFFF) & 0xFFFFFFFF

func _node_path(i: int, list: Array) -> String:
	if i < 0 or i >= list.size():
		return ""
	var n: Dictionary = list[i]
	var parent = n.get("parent", -1)
	if parent == null or int(parent) < 0:
		return ""
	var pp := _node_path(int(parent), list)
	var nm := str(n.get("name", ""))
	return nm if pp == "" else pp + "/" + nm

## All ancestor-omitted spellings of a node path. Some clips hash a path
## written before an intermediate node (Summer's Xform clip hashes
## `static_offset/fixed/Xform01`, while the prefab nests it under `xz`).
func _node_path_variants(i: int, list: Array) -> Array:
	var segs: Array[String] = []
	var j := i
	while j >= 0 and j < list.size():
		var n: Dictionary = list[j]
		segs.push_front(str(n.get("name", "")))
		var p = n.get("parent", -1)
		if p == null or int(p) < 0:
			break
		j = int(p)
	if not segs.is_empty():
		segs.remove_at(0)  # prefab root is not part of the animator path
	if segs.is_empty():
		return [""]
	if segs.size() == 1:
		return [segs[0]]
	var out: Array[String] = []
	var inter := segs.size() - 1
	for mask in (1 << inter):
		var parts: Array[String] = []
		for k in inter:
			if (mask & (1 << k)) != 0:
				parts.append(segs[k])
		parts.append(segs[segs.size() - 1])
		out.append("/".join(parts))
	return out

func _parse_clips() -> void:
	var clips: Array = desc.get("clips", [])
	var nlist: Array = desc.get("nodes", [])
	var hash_to_node := {}
	for i in nlist.size():
		for variant in _node_path_variants(i, nlist):
			var h := _crc32(variant)
			if not hash_to_node.has(h):
				hash_to_node[h] = i
	for clip in clips:
		if not (clip is Dictionary):
			continue
		var tracks := {}
		for c in clip.get("curves", []):
			if not (c is Dictionary):
				continue
			var node_value = c.get("node", -1)
			var nid := -1
			if node_value != null:
				nid = int(node_value)
			else:
				var ph := int(c.get("pathHash", 0))
				nid = int(hash_to_node.get(ph, -1))
				if nid < 0 and str(c.get("path", "")) != "":
					nid = int(hash_to_node.get(_crc32(str(c.get("path"))), -1))
			if nid < 0:
				continue
			if nid < 0 or nid >= world.size():
				continue
			var prop := str(c.get("property", ""))
			var keys: Array = c.get("keys", [])
			if prop == "" or keys.is_empty():
				continue
			if not tracks.has(nid):
				tracks[nid] = {}
			tracks[nid][prop] = keys
			anim_nodes[nid] = true
		if tracks.is_empty():
			continue
		clip_data.append({
			"length": maxf(float(clip.get("length", 1.0)), 0.001),
			"start": float(clip.get("start", 0.0)),
			"loop": bool(clip.get("loop", true)),
			"tracks": tracks,
		})

func _sample_keys(keys: Array, t: float) -> float:
	if keys.is_empty():
		return 0.0
	var first = keys[0]
	if not (first is Array) or first.size() < 2:
		return 0.0
	if t <= float(first[0]):
		return float(first[1])
	for i in range(1, keys.size()):
		var a = keys[i - 1]
		var b = keys[i]
		if not (a is Array) or not (b is Array) or a.size() < 2 or b.size() < 2:
			continue
		var t0 := float(a[0])
		var t1 := float(b[0])
		if t <= t1:
			if t1 <= t0:
				return float(b[1])
			return lerpf(float(a[1]), float(b[1]), (t - t0) / (t1 - t0))
	var last = keys[keys.size() - 1]
	return float(last[1]) if last is Array and last.size() >= 2 else 0.0

func _apply_clips() -> void:
	if clip_data.is_empty():
		return
	var nlist: Array = desc.get("nodes", [])
	for i in local_now.size():
		local_now[i] = base_local[i]
	for clip in clip_data:
		var length: float = clip["length"]
		var start: float = clip["start"]
		var t: float = time
		if bool(clip["loop"]):
			t = fposmod(t - start, length) + start
		else:
			t = clampf(t - start, 0.0, length) + start
		var tracks: Dictionary = clip["tracks"]
		for nid in tracks:
			var n: int = int(nid)
			var base: Transform3D = base_local[n]
			var euler := base.basis.get_euler()
			var pos := base.origin
			var scl := base.basis.get_scale()
			var props: Dictionary = tracks[nid]
			for prop in props:
				var v := _sample_keys(props[prop], t)
				if str(prop).begins_with("material."):
					_apply_mat(n, str(prop), v)
					continue
				match str(prop):
					"localEulerAnglesRaw.x", "m_LocalEulerAngles.x", "m_LocalEulerAnglesHint.x":
						euler.x = deg_to_rad(v)
					"localEulerAnglesRaw.y", "m_LocalEulerAngles.y", "m_LocalEulerAnglesHint.y":
						euler.y = deg_to_rad(v)
					"localEulerAnglesRaw.z", "m_LocalEulerAngles.z", "m_LocalEulerAnglesHint.z":
						euler.z = deg_to_rad(v)
					"localPosition.x":
						pos.x = v
					"localPosition.y":
						pos.y = v
					"localPosition.z":
						pos.z = v
					"localScale.x":
						scl.x = v
					"localScale.y":
						scl.y = v
					"localScale.z":
						scl.z = v
			local_now[n] = Transform3D(Basis.from_euler(euler) * Basis.from_scale(scl), pos)
	# Re-compose in parent order, update anchors, rebuild the animated meshes.
	for i in world.size():
		var ndict: Dictionary = nlist[i]
		var pv = ndict.get("parent", -1)
		var parent_i: int = int(pv) if pv != null else -1
		world[i] = local_now[i] if parent_i < 0 else world[parent_i] * local_now[i]
		if i < nodes.size():
			nodes[i].position = _project(world[i].origin)
	# Any mesh whose own node or an ancestor is animated must be re-projected
	# (e.g. Reed2 Summer/Epoque water-wing meshes under Xform01/02).
	for rec in mesh_records:
		_rebuild_mesh(rec)
	# Particle systems under clip-animated nodes (e.g. Reed2 buff_04 Xform01/02
	# rotating the wine wing) receive the new 3D node transform. The system
	# re-projects every particle from that frame, so positions, billboard axes
	# and mesh bases all follow the animation (no 2D rotation approximation).
	for rec in particle_records:
		var nid := int(rec["node"])
		if nid < 0 or nid >= world.size():
			continue
		var sys = rec["sys"]
		if sys == null or not is_instance_valid(sys):
			continue
		sys.set_node_transform(world[nid])

func _register_mat(nid: int, m: Dictionary, mat: Material, particle: bool) -> void:
	if nid < 0 or not (mat is ShaderMaterial):
		return
	var main: Dictionary = (m.get("textures", {}) as Dictionary).get("_MainTex", {})
	mat_records.append({
		"node": nid, "mat": mat, "particle": particle,
		"disturb": _is_disturb(m),
		"main_color": _is_disturb(m) or _is_anchor(m) or _is_origin(m) or _is_ram(m),
		"color": _color(m), "st": _st(main),
	})

## Material curves are part of the source animation clips (not decoration):
## _MainColor / _TintColor / _MainTex_ST are sampled per frame exactly
## like the transform tracks.
func _apply_mat(nid: int, prop: String, v: float) -> void:
	var parts := prop.split(".")
	if parts.size() < 3:
		return
	var pname := parts[1]
	var comp := parts[2]
	for rec in mat_records:
		if int(rec["node"]) != nid:
			continue
		var mat := rec["mat"] as ShaderMaterial
		if mat == null or not is_instance_valid(mat):
			continue
		if pname.ends_with("_ST"):
			var st: Vector4 = rec["st"]
			match comp:
				"x": st.x = v
				"y": st.y = v
				"z": st.z = v
				"w": st.w = v
			rec["st"] = st
			if pname == "_MainTex_ST":
				mat.set_shader_parameter("main_st", st)
			elif pname == "_DissolveTex_ST":
				mat.set_shader_parameter("dissolve_st", st)
			elif pname == "_DisturbTex_ST":
				mat.set_shader_parameter("disturb_st", st)
		elif pname == "_TintColor" or pname == "_MainColor" or pname == "_Color":
			var c: Color = rec["color"]
			match comp:
				"r": c.r = v
				"g": c.g = v
				"b": c.b = v
				"a": c.a = v
			rec["color"] = c
			if bool(rec["main_color"]):
				mat.set_shader_parameter("main_color", c)
			else:
				mat.set_shader_parameter("tint", c)
		elif pname == "_Opacity":
			mat.set_shader_parameter("opacity", v)
		elif pname == "_BorderWidth":
			mat.set_shader_parameter("border", v)
		elif pname == "_Amount" or pname == "_Amount_02":
			mat.set_shader_parameter("amount", v)
		elif pname == "_IntensityU":
			mat.set_shader_parameter("intensity_u", v)
		elif pname == "_IntensityV":
			mat.set_shader_parameter("intensity_v", v)

func _rebuild_mesh(rec: Dictionary) -> void:
	var mi = rec["mi"]
	if not is_instance_valid(mi):
		return
	var xf: Transform3D = world[int(rec["node"])]
	var pos: Array = rec["pos"]
	var uv0: Array = rec["uv"]
	var cols: Array = rec["cols"]
	var idx: Array = rec["idx"]
	var verts := PackedVector3Array()
	for i in range(0, pos.size() - 2, 3):
		var p := xf * Vector3(float(pos[i]), float(pos[i + 1]), float(pos[i + 2]))
		var s := _project(p)
		verts.append(Vector3(s.x, s.y, 0))
	var uvs := PackedVector2Array()
	for i in range(0, uv0.size() - 1, 2):
		uvs.append(Vector2(float(uv0[i]), float(uv0[i + 1])))
	var cs := PackedColorArray()
	for i in range(0, cols.size() - 3, 4):
		cs.append(Color(float(cols[i]), float(cols[i + 1]), float(cols[i + 2]), float(cols[i + 3])))
	if cs.size() != verts.size():
		cs.resize(verts.size())
		for j in cs.size():
			cs[j] = Color.WHITE
	var ids := PackedInt32Array()
	for i in range(0, idx.size() - 2, 3):
		ids.append(int(idx[i])); ids.append(int(idx[i + 2])); ids.append(int(idx[i + 1]))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_COLOR] = cs
	arrays[Mesh.ARRAY_INDEX] = ids
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	mi.mesh = mesh

func _safe(s: String) -> String:
	return s.replace(" ", "_").replace("(", "").replace(")", "").replace("/", "_")

## Battle-camera pinhole projection of a point in the effect's screen-aligned
## frame: x right, y up, z towards the camera. Returns player-local pixels.
func _project(v: Vector3) -> Vector2:
	var d := cam_depth + v.z
	if d < 0.05:
		d = 0.05
	var k := unit_scale * cam_depth / d
	return Vector2(v.x * k, -v.y * k)

func _project_scale(v: Vector3) -> float:
	var d := cam_depth + v.z
	if d < 0.05:
		d = 0.05
	return unit_scale * cam_depth / d

func _material(index: int) -> Dictionary:
	var mats: Array = desc.get("materials", [])
	return mats[index] if index >= 0 and index < mats.size() else {}

func _tex_path(key) -> String:
	if not (key is String) or key == "":
		return ""
	# `tex_clean/` wins when the alpha-bleed pass has produced it.
	for sub in ["tex_clean/", "tex/"]:
		for ext in [".webp", ".png"]:
			var p: String = _asset_dir() + str(sub) + str(key) + str(ext)
			if ResourceLoader.exists(p):
				return p
	return _asset_dir() + "tex/" + key + ".webp"

func _white_texture() -> Texture2D:
	if _white_texture_cache == null:
		var img := Image.create(4, 4, false, Image.FORMAT_RGBA8)
		img.fill(Color.WHITE)
		_white_texture_cache = ImageTexture.create_from_image(img)
	return _white_texture_cache

func _tex_or_white(key) -> Texture2D:
	var t := _tex(key)
	return t if t != null else _white_texture()

func _tex(key) -> Texture2D:
	var p := _tex_path(key)
	return load(p) if p != "" and ResourceLoader.exists(p) else null

func _num(v, d: float = 0.0) -> float:
	if v is float or v is int:
		return float(v)
	if v is Dictionary:
		if v.has("min") or v.has("max"):
			var r := _range(v)
			return (r[0] + r[1]) * 0.5
		if v.has("value"):
			return float(v["value"])
		if v.has("scalar"):
			return float(v["scalar"])
	if v is Array and v.size() > 0:
		return float(v[0])
	return d

func _range(v) -> Array:
	if v is Dictionary:
		return [float(v.get("min", 0)), float(v.get("max", 0))]
	if v is Array and v.size() >= 2:
		return [float(v[0]), float(v[1])]
	var x := float(v) if v != null else 0.0
	return [x, x]

## Stronghold's behindUnits(): the units sit at order 0; order 0 renderers sort
## with the unit, negative orders go under it, positive orders over it. A 2D
## canvas has tree order as its "distance" tie-break, so order 0 is drawn just
## under the unit (the parent scene places the effect after the character).
## The depth bucket shifts every layer of this effect together, preserving the
## authored order between them (cross-effect ground/over/depth buckets).
func _z(order: int) -> int:
	var o := -1 if order == 0 else order
	var z := int(round(float(BUCKET_Z[clampi(depth_bucket, 0, BUCKET_Z.size() - 1)] + o) * z_scale))
	return mini(z, z_max_relative)

## Applies the bucket to a CanvasItem created by this player and remembers its
## authored order, so a later set_depth_bucket() can re-sort a live effect.
func _z_apply(item: CanvasItem, order: int) -> void:
	if item == null:
		return
	z_items.append({"item": item, "order": order})
	item.z_index = _z(order)

func set_depth_bucket(bucket: int) -> void:
	depth_bucket = clampi(bucket, 0, BUCKET_Z.size() - 1)
	for rec in z_items:
		var item = rec["item"]
		if is_instance_valid(item):
			item.z_index = _z(int(rec["order"]))

func _blend(mat: Dictionary) -> String:
	var passes: Array = mat.get("passes", [])
	if passes.is_empty():
		return "mix"
	var b: Array = passes[0].get("blend", ["SrcAlpha", "OneMinusSrcAlpha"])
	var src := str(b[0]) if b.size() > 0 else "SrcAlpha"
	var dst := str(b[1]) if b.size() > 1 else "OneMinusSrcAlpha"
	if src == "One" and dst == "One":
		return "add"
	if src == "SrcAlpha" and dst == "One":
		return "add"
	return "mix"

func _is_anchor(mat: Dictionary) -> bool:
	return str(mat.get("shader", "")).contains("Disturb Anchor")

func _is_origin(mat: Dictionary) -> bool:
	return str(mat.get("shader", "")).contains("Disturb Origin")

func _is_ram(mat: Dictionary) -> bool:
	return str(mat.get("shader", "")).contains("Ram/")

func _is_disturb(mat: Dictionary) -> bool:
	if _is_anchor(mat) or _is_origin(mat):
		return false
	var sh := str(mat.get("shader", ""))
	return sh.contains("Disturb") or sh.contains("Dissolve")

func _color(mat: Dictionary) -> Color:
	var c: Dictionary = mat.get("colors", {})
	var arr = c.get("_MainColor", c.get("_TintColor", [1, 1, 1, 1]))
	if arr is Array and arr.size() >= 4:
		return Color(float(arr[0]), float(arr[1]), float(arr[2]), float(arr[3]))
	return Color.WHITE

func _st(tex_entry) -> Vector4:
	if tex_entry is Dictionary:
		var st: Array = tex_entry.get("st", [1, 1, 0, 0])
		if st.size() >= 4:
			return Vector4(float(st[0]), float(st[1]), float(st[2]), float(st[3]))
	return Vector4(1, 1, 0, 0)

func _speed(fl: Dictionary, a: String, b: String) -> Vector2:
	var u := float(fl.get(a, 0.0))
	var v := float(fl.get(b, 0.0))
	return Vector2(u, v)

func _anchor_mat(mat: Dictionary) -> Material:
	var fl: Dictionary = mat.get("floats", {})
	var sm := ShaderMaterial.new()
	sm.shader = fx_anchor_add if _blend(mat) == "add" else fx_anchor_mix
	var textures: Dictionary = mat.get("textures", {})
	var main: Dictionary = textures.get("_MainTex", {})
	var dist: Dictionary = textures.get("_DisturTex", {})
	var dist2: Dictionary = textures.get("_DisturTex_02", {})
	var weight: Dictionary = textures.get("_WeightTex", {})
	var diss: Dictionary = textures.get("_DissolveTex", {})
	var main_tex := _tex(main.get("tex"))
	var dist_tex := _tex(dist.get("tex"))
	var dist2_tex := _tex(dist2.get("tex"))
	var weight_tex := _tex(weight.get("tex"))
	var diss_tex := _tex(diss.get("tex"))
	sm.set_shader_parameter("tex", main_tex)
	sm.set_shader_parameter("distur_tex", dist_tex)
	sm.set_shader_parameter("distur_tex_02", dist2_tex)
	sm.set_shader_parameter("weight_tex", weight_tex)
	sm.set_shader_parameter("dissolve_tex", diss_tex)
	sm.set_shader_parameter("main_st", _st(main))
	sm.set_shader_parameter("distur_st", _st(dist))
	sm.set_shader_parameter("distur_st_02", _st(dist2))
	sm.set_shader_parameter("weight_st", _st(weight))
	sm.set_shader_parameter("dissolve_st", _st(diss))
	sm.set_shader_parameter("main_color", _color(mat))
	var tw = mat.get("colors", {}).get("_UVTween", [0, 0, 0, 0])
	if tw is Array and tw.size() >= 4:
		sm.set_shader_parameter("uv_tween", Vector4(float(tw[0]), float(tw[1]), float(tw[2]), float(tw[3])))
	sm.set_shader_parameter("main_color_a_ctrl", float(fl.get("_MainColorACtrl", 0.0)))
	sm.set_shader_parameter("weight_scale", float(fl.get("_Weight", 1.0)))
	sm.set_shader_parameter("intensity_u", float(fl.get("_IntensityU", 0.0)))
	sm.set_shader_parameter("intensity_v", float(fl.get("_IntensityV", 0.0)))
	sm.set_shader_parameter("anchor_u", float(fl.get("_AnchorU", 0.5)))
	sm.set_shader_parameter("anchor_v", float(fl.get("_AnchorV", 0.5)))
	sm.set_shader_parameter("toggle_disturb2", float(fl.get("_ToggleUseDisturb2", 0.0)) if dist2_tex != null else 0.0)
	sm.set_shader_parameter("intensity_u_02", float(fl.get("_IntensityU_02", 0.0)))
	sm.set_shader_parameter("intensity_v_02", float(fl.get("_IntensityV_02", 0.0)))
	sm.set_shader_parameter("anchor_u_02", float(fl.get("_AnchorU_02", 0.5)))
	sm.set_shader_parameter("anchor_v_02", float(fl.get("_AnchorV_02", 0.5)))
	sm.set_shader_parameter("toggle_dissolve", float(fl.get("_ToggleUseDissolve", 0.0)))
	sm.set_shader_parameter("amount", float(fl.get("_Amount", 0.5)))
	sm.set_shader_parameter("border", float(fl.get("_BorderWidth", 0.1)))
	sm.set_shader_parameter("has_weight", 1.0 if weight_tex != null else 0.0)
	sm.set_shader_parameter("has_dissolve", 1.0 if diss_tex != null else 0.0)
	return sm

## Basic-family material for the CPU particle quads (per-particle UVs).
func _particle_mat(mat: Dictionary) -> Material:
	if _is_anchor(mat):
		return _anchor_mat(mat)
	if _is_origin(mat):
		return _origin_mat(mat)
	if _is_ram(mat):
		return _ram_mat(mat)
	var fl: Dictionary = mat.get("floats", {})
	var sm := ShaderMaterial.new()
	sm.shader = fx_add if _blend(mat) == "add" else fx_mix
	var main: Dictionary = (mat.get("textures", {}) as Dictionary).get("_MainTex", {})
	sm.set_shader_parameter("tex", _tex_or_white(main.get("tex")))
	sm.set_shader_parameter("main_st", _st(main))
	sm.set_shader_parameter("main_speed", _speed(fl, "_MainUSpeed", "_MainVSpeed"))
	# Disturb materials encode the same ×2 in _MainColor; the basic family
	# already does ×2, so a white tint avoids double-diming the splash.
	sm.set_shader_parameter("tint", Color(1, 1, 1, 1) if _is_disturb(mat) else _color(mat))
	sm.set_shader_parameter("channel", int(fl.get("_MainTexChannel", 0)))
	return sm

## CVS variant for Disturb/Dissolve particles: the CPU particle mesh carries
## t0/t1/t2 in CUSTOM0/CUSTOM1 and the shader runs the full disturbCd math.
func _particle_cvs_mat(mat: Dictionary) -> Material:
	var fl: Dictionary = mat.get("floats", {})
	var sm := ShaderMaterial.new()
	sm.shader = fx_cvs_add if _blend(mat) == "add" else fx_cvs_mix
	var textures: Dictionary = mat.get("textures", {})
	var main: Dictionary = textures.get("_MainTex", {})
	var diss: Dictionary = textures.get("_DissolveTex", {})
	var dist: Dictionary = textures.get("_DisturbTex", {})
	var weight: Dictionary = textures.get("_WeightTex", {})
	var main_tex := _tex(main.get("tex"))
	var diss_tex := _tex(diss.get("tex"))
	var dist_tex := _tex(dist.get("tex"))
	var weight_tex := _tex(weight.get("tex"))
	sm.set_shader_parameter("tex", main_tex)
	sm.set_shader_parameter("dissolve_tex", diss_tex)
	sm.set_shader_parameter("disturb_tex", dist_tex)
	sm.set_shader_parameter("weight_tex", weight_tex)
	sm.set_shader_parameter("main_st", _st(main))
	sm.set_shader_parameter("dissolve_st", _st(diss))
	sm.set_shader_parameter("disturb_st", _st(dist))
	sm.set_shader_parameter("weight_st", _st(weight))
	var ram: Dictionary = textures.get("_RamTex", {})
	var ram_tex := _tex(ram.get("tex"))
	sm.set_shader_parameter("ram_tex", ram_tex)
	sm.set_shader_parameter("ram_st", _st(ram))
	sm.set_shader_parameter("has_ram", 1.0 if ram_tex != null else 0.0)
	sm.set_shader_parameter("ram_channel", int(fl.get("_RamTexChannel", 0)))
	sm.set_shader_parameter("influence_main_uv", float(fl.get("_DisturbInfluenceMainUV", 0.0)))
	sm.set_shader_parameter("main_color", _color(mat))
	sm.set_shader_parameter("main_speed", _speed(fl, "_MainUSpeed", "_MainVSpeed"))
	sm.set_shader_parameter("dissolve_speed", _speed(fl, "_DissolveUSpeed", "_DissolveVSpeed"))
	sm.set_shader_parameter("disturb_speed", _speed(fl, "_DisturbUSpeed", "_DisturbVSpeed"))
	sm.set_shader_parameter("opacity", float(fl.get("_Opacity", 1.0)))
	sm.set_shader_parameter("amount", float(fl.get("_Amount", 0.0)))
	sm.set_shader_parameter("border", float(fl.get("_BorderWidth", 0.1)))
	sm.set_shader_parameter("intensity_u", float(fl.get("_IntensityU", 0.0)))
	sm.set_shader_parameter("intensity_v", float(fl.get("_IntensityV", 0.0)))
	sm.set_shader_parameter("influence_dissolve_uv", float(fl.get("_DisturbInfluenceDissolveUV", 0.0)))
	sm.set_shader_parameter("disturb_scale", float(fl.get("_DisturbScale", 1.0)))
	sm.set_shader_parameter("has_disturb", 1.0 if dist_tex != null else 0.0)
	sm.set_shader_parameter("has_weight", 1.0 if weight_tex != null else 0.0)
	sm.set_shader_parameter("has_dissolve", 1.0 if diss_tex != null else 0.0)
	sm.set_shader_parameter("main_channel", int(fl.get("_MainTexChannel", 0)))
	sm.set_shader_parameter("dissolve_channel", int(fl.get("_DissolvTexChannel", 0)))
	sm.set_shader_parameter("disturb_channel", int(fl.get("_DisturbTexChannel", 0)))
	return sm

func _ram_mat(mat: Dictionary) -> Material:
	var fl: Dictionary = mat.get("floats", {})
	var sm := ShaderMaterial.new()
	sm.shader = fx_ram_add if _blend(mat) == "add" else fx_ram_mix
	var textures: Dictionary = mat.get("textures", {})
	var main: Dictionary = textures.get("_MainTex", {})
	var ram: Dictionary = textures.get("_RamTex", {})
	var dist: Dictionary = textures.get("_DisturbTex", {})
	var diss: Dictionary = textures.get("_DissolveTex", {})
	var main_tex := _tex(main.get("tex"))
	var ram_tex := _tex(ram.get("tex"))
	var dist_tex := _tex(dist.get("tex"))
	var diss_tex := _tex(diss.get("tex"))
	sm.set_shader_parameter("tex", main_tex)
	sm.set_shader_parameter("ram_tex", ram_tex)
	sm.set_shader_parameter("disturb_tex", dist_tex)
	sm.set_shader_parameter("dissolve_tex", diss_tex)
	sm.set_shader_parameter("main_st", _st(main))
	sm.set_shader_parameter("ram_st", _st(ram))
	sm.set_shader_parameter("disturb_st", _st(dist))
	sm.set_shader_parameter("dissolve_st", _st(diss))
	sm.set_shader_parameter("main_color", _color(mat))
	sm.set_shader_parameter("main_speed", _speed(fl, "_MainUSpeed", "_MainVSpeed"))
	sm.set_shader_parameter("disturb_speed", _speed(fl, "_DisturbUSpeed", "_DisturbVSpeed"))
	sm.set_shader_parameter("dissolve_speed", _speed(fl, "_DissolveUSpeed", "_DissolveVSpeed"))
	sm.set_shader_parameter("intensity_u", float(fl.get("_IntensityU", 0.0)))
	sm.set_shader_parameter("intensity_v", float(fl.get("_IntensityV", 0.0)))
	sm.set_shader_parameter("influence_main_uv", float(fl.get("_DisturbInfluenceMainUV", 0.0)))
	sm.set_shader_parameter("influence_dissolve_uv", float(fl.get("_DisturbInfluenceDissolveUV", 0.0)))
	sm.set_shader_parameter("opacity", float(fl.get("_Opacity", 1.0)))
	sm.set_shader_parameter("amount", float(fl.get("_Amount", 0.0)))
	sm.set_shader_parameter("border", float(fl.get("_BorderWidth", 0.1)))
	sm.set_shader_parameter("has_ram", 1.0 if ram_tex != null else 0.0)
	sm.set_shader_parameter("has_disturb", 1.0 if dist_tex != null else 0.0)
	sm.set_shader_parameter("has_dissolve", 1.0 if diss_tex != null else 0.0)
	sm.set_shader_parameter("main_channel", int(fl.get("_MainTexChannel", 0)))
	sm.set_shader_parameter("ram_channel", int(fl.get("_RamTexChannel", 0)))
	sm.set_shader_parameter("disturb_channel", int(fl.get("_DisturbTexChannel", 0)))
	sm.set_shader_parameter("dissolve_channel", int(fl.get("_DissolvTexChannel", 0)))
	return sm

func _origin_mat(mat: Dictionary) -> Material:
	var fl: Dictionary = mat.get("floats", {})
	var sm := ShaderMaterial.new()
	sm.shader = fx_origin_add if _blend(mat) == "add" else fx_origin_mix
	var textures: Dictionary = mat.get("textures", {})
	var main: Dictionary = textures.get("_MainTex", {})
	var dist: Dictionary = textures.get("_DisturTex", {})
	sm.set_shader_parameter("tex", _tex_or_white(main.get("tex")))
	sm.set_shader_parameter("distur_tex", _tex(dist.get("tex")))
	sm.set_shader_parameter("main_st", _st(main))
	sm.set_shader_parameter("distur_st", _st(dist))
	sm.set_shader_parameter("main_color", _color(mat))
	sm.set_shader_parameter("intensity_u", float(fl.get("_IntensityU", 0.0)))
	sm.set_shader_parameter("intensity_v", float(fl.get("_IntensityV", 0.0)))
	var fs := _speed(fl, "_DisturbUSpeed", "_DisturbVSpeed")
	if fs.length() > 0.0001:
		sm.set_shader_parameter("flow_speed", fs)
	return sm

func _mat(mat: Dictionary) -> Material:
	var fl: Dictionary = mat.get("floats", {})
	var blend := _blend(mat)
	var sm := ShaderMaterial.new()
	if _is_anchor(mat):
		return _anchor_mat(mat)
	if _is_origin(mat):
		return _origin_mat(mat)
	if _is_ram(mat):
		return _ram_mat(mat)
	if _is_disturb(mat):
		sm.shader = fx_disturb_add if blend == "add" else fx_disturb_mix
		var textures: Dictionary = mat.get("textures", {})
		var main: Dictionary = textures.get("_MainTex", {})
		var diss: Dictionary = textures.get("_DissolveTex", {})
		var dist: Dictionary = textures.get("_DisturbTex", {})
		var weight: Dictionary = textures.get("_WeightTex", {})
		var main_tex := _tex(main.get("tex"))
		var diss_tex := _tex(diss.get("tex"))
		var dist_tex := _tex(dist.get("tex"))
		var weight_tex := _tex(weight.get("tex"))
		sm.set_shader_parameter("tex", main_tex)
		sm.set_shader_parameter("dissolve_tex", diss_tex)
		sm.set_shader_parameter("disturb_tex", dist_tex)
		sm.set_shader_parameter("weight_tex", weight_tex)
		sm.set_shader_parameter("main_st", _st(main))
		sm.set_shader_parameter("dissolve_st", _st(diss))
		sm.set_shader_parameter("disturb_st", _st(dist))
		sm.set_shader_parameter("weight_st", _st(weight))
		sm.set_shader_parameter("main_color", _color(mat))
		sm.set_shader_parameter("main_speed", _speed(fl, "_MainUSpeed", "_MainVSpeed"))
		sm.set_shader_parameter("dissolve_speed", _speed(fl, "_DissolveUSpeed", "_DissolveVSpeed"))
		sm.set_shader_parameter("disturb_speed", _speed(fl, "_DisturbUSpeed", "_DisturbVSpeed"))
		sm.set_shader_parameter("opacity", float(fl.get("_Opacity", 1.0)))
		sm.set_shader_parameter("amount", float(fl.get("_Amount", 0.5)))
		sm.set_shader_parameter("border", float(fl.get("_BorderWidth", 0.1)))
		sm.set_shader_parameter("intensity_u", float(fl.get("_IntensityU", 0.0)))
		sm.set_shader_parameter("intensity_v", float(fl.get("_IntensityV", 0.0)))
		sm.set_shader_parameter("influence_dissolve_uv", float(fl.get("_DisturbInfluenceDissolveUV", 0.0)))
		sm.set_shader_parameter("has_disturb", 1.0 if dist_tex != null else 0.0)
		sm.set_shader_parameter("has_weight", 1.0 if weight_tex != null else 0.0)
		sm.set_shader_parameter("has_dissolve", 1.0 if diss_tex != null else 0.0)
		sm.set_shader_parameter("main_channel", int(fl.get("_MainTexChannel", 0)))
		sm.set_shader_parameter("dissolve_channel", int(fl.get("_DissolvTexChannel", 0)))
		sm.set_shader_parameter("disturb_channel", int(fl.get("_DisturbTexChannel", 0)))
	else:
		sm.shader = fx_add if blend == "add" else fx_mix
		var textures: Dictionary = mat.get("textures", {})
		var main: Dictionary = textures.get("_MainTex", {})
		sm.set_shader_parameter("tex", _tex_or_white(main.get("tex")))
		sm.set_shader_parameter("main_st", _st(main))
		sm.set_shader_parameter("main_speed", _speed(fl, "_MainUSpeed", "_MainVSpeed"))
		var tint = mat.get("colors", {}).get("_TintColor", [1, 1, 1, 1])
		if tint is Array and tint.size() >= 4:
			sm.set_shader_parameter("tint", Color(float(tint[0]), float(tint[1]), float(tint[2]), float(tint[3])))
		sm.set_shader_parameter("channel", int(fl.get("_MainTexChannel", 0)))
	return sm

func _load_mesh_json(path: String) -> Dictionary:
	if not FileAccess.file_exists(path):
		return {}
	var f := FileAccess.open(path, FileAccess.READ)
	var d = JSON.parse_string(f.get_as_text())
	return d if d is Dictionary else {}

func _add_mesh(n: Dictionary, xf: Transform3D) -> void:
	var r: Dictionary = n.get("meshRenderer", {})
	if r.get("m_Enabled", true) == false:
		return
	var mats: Array = r.get("materials", [0])
	if mats.is_empty() or mats[0] == null:
		return
	var m: Dictionary = _material(int(mats[0]))
	if _unsupported_double_dissolve(m):
		return
	var mesh_name := str(n.get("meshFilter", ""))
	var path := _quad_path() if mesh_name.begins_with("builtin:") else _asset_dir() + "mesh/" + mesh_name + ".json"
	var d := _load_mesh_json(path)
	if d.is_empty():
		return
	# Two on-disk schemas: fx.py (`positions/uv0/submeshes`) and the
	# AssetStudio default-mesh dump (`vertices/uv/indices`).
	var pos: Array = d.get("positions", d.get("vertices", []))
	var uv0: Array = d.get("uv0", d.get("uv", []))
	var cols: Array = d.get("colors", [])
	var idx: Array = []
	if d.has("submeshes"):
		var subs: Array = d.get("submeshes", [])
		idx = subs[0] if subs.size() > 0 else []
	elif d.has("indices"):
		idx = d.get("indices", [])
	if pos.is_empty() or idx.is_empty():
		return
	var verts := PackedVector3Array()
	for i in range(0, pos.size() - 2, 3):
		var p := xf * Vector3(float(pos[i]), float(pos[i + 1]), float(pos[i + 2]))
		var s := _project(p)
		verts.append(Vector3(s.x, s.y, 0))
	var uvs := PackedVector2Array()
	for i in range(0, uv0.size() - 1, 2):
		uvs.append(Vector2(float(uv0[i]), float(uv0[i + 1])))
	var cs := PackedColorArray()
	for i in range(0, cols.size() - 3, 4):
		cs.append(Color(float(cols[i]), float(cols[i + 1]), float(cols[i + 2]), float(cols[i + 3])))
	if cs.size() != verts.size():
		cs.resize(verts.size())
		for i in range(cs.size()):
			cs[i] = Color.WHITE
	var ids := PackedInt32Array()
	for i in range(0, idx.size() - 2, 3):
		ids.append(int(idx[i])); ids.append(int(idx[i + 2])); ids.append(int(idx[i + 1]))
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_COLOR] = cs
	arrays[Mesh.ARRAY_INDEX] = ids
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	var mi := MeshInstance2D.new()
	mi.mesh = mesh
	var mesh_mat := _mat(m)
	mi.material = mesh_mat
	_register_mat(int(n.get("id", -1)), m, mesh_mat, false)
	_z_apply(mi, int(r.get("m_SortingOrder", 0)))
	add_child(mi)
	if int(n.get("id", -1)) >= 0:
		mesh_records.append({
			"node": int(n["id"]), "mi": mi,
			"pos": pos, "uv": uv0, "cols": cols, "idx": idx,
		})

func _gradient_desc(g: Dictionary) -> Gradient:
	var out := Gradient.new()
	var src = g.get("gradient", g)
	var color: Array = src.get("color", []) if src is Dictionary else []
	var alpha: Array = src.get("alpha", []) if src is Dictionary else []
	var offs := PackedFloat32Array()
	var cols := PackedColorArray()
	for i in color.size():
		if not (color[i] is Array): continue
		var t := clampf(float(color[i][0]), 0, 1)
		var c: Array = color[i]
		var a := 1.0
		for al in alpha:
			if al is Array and absf(float(al[0]) - t) < 0.02: a = float(al[1])
		offs.append(t)
		cols.append(Color(float(c[1]), float(c[2]), float(c[3]), a))
	if offs.size() == 0:
		offs = PackedFloat32Array([0, 1]); cols = PackedColorArray([Color.WHITE, Color.WHITE])
	out.offsets = offs; out.colors = cols
	return out


## "Dissolve Add Double" materials carry _DissolveTex_01/02 + _Amount_01/02
## instead of the single _DissolveTex the port implements. Rendering them as
## an unmasked additive quad produces a solid white rectangle, so skip them
## until the two-mask variant is supported.
func _unsupported_double_dissolve(mat: Dictionary) -> bool:
	var sh := str(mat.get("shader", ""))
	if not sh.contains("Dissolve") or not sh.contains("Double"):
		return false
	var textures: Dictionary = mat.get("textures", {})
	if textures.has("_DissolveTex") and _tex((textures["_DissolveTex"] as Dictionary).get("tex")) != null:
		return false
	var t1: Dictionary = textures.get("_DissolveTex_01", {})
	var t2: Dictionary = textures.get("_DissolveTex_02", {})
	return t1.get("tex") != null or t2.get("tex") != null

func _add_particles(n: Dictionary, xf: Transform3D) -> void:
	var ps: Dictionary = n.get("particleSystem", {})
	if random_seed_offset != 0:
		ps = ps.duplicate()
		ps["randomSeed"] = int(ps.get("randomSeed", 0)) + random_seed_offset
	var pr: Dictionary = n.get("particleSystemRenderer", {})
	if pr.get("m_Enabled", true) == false:
		return
	var mats: Array = pr.get("materials", [])
	if mats.is_empty() or mats[0] == null:
		return
	var m: Dictionary = _material(int(mats[0]))
	if _unsupported_double_dissolve(m):
		return
	var tex := _tex_or_white((m.get("textures", {}).get("_MainTex", {}) as Dictionary).get("tex"))
	if tex == null:
		return
	var origin0 := _project(xf.origin)
	var s0 := _project_scale(xf.origin)
	var pmat: Material = _particle_mat(m)
	if _is_disturb(m):
		# CVS materials need the per-particle custom streams; the others use
		# the full non-CVS disturb/dissolve shader (the custom mesh carries the
		# sheet UVs), not the basic approximation.
		pmat = _particle_cvs_mat(m) if bool(pr.get("m_UseCustomVertexStreams", false)) else _mat(m)
	_register_mat(int(n.get("id", -1)), m, pmat, true)
	var rmode := int(pr.get("m_RenderMode", 0))
	var md := {}
	if rmode == 4 and pr.get("m_Mesh") is Dictionary:
		var mesh_name := str(pr["m_Mesh"].get("mesh", ""))
		if mesh_name != "":
			md = _load_mesh_json(_asset_dir() + "mesh/" + mesh_name + ".json")
	# Mesh-shape emitters sample a real vertex (and normal) in 3D.
	var shape_md := {}
	var shape0: Dictionary = ps.get("ShapeModule", {})
	if int(shape0.get("type", -1)) == 6 and shape0.get("m_Mesh") is Dictionary:
		var sm_name := str(shape0["m_Mesh"].get("mesh", ""))
		if sm_name != "":
			shape_md = _load_mesh_json(_asset_dir() + "mesh/" + sm_name + ".json")
	var sys = particle_script.new()
	sys.setup(ps, pr, tex, PackedVector2Array(), s0,
		_z(int(pr.get("m_SortingOrder", 0))), pmat, rmode, md,
		xf, unit_scale, cam_depth, shape_md, force_world_particles)
	sys.position = origin0
	_z_apply(sys, int(pr.get("m_SortingOrder", 0)))
	add_child(sys)
	particle_records.append({"sys": sys, "node": int(n.get("id", -1)), "base": xf})

func _curve(keys) -> Curve:
	var c := Curve.new(); c.bake_resolution = 32
	var pairs: Array = []
	if keys is Array:
		for k in keys:
			if k is Array and k.size() >= 2:
				pairs.append([clampf(float(k[0]), 0, 1), maxf(float(k[1]), 0)])
			elif k is Dictionary:
				pairs.append([clampf(float(k.get("time", 0)), 0, 1), maxf(float(k.get("value", 0)), 0)])
	pairs.sort_custom(func(a, b): return a[0] < b[0])
	if pairs.is_empty(): pairs = [[0, 1], [1, 1]]
	for pair in pairs: c.add_point(Vector2(pair[0], pair[1]))
	return c

## TrailRenderer: a 3D ribbon through the node's world positions. Points are
## born at the node, age for m_Time seconds, and every ribbon vertex is
## projected through the same pinhole as the particles (geom.js buildRibbon).
func _add_trail(n: Dictionary, xf: Transform3D) -> void:
	var trd: Dictionary = n.get("trailRenderer", {})
	if trd.get("m_Enabled", true) == false or trd.get("m_Emitting", true) == false:
		return
	var mats: Array = trd.get("materials", [])
	if mats.is_empty() or mats[0] == null:
		return
	var m: Dictionary = _material(int(mats[0]))
	var par: Dictionary = trd.get("m_Parameters", {})
	var mi := MeshInstance2D.new()
	mi.material = _mat(m)
	_register_mat(int(n.get("id", -1)), m, mi.material, false)
	_z_apply(mi, int(trd.get("m_SortingOrder", 0)))
	add_child(mi)
	var rec := {
		"mi": mi, "node": int(n.get("id", -1)), "base": xf,
		"pts": PackedVector3Array(), "ages": PackedFloat32Array(),
		"life": maxf(float(trd.get("m_Time", 0.2)), 0.01),
		"min": maxf(float(trd.get("m_MinVertexDistance", 0.05)), 0.0001),
		"width": float(par.get("widthMultiplier", 0.2)),
		"width_curve": _curve(par.get("widthCurve", [])),
		"grad": _gradient_desc(par["colorGradient"]) if par.get("colorGradient") is Dictionary else null,
		"tex_mode": int(par.get("textureMode", 0)),
		"kind": "trail",
	}
	trail_records.append(rec)

## LineRenderer: the authored static polyline (m_Positions in node or world
## space), rebuilt as a camera-facing 3D ribbon.
func _add_line(n: Dictionary, xf: Transform3D) -> void:
	var lrd: Dictionary = n.get("lineRenderer", {})
	if lrd.get("m_Enabled", true) == false:
		return
	var mats: Array = lrd.get("materials", [])
	if mats.is_empty() or mats[0] == null:
		return
	var m: Dictionary = _material(int(mats[0]))
	var par: Dictionary = lrd.get("m_Parameters", {})
	var mi := MeshInstance2D.new()
	mi.material = _mat(m)
	_register_mat(int(n.get("id", -1)), m, mi.material, false)
	_z_apply(mi, int(lrd.get("m_SortingOrder", 0)))
	add_child(mi)
	var rec := {
		"mi": mi, "node": int(n.get("id", -1)), "base": xf,
		"width": float(par.get("widthMultiplier", 0.2)),
		"width_curve": _curve(par.get("widthCurve", [])),
		"grad": _gradient_desc(par["colorGradient"]) if par.get("colorGradient") is Dictionary else null,
		"tex_mode": int(par.get("textureMode", 0)),
		"kind": "line",
		"world": bool(lrd.get("m_UseWorldSpace", false)),
		"loop": bool(lrd.get("m_Loop", false)),
		"positions": lrd.get("m_Positions", []),
	}
	trail_records.append(rec)

func _process(delta: float) -> void:
	time += delta
	_apply_clips()
	_update_ribbons(delta)

func _update_ribbons(delta: float) -> void:
	for rec in trail_records:
		var mi: MeshInstance2D = rec["mi"]
		if not is_instance_valid(mi):
			continue
		var nid := int(rec["node"])
		var xf: Transform3D = world[nid] if nid >= 0 and nid < world.size() else rec["base"]
		if rec["kind"] == "line":
			_build_line(rec, xf)
			continue
		var pts: PackedVector3Array = rec["pts"]
		var ages: PackedFloat32Array = rec["ages"]
		for i in ages.size():
			ages[i] += delta
		while ages.size() > 0 and ages[0] > float(rec["life"]):
			pts.remove_at(0)
			ages.remove_at(0)
		var head := xf.origin
		if pts.is_empty() or head.distance_to(pts[pts.size() - 1]) >= float(rec["min"]):
			pts.append(head)
			ages.append(0.0)
		rec["pts"] = pts
		rec["ages"] = ages
		if pts.size() < 2:
			mi.visible = false
			continue
		mi.visible = true
		# Newest first: the head is u = 0.
		var ordered := PackedVector3Array()
		var ws := PackedFloat32Array()
		for i in range(pts.size() - 1, -1, -1):
			ordered.append(pts[i])
			ws.append(clampf(ages[i] / maxf(float(rec["life"]), 1e-4), 0.0, 1.0))
		mi.mesh = _ribbon_mesh(ordered, ws, rec, false)

func _build_line(rec: Dictionary, xf: Transform3D) -> void:
	var mi: MeshInstance2D = rec["mi"]
	var src: Array = rec["positions"]
	if src.size() < 2:
		mi.visible = false
		return
	var pts := PackedVector3Array()
	for v in src:
		if not (v is Array) or v.size() < 3:
			continue
		var lp := Vector3(float(v[0]), float(v[1]), float(v[2]))
		pts.append(lp if bool(rec["world"]) else xf * lp)
	var n := pts.size()
	if n < 2:
		mi.visible = false
		return
	# Total length for the Stretch u coordinate.
	var dist := PackedFloat32Array()
	dist.resize(n)
	var total := 0.0
	dist[0] = 0.0
	for i in range(1, n):
		total += pts[i].distance_to(pts[i - 1])
		dist[i] = total
	var us := PackedFloat32Array()
	us.resize(n)
	for i in n:
		us[i] = clampf(dist[i] / maxf(total, 1e-5), 0.0, 1.0)
	mi.visible = true
	mi.mesh = _ribbon_mesh(pts, us, rec, bool(rec["loop"]), dist)

## Camera-facing ribbon through 3D points (player-local space). `us` is the
## gradient coordinate (0 head … 1 tail); `dists` switches the texture u to
## world distance for the Tile texture mode.
func _ribbon_mesh(pts: PackedVector3Array, us: PackedFloat32Array, rec: Dictionary,
		closed: bool, dists := PackedFloat32Array()) -> ArrayMesh:
	var n := pts.size()
	var verts := PackedVector3Array()
	var uvs := PackedVector2Array()
	var cols := PackedColorArray()
	var idx := PackedInt32Array()
	verts.resize(n * 2); uvs.resize(n * 2); cols.resize(n * 2)
	var cam_pos := Vector3(0, 0, -cam_depth)
	var wc := rec["width_curve"] as Curve
	var grad = rec["grad"]
	var tm := int(rec["tex_mode"])
	var tile := tm in [1, 2, 3]
	for k in n:
		var a := maxi(0, k - 1)
		var b := mini(n - 1, k + 1)
		var tangent := pts[b] - pts[a]
		if closed and k == n - 1:
			tangent = pts[0] - pts[n - 2] if n > 1 else tangent
		if tangent.length() < 1e-6:
			tangent = Vector3(0, 0, 1)
		tangent = tangent.normalized()
		var view := pts[k] - cam_pos
		var across := tangent.cross(view)
		if across.length() < 1e-5:
			across = tangent.cross(Vector3(0, 1, 0))
		across = across.normalized()
		var u := us[k] if k < us.size() else float(k) / float(maxi(n - 1, 1))
		var cw := wc.sample(clampf(u, 0.0, 1.0)) if wc != null else 1.0
		var hw := maxf(float(rec["width"]) * cw * 0.5, 0.0)
		var col: Color = grad.sample(clampf(u, 0.0, 1.0)) if grad != null else Color.WHITE
		var tex_u := (float(dists[k]) if tile and dists.size() >= n else u)
		var p0: Vector2 = _project(pts[k] + across * hw)
		var p1: Vector2 = _project(pts[k] - across * hw)
		verts[k * 2] = Vector3(p0.x, p0.y, 0)
		verts[k * 2 + 1] = Vector3(p1.x, p1.y, 0)
		uvs[k * 2] = Vector2(tex_u, 1.0)
		uvs[k * 2 + 1] = Vector2(tex_u, 0.0)
		cols[k * 2] = col
		cols[k * 2 + 1] = col
	var seg := n if closed else n - 1
	idx.resize(seg * 6)
	for k in seg:
		var a := k * 2
		var b := ((k + 1) % n) * 2
		var o := k * 6
		idx[o] = a; idx[o + 1] = a + 1; idx[o + 2] = b
		idx[o + 3] = b; idx[o + 4] = a + 1; idx[o + 5] = b + 1
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_COLOR] = cols
	arrays[Mesh.ARRAY_INDEX] = idx
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays)
	return mesh
