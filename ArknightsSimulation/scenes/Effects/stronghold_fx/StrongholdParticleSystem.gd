extends Node2D

## CPU particle system for the Stronghold descriptors, ported from
## Stronghold-Protocol's render/vfx/{psys,shapes,geom}.js.
##
## Simulation is in 3D, in the emitter's local space (Unity units), and every
## vertex is projected through the battle-camera pinhole before it is written to
## the canvas mesh:
##   - ShapeModule samples a 3D birth point AND direction (sphere/cone/box/
##     circle/donut/mesh...); startSpeed runs along that direction.
##   - Velocity / Force / Noise / gravity are 3D vectors; moveWithTransform=1
##     switches the particles to world space (they stay put when the emitter
##     moves, as Unity does).
##   - Billboards use the authored renderAlignment (view / local / world /
##     facing / vertical / horizontal / velocity) with real 3D ax/ay axes; each
##     corner is projected independently, so perspective and depth parallax are
##     preserved. Stretched billboards run along the 3D velocity.
##   - Mesh particles use the full 3×3 basis: frame · Euler(rotation) · size,
##     then every mesh vertex is projected.
##   - Texture sheets advance per particle lifetime (t = age/life), not in
##     lockstep with the system clock.
##   - Particles are sorted by the renderer's m_SortMode before the single
##     ArrayMesh is built (painter order inside the effect).

const CAM_EPS := 0.05

var ps: Dictionary
var pr: Dictionary
var tex: Texture2D
var s_at := 100.0
var z := 0
var pmat: Material

## Virtual battle camera: pinhole at (0, 0, -cam_depth) looking +Z, with
## `unit_scale` pixels per Unity unit at z = 0. Same model as the player's
## `_project`, so a node origin lands exactly on the player node.
var unit_scale := 100.0
var cam_depth := 16.0
var node_xf := Transform3D.IDENTITY
var origin_screen := Vector2.ZERO
var node_scale := Vector3.ONE
var mirror := 1.0

var life_min := 1.0
var life_max := 1.0
var size_min := 0.1
var size_max := 0.1
var size3d := false
var size_y_min := 0.1
var size_y_max := 0.1
var size_z_min := 0.1
var size_z_max := 0.1
var size_y_mult_min := 1.0
var size_y_mult_max := 1.0
var size_z_mult_min := 1.0
var size_z_mult_max := 1.0
var size_sep := false
var max_size := 0.5
var max_particles := 1000
var render_mode := "billboard"
var align_mode := "view"
var length_scale := 2.0
var velocity_scale := 0.0
var pivot := Vector3.ZERO
var flip := Vector2.ZERO
var color_min := Color.WHITE
var color_max := Color.WHITE
var gravity := Vector3.ZERO
var gravity_world := Vector3.ZERO
var force := Vector3.ZERO
var force_world := Vector3.ZERO
var damping := 0.0
var speed_min := 0.0
var speed_max := 0.0
var vel_min := Vector3.ZERO
var vel_max := Vector3.ZERO
var vel_axes: Array = []
var vel_active := false
var vel_speed := 1.0
var vel_in_world := false
var rot_min := Vector3.ZERO
var rot_max := Vector3.ZERO
var rot_sep := false
var rot_curve: Dictionary = {}
var start_rot_min := Vector3.ZERO
var start_rot_max := Vector3.ZERO
var randomize_rot_dir := 0.0
var start_speed_min := 0.0
var start_speed_max := 0.0
var noise_on := false
var noise_freq := 0.3
var noise_scroll := 0.1
var noise_pos := 1.0
var noise_strength := 0.1
var noise_damping := false
var noise_strength_y := 1.0
var noise_strength_z := 1.0
var color_grad: Gradient
var size_curve_x: Curve
var size_curve_y: Curve
var size_curve_z: Curve
var rate := 0.0
var bursts: Array = []
var uv: Dictionary = {}
var custom_streams: Array = []
var cvs_enabled := false
var one_shot := false
var prewarm := false
var delay := 0.0
var loop := false
var duration := 1.0
var loop_time := 0.0
var world_space := false
var screen_global := false
var force_world_particles := false
var player: Node2D
var sort_mode := 0

var shape: Dictionary = {}
var shape_mesh: Dictionary = {}
var shape_basis := Basis.IDENTITY
var shape_origin := Vector3.ZERO
var shape_scale := Vector3.ONE
var shape_type := -1
var shape_radius := 0.0
var shape_thickness := 1.0
var shape_arc := 360.0
var shape_angle := 25.0
var shape_length := 5.0
var shape_donut := 0.2
var shape_random_dir := 0.0
var shape_spherical_dir := 0.0
var shape_random_pos := 0.0
var shape_placement := 0
var shape_shell := false

var parts: Array = []
var time := 0.0
var emit_acc := 0.0
var started := false
var rng := RandomNumberGenerator.new()
var mesh_inst: MeshInstance2D
var render_mode_id := 0
var mesh_data: Dictionary = {}

## Builds one instance from a descriptor node (module data + renderer).
## `points` is kept for backwards compatibility with old installed scenes;
## the new shape sampler derives the birth points itself.
func setup(p_ps: Dictionary, p_pr: Dictionary, p_tex: Texture2D, points: PackedVector2Array,
		p_s_at: float, p_z: int, p_pmat: Material, p_rmode := 0, p_mesh := {},
		p_xf := Transform3D.IDENTITY, p_unit := 0.0, p_cam := 16.0, p_shape_mesh := {}, p_force_world := false) -> void:
	ps = p_ps
	pr = p_pr
	tex = p_tex
	s_at = p_s_at
	z = p_z
	pmat = p_pmat
	render_mode_id = p_rmode
	mesh_data = p_mesh
	shape_mesh = p_shape_mesh
	unit_scale = p_unit if p_unit > 0.0 else p_s_at
	cam_depth = p_cam
	world_space = int(ps.get("moveWithTransform", 0)) == 1
	force_world_particles = p_force_world
	rng.seed = int(ps.get("randomSeed", 0)) + 7919
	set_node_transform(p_xf)

	var ini: Dictionary = ps.get("InitialModule", {})
	var life := _range(ini.get("startLifetime", 1.0))
	life_min = maxf(minf(life[0], life[1]), 0.01)
	life_max = maxf(life[0], life[1])
	var sz := _range(ini.get("startSize", 0.1))
	size_min = minf(sz[0], sz[1])
	size_max = maxf(sz[0], sz[1])
	# Unity: when Size 3D is off, startSizeY/Z are multipliers of startSize.
	size3d = bool(ini.get("size3D", false))
	var szy := _range(ini.get("startSizeY", 1.0))
	var szz := _range(ini.get("startSizeZ", 1.0))
	if size3d:
		size_y_min = minf(szy[0], szy[1])
		size_y_max = maxf(szy[0], szy[1])
		size_z_min = minf(szz[0], szz[1])
		size_z_max = maxf(szz[0], szz[1])
	else:
		size_y_mult_min = minf(szy[0], szy[1])
		size_y_mult_max = maxf(szy[0], szy[1])
		size_z_mult_min = minf(szz[0], szz[1])
		size_z_mult_max = maxf(szz[0], szz[1])
	max_size = float(pr.get("m_MaxParticleSize", 0.5))
	max_particles = maxi(1, int(_num(ini.get("maxNumParticles", 1000.0), 1000.0)))
	screen_global = render_mode_id != 4 and (world_space or (force_world_particles and max_particles > 1))
	render_mode = "mesh" if render_mode_id == 4 else ("stretch" if render_mode_id in [1] else ("horizontal" if render_mode_id == 2 else ("vertical" if render_mode_id == 3 else "billboard")))
	align_mode = str(pr.get("renderAlignment", "view"))
	if align_mode == "":
		align_mode = ["view", "world", "local", "facing", "velocity"][clampi(int(pr.get("m_RenderAlignment", 0)), 0, 4)]
	length_scale = float(pr.get("m_LengthScale", 2.0))
	velocity_scale = float(pr.get("m_VelocityScale", 0.0))
	sort_mode = int(pr.get("m_SortMode", 0))
	var pv: Array = pr.get("m_Pivot", [0, 0, 0])
	pivot = Vector3(float(pv[0]), float(pv[1]), float(pv[2]) if pv.size() > 2 else 0.0)
	var fl: Array = pr.get("m_Flip", [0, 0])
	flip = Vector2(float(fl[0]), float(fl[1]))
	var sc = ini.get("startColor", [1, 1, 1, 1])
	if sc is Array and sc.size() >= 4:
		color_min = Color(float(sc[0]), float(sc[1]), float(sc[2]), float(sc[3]))
		color_max = color_min
	elif sc is Dictionary:
		var lo = sc.get("min", [1, 1, 1, 1])
		var hi = sc.get("max", lo)
		color_min = Color(float(lo[0]), float(lo[1]), float(lo[2]), float(lo[3]))
		color_max = Color(float(hi[0]), float(hi[1]), float(hi[2]), float(hi[3]))

	# Gravity is world-down in Unity; cache both the world vector and its local
	# form (local simulation rotates gravity with the emitter, psys.js).
	var gm := _range(ini.get("gravityModifier", 0.0))
	var gm_mid: float = (float(gm[0]) + float(gm[1])) * 0.5
	gravity_world = Vector3(0, -9.81 * gm_mid, 0)
	gravity = node_xf.basis.inverse() * gravity_world if absf(node_xf.basis.determinant()) > 1e-9 else gravity_world
	var force_m: Dictionary = ps.get("ForceModule", {})
	var fx := _range(force_m.get("x", 0.0))
	var fy := _range(force_m.get("y", 0.0))
	var fz := _range(force_m.get("z", 0.0))
	force = Vector3((fx[0] + fx[1]) * 0.5, (fy[0] + fy[1]) * 0.5, (fz[0] + fz[1]) * 0.5)
	force_world = node_xf.basis * force
	var clampmod: Dictionary = ps.get("ClampVelocityModule", {})
	damping = clampf(float(clampmod.get("dampen", 0.0)), 0.0, 1.0)

	var vel: Dictionary = ps.get("VelocityModule", {})
	# VelocityOverLifetime is an animated 3D velocity, not an initial impulse.
	# x/y/z are MinMaxCurves (constant, curve, or minCurve/maxCurve) evaluated
	# per frame; ignoring the curves freezes water ripples (Summer's jinglin).
	vel_axes = [
		_minmax_curve(vel.get("x", 0.0)),
		_minmax_curve(vel.get("y", 0.0)),
		_minmax_curve(vel.get("z", 0.0)),
	]
	vel_active = bool(vel_axes[0].get("active", false)) or bool(vel_axes[1].get("active", false)) or bool(vel_axes[2].get("active", false))
	vel_speed = _num(vel.get("speedModifier", 1.0), 1.0)
	vel_in_world = bool(vel.get("inWorldSpace", false))
	var ss := _range(ini.get("startSpeed", 0.0))
	start_speed_min = minf(ss[0], ss[1])
	start_speed_max = maxf(ss[0], ss[1])

	var sm: Dictionary = ps.get("SizeModule", {})
	size_sep = bool(sm.get("separateAxes", false))
	size_curve_x = _curve_any(sm.get("curve"))
	size_curve_y = _curve_any(sm.get("y")) if size_sep else size_curve_x
	size_curve_z = _curve_any(sm.get("z")) if size_sep else size_curve_x
	var colmod: Dictionary = ps.get("ColorModule", {})
	if colmod.get("gradient") is Dictionary:
		color_grad = _gradient(colmod["gradient"])

	var sr := _range(ini.get("startRotation", 0.0))
	var srx := _range(ini.get("startRotationX", 0.0))
	var sry := _range(ini.get("startRotationY", 0.0))
	start_rot_min = Vector3(float(srx[0]), float(sry[0]), float(sr[0]))
	start_rot_max = Vector3(float(srx[1]), float(sry[1]), float(sr[1]))
	randomize_rot_dir = float(ini.get("randomizeRotationDirection", 0.0))
	var rmod: Dictionary = ps.get("RotationModule", {})
	rot_sep = bool(rmod.get("separateAxes", false))
	rot_curve = rmod
	var rx := _range(rmod.get("x", 0.0))
	var ry := _range(rmod.get("y", 0.0))
	var rz := _range(rmod.get("curve", 0.0))
	rot_min = Vector3(float(rx[0]), float(ry[0]), float(rz[0]))
	rot_max = Vector3(float(rx[1]), float(ry[1]), float(rz[1]))

	var nm: Dictionary = ps.get("NoiseModule", {})
	if not nm.is_empty():
		noise_on = true
		noise_freq = _num(nm.get("frequency", 0.3), 0.3)
		noise_scroll = _num(nm.get("scrollSpeed", 0.0), 0.0)
		noise_pos = _num(nm.get("positionAmount", 1.0), 1.0)
		noise_strength = _num(nm.get("strength", 0.0), 0.0)
		noise_damping = bool(nm.get("damping", false))
		noise_strength_y = _num(nm.get("strengthY", 1.0), 1.0)
		noise_strength_z = _num(nm.get("strengthZ", 1.0), 1.0)

	uv = _uv_cfg(ps.get("UVModule", {}))
	var cdm: Dictionary = ps.get("CustomDataModule", {})
	custom_streams = [_custom_stream(cdm, 0), _custom_stream(cdm, 1)]
	cvs_enabled = bool(pr.get("m_UseCustomVertexStreams", false))
	one_shot = not bool(ps.get("looping", false))
	loop = bool(ps.get("looping", false))
	prewarm = bool(ps.get("prewarm", false))
	delay = float(ps.get("startDelay", 0.0))
	duration = maxf(0.0001, _num(ps.get("lengthInSec", 1.0)))

	_parse_shape(ps.get("ShapeModule", {}))

	var em: Dictionary = ps.get("EmissionModule", {})
	rate = _num(em.get("rateOverTime", 0.0))
	var rd := _num(em.get("rateOverDistance", 0.0))
	if rate <= 0.0:
		rate = rd * 10.0
	for b in em.get("m_Bursts", []):
		if not (b is Dictionary):
			continue
		var t := float(b.get("time", 0.0))
		var count := maxi(1, int(_num(b.get("countCurve", 1.0), 1.0)))
		var cycles := int(_num(b.get("cycleCount", 1.0), 1.0))
		var interval := maxf(float(b.get("repeatInterval", 0.01)), 0.0001)
		bursts.append({"t": t, "count": count, "cycles": cycles, "interval": interval, "next_k": 0, "acc": 0.0})

	# A sparse looping glow whose rate × lifetime is about one particle (and
	# whose bursts are single) is authored as one steady glow. Letting the
	# rate and the per-loop burst both add a second particle makes a bright
	# one-frame pulse every loop (Summer buff_03 add_dm / glow3_an).
	var burst_max := 0
	for b in bursts:
		burst_max = maxi(burst_max, int(b["count"]))
	if max_particles > 1 and rate * life_max <= 1.5 and burst_max <= 1:
		max_particles = 1

	mesh_inst = MeshInstance2D.new()
	mesh_inst.material = pmat
	mesh_inst.z_index = z
	if screen_global:
		mesh_inst.top_level = true
		mesh_inst.position = Vector2.ZERO
		# top_level 粒子在画布全局空间里模拟；它们的 z 也按画布绝对坐标算，
		# 相对 z（bucket/order）会直接盖到 UI（战斗世界在 -10，UI 在 0）。
		# 固定为 -1：世界之上、UI（卡牌/回忆界面）之下。
		mesh_inst.z_as_relative = false
		mesh_inst.z_index = -1
	add_child(mesh_inst)
	if prewarm and not screen_global:
		started = true
		var step := 1.0 / 30.0
		var t := 0.0
		while t < life_max:
			_update(step)
			t += step
		started = false
		time = 0.0
		loop_time = 0.0
		emit_acc = 0.0


func _ready() -> void:
	player = get_parent() as Node2D

func _process(delta: float) -> void:
	if not started:
		delay -= delta
		if delay > 0.0:
			return
		started = true
	_update(delta)
	_build_mesh()

func set_node_transform(xf: Transform3D) -> void:
	node_xf = xf
	node_scale = xf.basis.get_scale()
	mirror = -1.0 if xf.basis.determinant() < 0.0 else 1.0
	origin_screen = project_world(xf.origin)
	if not screen_global:
		position = origin_screen
	if absf(xf.basis.determinant()) > 1e-9:
		gravity = xf.basis.inverse() * gravity_world
		force_world = xf.basis * force

## Battle-camera pinhole; identical to StrongholdEffectPlayer._project.
func project_world(w: Vector3) -> Vector2:
	var d := cam_depth + w.z
	if d < CAM_EPS:
		d = CAM_EPS
	var k := unit_scale * cam_depth / d
	return Vector2(w.x * k, -w.y * k)

func _to_world(p: Vector3) -> Vector3:
	return p if world_space else node_xf * p

func _dir_to_world(d: Vector3) -> Vector3:
	return d if world_space else node_xf.basis * d

# ---- shape -------------------------------------------------------------------------------------------------------------

func _parse_shape(m: Dictionary) -> void:
	shape = m
	if m.is_empty():
		shape_type = -1
		return
	shape_type = int(m.get("type", -1))
	shape_shell = shape_type in [1, 3, 7, 9, 11]
	var rad = m.get("radius", 1.0)
	if rad is Dictionary:
		shape_radius = float(rad.get("value", 1.0))
	else:
		shape_radius = float(rad)
	shape_thickness = 0.0 if shape_shell else clampf(_num(m.get("radiusThickness", 1.0), 1.0), 0.0, 1.0)
	var arc = m.get("arc", 360.0)
	shape_arc = float(arc.get("value", 360.0)) if arc is Dictionary else float(arc)
	shape_angle = clampf(_num(m.get("angle", 25.0), 25.0), 0.0, 90.0)
	shape_length = _num(m.get("length", 5.0), 5.0)
	shape_donut = _num(m.get("donutRadius", 0.2), 0.2)
	shape_random_dir = clampf(_num(m.get("randomDirectionAmount", 0.0), 0.0), 0.0, 1.0)
	shape_spherical_dir = clampf(_num(m.get("sphericalDirectionAmount", 0.0), 0.0), 0.0, 1.0)
	shape_random_pos = maxf(_num(m.get("randomPositionAmount", 0.0), 0.0), 0.0)
	shape_placement = int(_num(m.get("placementMode", 0.0), 0.0))
	var pos: Array = m.get("m_Position", [0, 0, 0])
	var rot: Array = m.get("m_Rotation", [0, 0, 0])
	var scl: Array = m.get("m_Scale", [1, 1, 1])
	shape_origin = Vector3(float(pos[0]), float(pos[1]), float(pos[2]))
	shape_scale = Vector3(float(scl[0]), float(scl[1]), float(scl[2]))
	shape_basis = Basis.from_euler(Vector3(deg_to_rad(float(rot[0])), deg_to_rad(float(rot[1])), deg_to_rad(float(rot[2]))))

## One 3D birth point + direction, in the emitter's local space.
func _sample_shape() -> Array:
	var p := Vector3.ZERO
	var d := Vector3(0, 0, 1)
	match shape_type:
		0, 1, 2, 3:
			var zz := 2.0 * rng.randf() - 1.0
			var a := rng.randf() * TAU
			var s := sqrt(maxf(0.0, 1.0 - zz * zz))
			d = Vector3(s * cos(a), s * sin(a), zz)
			if shape_type == 2 or shape_type == 3:
				d.z = absf(d.z)
			var k := 1.0 - shape_thickness
			var rr := shape_radius * pow(k * k * k + (1.0 - k * k * k) * rng.randf(), 1.0 / 3.0)
			p = d * rr
		4, 7, 8, 9:
			var k := 1.0 - shape_thickness
			var f := sqrt(k * k + (1.0 - k * k) * rng.randf())
			var a := rng.randf() * deg_to_rad(shape_arc)
			p = Vector3(f * shape_radius * cos(a), f * shape_radius * sin(a), 0)
			var sn := sin(deg_to_rad(shape_angle))
			var cs := cos(deg_to_rad(shape_angle))
			d = Vector3(f * sn * cos(a), f * sn * sin(a), cs)
			if d.length() < 1e-6:
				d = Vector3(cos(a), sin(a), 0)
			d = d.normalized()
			if shape_type == 8 or shape_type == 9:
				var t := shape_length * rng.randf()
				var k2 := t / d.z if d.z > 1e-4 else t
				p += d * k2
		5:
			p = Vector3(rng.randf() - 0.5, rng.randf() - 0.5, rng.randf() - 0.5)
		10, 11:
			var k := 1.0 - shape_thickness
			var rr := shape_radius * sqrt(k * k + (1.0 - k * k) * rng.randf())
			var a := rng.randf() * deg_to_rad(shape_arc)
			d = Vector3(cos(a), sin(a), 0)
			p = Vector3(d.x * rr, d.y * rr, 0)
		12:
			p = Vector3((rng.randf() * 2.0 - 1.0) * shape_radius, 0, 0)
			d = Vector3(0, 1, 0)
		17:
			var a := rng.randf() * deg_to_rad(shape_arc)
			var b := rng.randf() * TAU
			var k := 1.0 - shape_thickness
			var rt := shape_donut * sqrt(k * k + (1.0 - k * k) * rng.randf())
			var ca := cos(a)
			var sa := sin(a)
			var cb := cos(b)
			var sb := sin(b)
			d = Vector3(cb * ca, cb * sa, sb)
			p = Vector3(shape_radius * ca + rt * d.x, shape_radius * sa + rt * d.y, rt * d.z)
		18:
			p = Vector3(rng.randf() - 0.5, rng.randf() - 0.5, 0)
		6:
			var pos: Array = shape_mesh.get("positions", shape_mesh.get("vertices", []))
			if pos.size() >= 3:
				var n := pos.size() / 3
				var vi := rng.randi_range(0, n - 1)
				p = Vector3(float(pos[vi * 3]), float(pos[vi * 3 + 1]), float(pos[vi * 3 + 2]))
				var nrm: Array = shape_mesh.get("normals", [])
				if nrm.size() >= (vi + 1) * 3:
					d = Vector3(float(nrm[vi * 3]), float(nrm[vi * 3 + 1]), float(nrm[vi * 3 + 2])).normalized()
	# shape's own transform
	p = shape_basis * Vector3(p.x * shape_scale.x, p.y * shape_scale.y, p.z * shape_scale.z) + shape_origin
	d = (shape_basis * Vector3(d.x * shape_scale.x, d.y * shape_scale.y, d.z * shape_scale.z)).normalized()
	if shape_random_dir > 0.0:
		var zz := 2.0 * rng.randf() - 1.0
		var a := rng.randf() * TAU
		var s := sqrt(maxf(0.0, 1.0 - zz * zz))
		d = d.lerp(Vector3(s * cos(a), s * sin(a), zz), shape_random_dir).normalized()
	if shape_spherical_dir > 0.0 and p.length() > 1e-6:
		d = d.lerp(p.normalized(), shape_spherical_dir).normalized()
	if shape_random_pos > 0.0:
		var zz := 2.0 * rng.randf() - 1.0
		var a := rng.randf() * TAU
		var s := sqrt(maxf(0.0, 1.0 - zz * zz))
		p += Vector3(s * cos(a), s * sin(a), zz) * shape_random_pos * pow(rng.randf(), 1.0 / 3.0)
	return [p, d]

# ---- simulation --------------------------------------------------------------------------------------------------------

func _update(delta: float) -> void:
	time += delta
	# A maxNumParticles = 1 looping aura (Reed2 buff_03 body fire, wine /
	# darkglow / grow) is recycled in place on the frame its particle expires.
	# Removing it and waiting for the next rate/burst tick leaves a visible
	# hole (up to 1/rate seconds for buff_03) every lifetime, which reads as
	# the back/body flame blinking out and restarting.
	var i := 0
	while i < parts.size():
		var p: Dictionary = parts[i]
		p["age"] = float(p["age"]) + delta
		if float(p["age"]) >= float(p["life"]):
			if max_particles == 1 and _continuous_emitter():
				parts[i] = _make_screen_particle() if screen_global else _make_particle()
				i += 1
				continue
			parts.remove_at(i)
			continue
		var t := clampf(float(p["age"]) / maxf(float(p["life"]), 1e-4), 0.0, 1.0)
		if screen_global:
			var v2: Vector2 = p["v"]
			if noise_on and noise_strength != 0.0:
				var ns := noise_scroll * time
				var nf := noise_freq
				v2 += Vector2(
					noise2(v2.x * nf + ns, v2.y * nf),
					noise2(v2.x * nf + ns + 31.7, v2.y * nf + 17.3)) * noise_strength * noise_pos * delta
			v2 += (p["g2"] as Vector2) * delta
			if damping > 0.0:
				v2 *= maxf(0.0, 1.0 - damping * delta)
			var vr2: Vector3 = p["vr"]
			var av := Vector3(
				_velocity_axis(vel_axes[0], t, vr2.x),
				_velocity_axis(vel_axes[1], t, vr2.y),
				_velocity_axis(vel_axes[2], t, vr2.z)) * vel_speed
			var av2: Vector2 = (p["bx"] as Vector2) * av.x + (p["by"] as Vector2) * av.y + (p["bz"] as Vector2) * av.z
			var total2 := v2 + av2
			p["v"] = v2
			p["av2"] = av2
			p["tv"] = total2
			p["p"] = (p["p"] as Vector2) + total2 * delta
			p["rot"] = float(p["rot"]) + float(p["rv"]) * delta
			var col2: Color = p["start_col"]
			if color_grad != null:
				col2 *= color_grad.sample(t)
			p["col"] = col2
			var kx := size_curve_x.sample(t) if size_curve_x != null else 1.0
			var ky := size_curve_y.sample(t) if size_curve_y != null else kx
			p["sx"] = float(p["base_sx"]) * kx
			p["sy"] = float(p["base_sy"]) * ky
			p["uv"] = _uv_rect(int(p["seed"]), float(p["age"]), float(p["life"]), total2.length())
			p["c1"] = _custom_color(0, t, int(p["seed"]))
			p["c2"] = _custom_color(1, t, int(p["seed"]))
			i += 1
			continue
		var v: Vector3 = p["v"]
		var pos: Vector3 = p["p"]
		# NoiseOverLifetime: force in simulation space, tapered by damping.
		if noise_on and noise_strength != 0.0:
			var ns := noise_scroll * time
			var nf := noise_freq
			var px := pos.x * nf + ns
			var py := pos.y * nf + ns
			var pz := pos.z * nf + ns
			var taper := 1.0 - t if noise_damping else 1.0
			var nx := noise2(px, py) * noise2(pz, px + 31.7)
			var ny := noise2(py + 17.3, pz) * noise2(px + 31.7, py)
			var nzz := noise2(pz + 11.1, px) * noise2(py + 31.7, pz)
			v += Vector3(nx, ny * noise_strength_y, nzz * noise_strength_z) * noise_strength * noise_pos * taper * delta
		var g := gravity_world if world_space else gravity
		var f := force_world if world_space else force
		v += (g + f) * delta
		if damping > 0.0:
			v *= maxf(0.0, 1.0 - damping * delta)
		var av := Vector3.ZERO
		if vel_active:
			var vr: Vector3 = p["vrand"]
			av = Vector3(
				_velocity_axis(vel_axes[0], t, vr.x),
				_velocity_axis(vel_axes[1], t, vr.y),
				_velocity_axis(vel_axes[2], t, vr.z)) * vel_speed
			if vel_in_world != world_space:
				av = node_xf.basis * av if (world_space or absf(node_xf.basis.determinant()) <= 1e-9) else node_xf.basis.inverse() * av
		var tv := v + av
		p["v"] = v
		p["tv"] = tv
		p["p"] = pos + tv * delta
		# Rotation over lifetime (rad/s), per axis when separateAxes is on.
		var dir_sign := -1.0 if randomize_rot_dir > 0.0 and _hash(int(p["seed"]), 37) < randomize_rot_dir else 1.0
		var rr := rot_max - rot_min
		var rv := Vector3(0, 0, 0)
		if rot_curve.has("curve"):
			rv.z = _curve_sample(rot_curve["curve"], t, float(p["seed"]) + 11.0)
		if rot_sep:
			if rot_curve.has("x"):
				rv.x = _curve_sample(rot_curve["x"], t, float(p["seed"]) + 12.0)
			if rot_curve.has("y"):
				rv.y = _curve_sample(rot_curve["y"], t, float(p["seed"]) + 13.0)
		elif rr.length() > 0.0:
			rv.z = rot_min.z + rr.z * _hash(int(p["seed"]), 38)
		p["rx"] = float(p["rx"]) + rv.x * dir_sign * delta
		p["ry"] = float(p["ry"]) + rv.y * dir_sign * delta
		p["rz"] = float(p["rz"]) + rv.z * dir_sign * delta
		var col: Color = p["start_col"]
		if color_grad != null:
			col *= color_grad.sample(t)
		p["col"] = col
		var kx := size_curve_x.sample(t) if size_curve_x != null else 1.0
		var ky := size_curve_y.sample(t) if size_curve_y != null else kx
		var kz := size_curve_z.sample(t) if size_curve_z != null else kx
		p["sx"] = float(p["base_sx"]) * kx
		p["sy"] = float(p["base_sy"]) * ky
		p["sz"] = float(p["base_sz"]) * kz
		var spd := (tv if world_space else node_xf.basis * tv).length()
		p["uv"] = _uv_rect(int(p["seed"]), float(p["age"]), float(p["life"]), spd)
		p["c1"] = _custom_color(0, t, int(p["seed"]))
		p["c2"] = _custom_color(1, t, int(p["seed"]))
		i += 1
	if started:
		if rate > 0.0 and parts.size() < max_particles and (loop or parts.size() < 800):
			emit_acc += rate * delta
			var n := mini(int(emit_acc), max_particles - parts.size())
			# Consume only what was actually emitted; keep at most one
			# particle's demand so a freed slot is filled immediately without
			# dumping a backlog burst.
			emit_acc -= n
			if n > 0:
				_spawn(n)
			emit_acc = minf(emit_acc, 1.0)
		if loop:
			loop_time += delta
			while loop_time >= duration:
				loop_time -= duration
				for b in bursts:
					b["next_k"] = 0
		for b in bursts:
			var cycles := int(b["cycles"])
			var interval := float(b["interval"])
			if cycles <= 0:
				if loop or time < duration:
					b["acc"] = float(b["acc"]) + delta / interval
					var nb := int(b["acc"])
					b["acc"] = float(b["acc"]) - nb
					if nb > 0:
						_spawn(nb * int(b["count"]))
			else:
				var lt := loop_time if loop else time
				while int(b["next_k"]) < cycles:
					var tf := float(b["t"]) + int(b["next_k"]) * interval
					if lt >= tf:
						_spawn(int(b["count"]))
						b["next_k"] = int(b["next_k"]) + 1
					else:
						break

## True when the system is an active looping emitter and therefore should
## replace a max-1 particle in place instead of leaving an emission gap.
func _continuous_emitter() -> bool:
	if not started or not loop:
		return false
	if rate > 0.0:
		return true
	for b in bursts:
		if int(b["cycles"]) <= 0:
			return true
	return false

func _curve_sample(c, t: float, seed: float) -> float:
	if c is Dictionary:
		if c.has("min") or c.has("max"):
			var lo := float(c.get("min", 0.0))
			var hi := float(c.get("max", 0.0))
			return lerpf(lo, hi, _hash(int(seed), 41))
		if c.has("curve") and c["curve"] is Array:
			var cr := _curve(c["curve"])
			return cr.sample(t)
	if c is Array:
		return _curve(c).sample(t)
	return 0.0

func _spawn(n: int) -> void:
	n = mini(n, max_particles - parts.size())
	if screen_global:
		_spawn_screen(n)
		return
	for _k in n:
		parts.append(_make_particle())

## Creates one particle dictionary. Used for normal emission and for
## in-place recycling of maxNumParticles=1 looping auras.
func _make_particle() -> Dictionary:
	var life := rng.randf_range(life_min, life_max)
	var base_x := rng.randf_range(size_min, size_max)
	var base_y := rng.randf_range(size_y_min, size_y_max)
	var base_z := rng.randf_range(size_z_min, size_z_max)
	if not size3d:
		base_y = base_x * rng.randf_range(size_y_mult_min, size_y_mult_max)
		base_z = base_x * rng.randf_range(size_z_mult_min, size_z_mult_max)
	var sh := _sample_shape()
	var p: Vector3 = sh[0]
	var d: Vector3 = sh[1]
	var speed := rng.randf_range(start_speed_min, start_speed_max)
	var v := d * speed
	if world_space:
		p = node_xf * p
		v = node_xf.basis * v
	var seed := rng.randi()
	var col := color_min.lerp(color_max, rng.randf())
	# Apply ColorModule / SizeModule at t=0 on the birth frame. Otherwise a
	# particle whose alpha is 0 at birth renders one full-brightness frame
	# (the Epoque/Summer back-fire "flash once then vanish" artifact).
	var col0 := col
	if color_grad != null:
		col0 *= color_grad.sample(0.0)
	var kx0 := size_curve_x.sample(0.0) if size_curve_x != null else 1.0
	var ky0 := size_curve_y.sample(0.0) if size_curve_y != null else kx0
	var kz0 := size_curve_z.sample(0.0) if size_curve_z != null else kx0
	var srot := Vector3(
		rng.randf_range(start_rot_min.x, start_rot_max.x),
		rng.randf_range(start_rot_min.y, start_rot_max.y),
		rng.randf_range(start_rot_min.z, start_rot_max.z))
	if randomize_rot_dir > 0.0 and rng.randf() < randomize_rot_dir:
		srot = -srot
	return {
		"p": p,
		"v": v,
		"tv": v,
		"vrand": Vector3(_hash(seed, 51), _hash(seed, 52), _hash(seed, 53)),
		"age": 0.0,
		"life": life,
		"base_sx": base_x,
		"base_sy": base_y,
		"base_sz": base_z,
		"sx": base_x * kx0,
		"sy": base_y * ky0,
		"sz": base_z * kz0,
		"rx": srot.x,
		"ry": srot.y,
		"rz": srot.z,
		"start_col": col,
		"col": col0,
		"seed": seed,
		"uv": _uv_rect(seed, 0.0, life, speed),
		"c1": _custom_color(0, 0.0, seed),
		"c2": _custom_color(1, 0.0, seed),
	}

## World-space small particles: born at the moving emitter but simulated and
## rendered in canvas-global screen space, so a weapon/tail swing leaves a
## trail instead of dragging the whole cloud with the node.
func _spawn_screen(n: int) -> void:
	for _k in n:
		parts.append(_make_screen_particle())

## Screen-space direction of a local axis at point p (px per local unit/s).
func _screen_axis(world: Vector3, ax: Vector3, pxf: Transform2D) -> Vector2:
	var a := pxf * project_world(world)
	var b := pxf * project_world(world + node_xf.basis * ax * 0.01)
	return (b - a) / 0.01

func _make_screen_particle() -> Dictionary:
	var life := rng.randf_range(life_min, life_max)
	var base_x := rng.randf_range(size_min, size_max)
	var base_y := base_x * rng.randf_range(size_y_mult_min, size_y_mult_max)
	var sh := _sample_shape()
	var pl: Vector3 = sh[0]
	var dl: Vector3 = sh[1]
	var speed := rng.randf_range(start_speed_min, start_speed_max)
	var vl := dl * speed
	var pxf := player.get_global_transform() if player != null else Transform2D.IDENTITY
	var world := node_xf * pl
	var seed := rng.randi()
	var vr := Vector3(_hash(seed, 51), _hash(seed, 52), _hash(seed, 53))
	var bx := _screen_axis(world, Vector3(1, 0, 0), pxf)
	var by := _screen_axis(world, Vector3(0, 1, 0), pxf)
	var bz := _screen_axis(world, Vector3(0, 0, 1), pxf)
	var av := Vector3(
		_velocity_axis(vel_axes[0], 0.0, vr.x),
		_velocity_axis(vel_axes[1], 0.0, vr.y),
		_velocity_axis(vel_axes[2], 0.0, vr.z)) * vel_speed
	var av2 := bx * av.x + by * av.y + bz * av.z
	var sc := pxf * project_world(world)
	var wv := node_xf.basis * vl
	var sc2 := pxf * project_world(world + wv * 0.01)
	var v2 := (sc2 - sc) / 0.01
	var gw := gravity_world + force_world
	var scg := pxf * project_world(world + gw * 0.01)
	var g2 := (scg - sc) / 0.01
	var k_at := unit_scale * cam_depth / maxf(cam_depth + world.z, CAM_EPS)
	var gscale := absf(pxf.get_scale().x)
	var sx := base_x * absf(node_scale.x) * k_at * gscale
	var sy := base_y * absf(node_scale.y) * k_at * gscale
	var col := color_min.lerp(color_max, rng.randf())
	var col0 := col
	if color_grad != null:
		col0 *= color_grad.sample(0.0)
	var kx0 := size_curve_x.sample(0.0) if size_curve_x != null else 1.0
	var ky0 := size_curve_y.sample(0.0) if size_curve_y != null else kx0
	var rot0 := rng.randf_range(start_rot_min.z, start_rot_max.z)
	var rv := rot_min.z + (rot_max.z - rot_min.z) * rng.randf()
	if randomize_rot_dir > 0.0 and rng.randf() < randomize_rot_dir:
		rot0 = -rot0; rv = -rv
	var tv := v2 + av2
	return {
		"p": sc,
		"v": v2,
		"tv": tv,
		"av2": av2,
		"g2": g2,
		"bx": bx, "by": by, "bz": bz,
		"vr": vr,
		"age": 0.0,
		"life": life,
		"base_sx": sx,
		"base_sy": sy,
		"sx": sx * kx0,
		"sy": sy * ky0,
		"rot": rot0,
		"rv": rv,
		"align_rot": pxf.get_rotation(),
		"start_col": col,
		"col": col0,
		"seed": seed,
		"uv": _uv_rect(seed, 0.0, life, tv.length()),
		"c1": _custom_color(0, 0.0, seed),
		"c2": _custom_color(1, 0.0, seed),
	}

# ---- geometry ----------------------------------------------------------------------------------------------------------

func _sort_indices(n: int) -> Array:
	var order: Array = range(n)
	if screen_global:
		order.sort_custom(func(a, b): return (parts[a]["p"] as Vector2).y < (parts[b]["p"] as Vector2).y)
		return order
	match sort_mode:
		1:
			var cam := Vector3(0, 0, -cam_depth)
			order.sort_custom(func(a, b):
				var da := (_to_world(parts[a]["p"]) - cam).length_squared()
				var db := (_to_world(parts[b]["p"]) - cam).length_squared()
				return da > db)
		2:
			order.sort_custom(func(a, b): return float(parts[a]["age"]) < float(parts[b]["age"]))
		3:
			order.sort_custom(func(a, b): return float(parts[a]["age"]) > float(parts[b]["age"]))
	return order

func _build_mesh() -> void:
	var n := parts.size()
	if mesh_inst == null:
		return
	if screen_global:
		_build_screen()
		return
	if n == 0:
		mesh_inst.visible = false
		return
	mesh_inst.visible = true
	if render_mode_id == 4 and not mesh_data.is_empty():
		_build_mesh_particles()
		return
	var order := _sort_indices(n)
	var verts := PackedVector3Array()
	var uvs := PackedVector2Array()
	var cols := PackedColorArray()
	var idx := PackedInt32Array()
	var cust0 := PackedFloat32Array()
	var cust1 := PackedFloat32Array()
	verts.resize(n * 4); uvs.resize(n * 4); cols.resize(n * 4); idx.resize(n * 6)
	if cvs_enabled:
		cust0.resize(n * 16)
		cust1.resize(n * 16)
	var cam_pos := Vector3(0, 0, -cam_depth)
	var up := Vector3(0, 1, 0)
	for k in n:
		var p: Dictionary = parts[int(order[k])]
		var uv4: Vector4 = p["uv"]
		var col: Color = p["col"]
		var cc1: Color = p["c1"]
		var cc2: Color = p["c2"]
		var wc := _to_world(p["p"])
		var sx := maxf(float(p["sx"]) * absf(node_scale.x), 0.001)
		var sy := maxf(float(p["sy"]) * absf(node_scale.y), 0.001)
		var sz := maxf(float(p["sz"]) * absf(node_scale.z), 0.001)
		var seed_i := int(p["seed"])
		var fx := -1.0 if flip.x > 0.0 and _hash(seed_i, 41) < flip.x else 1.0
		var fy := -1.0 if flip.y > 0.0 and _hash(seed_i, 42) < flip.y else 1.0
		var speed_v := _dir_to_world(p["tv"])
		var sp := speed_v.length()
		var dir_v := speed_v / sp if sp > 1e-5 else Vector3(0, 0, 1)
		var ax := Vector3.ZERO
		var ay := Vector3.ZERO
		var center := wc
		if render_mode == "stretch":
			# A negative LengthScale flips the quad along the stretch axis. The
			# authored fish textures have their head at +U, so the visible
			# stretch must run along the velocity (head first), not backwards.
			var length := absf(sy * length_scale + sp * velocity_scale)
			if length < 0.001:
				length = sy * maxf(absf(length_scale), 1.0)
			var view_ray := (wc - cam_pos).normalized()
			var across := dir_v.cross(view_ray)
			if across.length() < 1e-5:
				across = dir_v.cross(up)
			across = across.normalized()
			ax = dir_v * length
			ay = across * sx * fx * mirror
			center -= dir_v * (length * 0.5)
			center += across * (pivot.x * sx * fx * mirror) + dir_v * (pivot.y * sy)
		else:
			var align := align_mode
			if render_mode == "horizontal":
				align = "horizontal"
			elif render_mode == "vertical":
				align = "vertical"
			var X := Vector3(1, 0, 0)
			var Y := Vector3(0, 1, 0)
			match align:
				"world":
					X = Vector3(1, 0, 0)
					Y = Vector3(0, 1, 0)
				"local", "velocity":
					var lx := node_xf.basis.x.normalized()
					var ly := node_xf.basis.y.normalized()
					X = lx
					Y = ly
				"horizontal":
					X = Vector3(1, 0, 0)
					Y = Vector3(0, 0, 1)
				"facing", "vertical":
					var nn := (wc - cam_pos)
					if nn.length() < 1e-6:
						nn = Vector3(0, 0, 1)
					nn = nn.normalized()
					var ux := Vector3.ZERO if align == "vertical" else up
					X = ux.cross(nn)
					if X.length() < 1e-5:
						X = up.cross(nn)
					X = X.normalized()
					Y = Vector3(0, 1, 0) if align == "vertical" else nn.cross(X)
			var a := float(p["rz"]) * mirror
			var ca := cos(a)
			var sa := sin(a)
			var rx := X * ca + Y * sa
			var ry := -X * sa + Y * ca
			ax = rx * sx * fx
			ay = ry * sy * fy
			center += ax * pivot.x + ay * pivot.y
		# On-screen size clamp (fraction of the viewport height at depth too).
		if max_size > 0.0 and max_size <= 2.0:
			var d := maxf(cam_depth + wc.z, CAM_EPS)
			var k_at := unit_scale * cam_depth / d
			var limit := max_size * get_viewport_rect().size.y / maxf(k_at, 1e-4)
			var big := maxf(ax.length(), ay.length())
			if big > limit and big > 1e-6:
				var fit := limit / big
				ax *= fit
				ay *= fit
		# Unity's particle UV origin is bottom-left; Godot's canvas UV origin
		# is top-left. Flip V at the quad so authored wings/flames are not
		# upside down. uv4.y is the Unity-space bottom edge of the cell.
		var v_top := 1.0 - uv4.y - uv4.w
		var v_bottom := 1.0 - uv4.y
		var uv_corners := [
			Vector2(uv4.x, v_bottom),
			Vector2(uv4.x + uv4.z, v_bottom),
			Vector2(uv4.x, v_top),
			Vector2(uv4.x + uv4.z, v_top),
		]
		var signs := [Vector2(-0.5, -0.5), Vector2(0.5, -0.5), Vector2(-0.5, 0.5), Vector2(0.5, 0.5)]
		var o := k * 4
		for c in 4:
			var q: Vector2 = signs[c]
			var w := center + ax * q.x + ay * q.y
			var s := project_world(w) - origin_screen
			verts[o + c] = Vector3(s.x, s.y, 0)
			uvs[o + c] = uv_corners[c]
			cols[o + c] = col
			if cvs_enabled:
				var co := (o + c) * 4
				cust0[co] = cc1.r; cust0[co + 1] = cc1.g; cust0[co + 2] = cc1.b; cust0[co + 3] = cc1.a
				cust1[co] = cc2.r; cust1[co + 1] = cc2.g; cust1[co + 2] = cc2.b; cust1[co + 3] = cc2.a
		var io := k * 6
		idx[io] = o; idx[io + 1] = o + 1; idx[io + 2] = o + 2
		idx[io + 3] = o + 2; idx[io + 4] = o + 1; idx[io + 5] = o + 3
	_write_arrays(verts, uvs, cols, idx, cust0, cust1)

## Mesh particles: frame · Euler(rotation) · size, every vertex projected.
func _build_mesh_particles() -> void:
	var src_pos: Array = mesh_data.get("positions", mesh_data.get("vertices", []))
	var uvs_src: Array = mesh_data.get("uv0", mesh_data.get("uv", []))
	var cols_src: Array = mesh_data.get("colors", [])
	var idx_src: Array = []
	if mesh_data.has("submeshes"):
		var subs: Array = mesh_data.get("submeshes", [])
		idx_src = subs[0] if subs.size() > 0 else []
	elif mesh_data.has("indices"):
		idx_src = mesh_data.get("indices", [])
	var vcount := src_pos.size() / 3
	if vcount <= 0 or idx_src.is_empty():
		return
	var n := parts.size()
	var order := _sort_indices(n)
	var verts := PackedVector3Array()
	var uvs := PackedVector2Array()
	var cols := PackedColorArray()
	var idx := PackedInt32Array()
	verts.resize(n * vcount); uvs.resize(n * vcount); cols.resize(n * vcount)
	idx.resize(n * (idx_src.size() / 3 * 3))
	var cam_pos := Vector3(0, 0, -cam_depth)
	var up := Vector3(0, 1, 0)
	var oi := 0
	for k in n:
		var p: Dictionary = parts[int(order[k])]
		var wc := _to_world(p["p"])
		var sx := maxf(float(p["sx"]) * absf(node_scale.x), 0.001)
		var sy := maxf(float(p["sy"]) * absf(node_scale.y), 0.001)
		var sz := maxf(float(p["sz"]) * absf(node_scale.z), 0.001)
		var seed_i := int(p["seed"])
		var fx := -1.0 if flip.x > 0.0 and _hash(seed_i, 41) < flip.x else 1.0
		var fy := -1.0 if flip.y > 0.0 and _hash(seed_i, 42) < flip.y else 1.0
		# alignment frame (columns F0/F1/F2)
		var F0 := Vector3(1, 0, 0)
		var F1 := Vector3(0, 1, 0)
		var F2 := Vector3(0, 0, 1)
		match align_mode:
			"world":
				pass
			"local":
				F0 = node_xf.basis.x.normalized()
				F1 = node_xf.basis.y.normalized()
				F2 = node_xf.basis.z.normalized()
			"facing", "velocity":
				var zz := (wc - cam_pos).normalized()
				if align_mode == "velocity":
					var vw := _dir_to_world(p["tv"])
					if vw.length() > 1e-5:
						zz = vw.normalized()
				var xx := up.cross(zz)
				if xx.length() < 1e-5:
					xx = Vector3(1, 0, 0)
				xx = xx.normalized()
				F0 = xx
				F2 = zz
				F1 = zz.cross(xx)
		var q := Quaternion(Vector3.UP, float(p["ry"])) \
			* Quaternion(Vector3.RIGHT, float(p["rx"])) \
			* Quaternion(Vector3.BACK, float(p["rz"]))
		var rb := Basis(q)
		var fb := Basis(F0, F1, F2)
		var ab := fb * rb
		var ax := ab.x * (sx * fx * mirror)
		var ay := ab.y * (sy * fy)
		var az := ab.z * sz
		var center := wc + ax * pivot.x + ay * pivot.y + az * pivot.z
		var col: Color = p["col"]
		var base_i := k * vcount
		for v in vcount:
			var lp := Vector3(float(src_pos[v * 3]), float(src_pos[v * 3 + 1]), float(src_pos[v * 3 + 2]))
			var wp := center + ax * lp.x + ay * lp.y + az * lp.z
			var s := project_world(wp) - origin_screen
			verts[base_i + v] = Vector3(s.x, s.y, 0)
			uvs[base_i + v] = Vector2(float(uvs_src[v * 2]), 1.0 - float(uvs_src[v * 2 + 1])) if uvs_src.size() >= (v + 1) * 2 else Vector2.ZERO
			var vc := Color.WHITE
			if cols_src.size() >= (v + 1) * 4:
				vc = Color(float(cols_src[v * 4]), float(cols_src[v * 4 + 1]), float(cols_src[v * 4 + 2]), float(cols_src[v * 4 + 3]))
			cols[base_i + v] = vc * col
		for t in range(0, idx_src.size() - 2, 3):
			idx[oi] = base_i + int(idx_src[t]); idx[oi + 1] = base_i + int(idx_src[t + 2]); idx[oi + 2] = base_i + int(idx_src[t + 1])
			oi += 3
	_write_arrays(verts, uvs, cols, idx, PackedFloat32Array(), PackedFloat32Array())

func _write_arrays(verts: PackedVector3Array, uvs: PackedVector2Array, cols: PackedColorArray,
		idx: PackedInt32Array, cust0: PackedFloat32Array, cust1: PackedFloat32Array) -> void:
	var arrays := []
	arrays.resize(Mesh.ARRAY_MAX)
	arrays[Mesh.ARRAY_VERTEX] = verts
	arrays[Mesh.ARRAY_TEX_UV] = uvs
	arrays[Mesh.ARRAY_COLOR] = cols
	arrays[Mesh.ARRAY_INDEX] = idx
	var flags := 0
	if cvs_enabled and cust0.size() > 0:
		arrays[Mesh.ARRAY_CUSTOM0] = cust0
		arrays[Mesh.ARRAY_CUSTOM1] = cust1
		flags = (Mesh.ARRAY_CUSTOM_RGBA_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT) \
			| (Mesh.ARRAY_CUSTOM_RGBA_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM1_SHIFT)
	var mesh := ArrayMesh.new()
	mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, arrays, [], {}, flags)
	mesh_inst.mesh = mesh

func _build_screen() -> void:
	var n := parts.size()
	if n == 0:
		mesh_inst.visible = false
		return
	mesh_inst.visible = true
	var order := _sort_indices(n)
	var verts := PackedVector3Array()
	var uvs := PackedVector2Array()
	var cols := PackedColorArray()
	var idx := PackedInt32Array()
	var cust0 := PackedFloat32Array()
	var cust1 := PackedFloat32Array()
	verts.resize(n * 4); uvs.resize(n * 4); cols.resize(n * 4); idx.resize(n * 6)
	if cvs_enabled:
		cust0.resize(n * 16); cust1.resize(n * 16)
	var vh := get_viewport_rect().size.y
	for k in n:
		var p: Dictionary = parts[int(order[k])]
		var uv4: Vector4 = p["uv"]
		var col: Color = p["col"]
		var cc1: Color = p["c1"]
		var cc2: Color = p["c2"]
		var sx := maxf(float(p["sx"]), 0.5)
		var sy := maxf(float(p["sy"]), 0.5)
		var center: Vector2 = p["p"]
		var v2: Vector2 = p.get("tv", p["v"])
		var sp := v2.length()
		var dir := v2 / sp if sp > 1e-5 else Vector2(0, -1)
		var ax := Vector2(1, 0)
		var ay := Vector2(0, 1)
		if render_mode == "stretch":
			var length := absf(sy * length_scale + sp * velocity_scale)
			if length < 0.001:
				length = sy * maxf(absf(length_scale), 1.0)
			# m_RotateWithStretchDirection: the particle roll turns the stretch
			# axis. The fish (jinglin) start with a random 0…2π angle; without
			# this they all point the same way and read as claw-like streaks.
			var roll := float(p["rot"])
			var cr := cos(roll)
			var sr := sin(roll)
			var sdir := Vector2(dir.x * cr - dir.y * sr, dir.x * sr + dir.y * cr)
			var across := Vector2(-sdir.y, sdir.x)
			ax = sdir * length
			ay = across * sx
			center -= sdir * (length * 0.5)
		else:
			var ar := float(p.get("align_rot", 0.0)) if align_mode == "local" else 0.0
			var ca := cos(ar); var sa := sin(ar)
			ax = Vector2(ca, sa) * sx
			ay = Vector2(-sa, ca) * sy
			var roll := float(p["rot"])
			var cr := cos(roll); var sr := sin(roll)
			var rx := ax * cr + ay * sr
			var ry := -ax * sr + ay * cr
			ax = rx; ay = ry
		if max_size > 0.0 and max_size <= 2.0:
			var limit := max_size * vh
			var big := maxf(ax.length(), ay.length())
			if big > limit and big > 1e-6:
				var fit := limit / big
				ax *= fit; ay *= fit
		var v_top := 1.0 - uv4.y - uv4.w
		var v_bottom := 1.0 - uv4.y
		var uv_corners := [
			Vector2(uv4.x, v_bottom),
			Vector2(uv4.x + uv4.z, v_bottom),
			Vector2(uv4.x, v_top),
			Vector2(uv4.x + uv4.z, v_top),
		]
		var signs := [Vector2(-0.5, -0.5), Vector2(0.5, -0.5), Vector2(-0.5, 0.5), Vector2(0.5, 0.5)]
		var o := k * 4
		for c in 4:
			var q: Vector2 = signs[c]
			var w := center + ax * q.x + ay * q.y
			verts[o + c] = Vector3(w.x, w.y, 0)
			uvs[o + c] = uv_corners[c]
			cols[o + c] = col
			if cvs_enabled:
				var co := (o + c) * 4
				cust0[co] = cc1.r; cust0[co + 1] = cc1.g; cust0[co + 2] = cc1.b; cust0[co + 3] = cc1.a
				cust1[co] = cc2.r; cust1[co + 1] = cc2.g; cust1[co + 2] = cc2.b; cust1[co + 3] = cc2.a
		var io := k * 6
		idx[io] = o; idx[io + 1] = o + 1; idx[io + 2] = o + 2
		idx[io + 3] = o + 2; idx[io + 4] = o + 1; idx[io + 5] = o + 3
	_write_arrays(verts, uvs, cols, idx, cust0, cust1)

# ---- UV sheet ---------------------------------------------------------------------------------------------------------

func _custom_stream(cdm: Dictionary, k: int) -> Dictionary:
	var mode := int(_num(cdm.get("mode%d" % k, 0.0), 0.0))
	if mode == 1:
		var v := []
		for j in 4:
			v.append(cdm.get("vector%d_%d" % [k, j], 0.0))
		return {"mode": 1, "v": v}
	if mode == 2:
		return {"mode": 2, "c": cdm.get("color%d" % k, [1, 1, 1, 1])}
	return {"mode": 0}

func _custom_color(k: int, t: float, seed: int) -> Color:
	if k < 0 or k >= custom_streams.size():
		return Color(0, 0, 0, 0)
	var s: Dictionary = custom_streams[k]
	if int(s.get("mode", 0)) == 1:
		var v: Array = s["v"]
		return Color(
			_eval(v[0], t, seed + 31),
			_eval(v[1], t, seed + 32),
			_eval(v[2], t, seed + 33),
			_eval(v[3], t, seed + 34))
	if int(s.get("mode", 0)) == 2:
		var c: Array = s["c"]
		return Color(float(c[0]), float(c[1]), float(c[2]), float(c[3]))
	return Color(0, 0, 0, 0)

func _uv_cfg(m: Dictionary) -> Dictionary:
	if m.is_empty():
		return {}
	var tx := maxi(1, int(_num(m.get("tilesX", 1.0), 1.0)))
	var ty := maxi(1, int(_num(m.get("tilesY", 1.0), 1.0)))
	return {
		"tx": tx, "ty": ty, "row": int(_num(m.get("animationType", 0.0), 0.0)) == 1,
		"rowMode": int(_num(m.get("rowMode", 0.0), 0.0)), "rowIndex": int(_num(m.get("rowIndex", 0.0), 0.0)),
		"frames": tx if int(_num(m.get("animationType", 0.0), 0.0)) == 1 else tx * ty,
		"timeMode": int(_num(m.get("timeMode", 0.0), 0.0)), "fps": _num(m.get("fps", 30.0), 30.0),
		"speedRange": m.get("speedRange", [0, 1]), "start": m.get("startFrame", 0.0),
		"over": m.get("frameOverTime", 0.0), "cycles": _num(m.get("cycles", 1.0), 1.0),
		"flipU": _num(m.get("flipU", 0.0), 0.0), "flipV": _num(m.get("flipV", 0.0), 0.0),
	}

func _uv_rect(seed: int, age: float, life: float, speed: float) -> Vector4:
	if uv.is_empty():
		return Vector4(0, 0, 1, 1)
	var tx: int = uv["tx"]
	var ty: int = uv["ty"]
	var frames: int = uv["frames"]
	var t := clampf(age / maxf(life, 1e-4), 0.0, 1.0)
	var x := 0.0
	var tm: int = uv["timeMode"]
	if tm == 2:
		x = fmod(age * float(uv["fps"]) / float(frames), 1.0)
	elif tm == 1:
		var r: Array = uv["speedRange"]
		var lo := float(r[0]); var hi := float(r[1])
		x = clampf((speed - lo) / maxf(hi - lo, 1e-4), 0.0, 1.0)
	else:
		x = fposmod(t * float(uv["cycles"]), 1.0)
	var start := _eval(uv["start"], t, seed)
	var over := _eval(uv["over"], x, seed)
	var f := fposmod(start + over, 1.0)
	var frame := mini(frames - 1, int(floor(f * frames)))
	var col := 0
	var row := 0
	if bool(uv["row"]):
		col = frame
		row = int(floor(_hash(seed, 11) * ty)) if int(uv["rowMode"]) == 1 else mini(ty - 1, int(uv["rowIndex"]))
	else:
		col = frame % tx
		row = frame / tx
	var du := 1.0 / float(tx)
	var dv := 1.0 / float(ty)
	var u0 := col * du
	var v0 := 1.0 - (row + 1) * dv
	if _hash(seed, 12) < float(uv["flipU"]):
		u0 += du; du = -du
	if _hash(seed, 13) < float(uv["flipV"]):
		v0 += dv; dv = -dv
	return Vector4(u0, v0, du, dv)

func _eval(v, t: float, seed: int) -> float:
	if v is float or v is int:
		return float(v)
	if v is Dictionary:
		if v.has("curve") and v["curve"] is Array:
			var c := _curve(v["curve"])
			return c.sample(clampf(t, 0.0, 1.0))
		if v.has("min") or v.has("max"):
			var lo := float(v.get("min", 0.0)); var hi := float(v.get("max", 0.0))
			return lerpf(lo, hi, _hash(seed, 21))
		if v.has("scalar"):
			return float(v["scalar"])
	if v is Array and v.size() > 0:
		return float(v[0])
	return 0.0

func _noise_hash(x: int, y: int) -> float:
	var h := (x * 374761393 + y * 668265263) & 0x7fffffff
	h = (h ^ (h >> 13)) * 1274126177 & 0x7fffffff
	return float(h & 0xffff) / 65535.0

func noise2(x: float, y: float) -> float:
	var xi := int(floor(x))
	var yi := int(floor(y))
	var xf := x - float(xi)
	var yf := y - float(yi)
	var u := xf * xf * (3.0 - 2.0 * xf)
	var v := yf * yf * (3.0 - 2.0 * yf)
	var a := _noise_hash(xi, yi)
	var b := _noise_hash(xi + 1, yi)
	var c := _noise_hash(xi, yi + 1)
	var d := _noise_hash(xi + 1, yi + 1)
	return lerpf(lerpf(a, b, u), lerpf(c, d, u), v) * 2.0 - 1.0

func _hash(seed: int, k: int) -> float:
	var h := (seed * 1103515245 + k * 12345) & 0x7fffffff
	return float(h % 10000) / 10000.0

# ---- small curve helpers ---------------------------------------------------------------------------------------------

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

func _minmax_curve(v) -> Dictionary:
	if v is float or v is int:
		var c := float(v)
		return {"mode": 0, "c": c, "active": absf(c) > 1e-6}
	if v is Dictionary:
		var scalar := float(v.get("scalar", 1.0))
		var mn = v.get("minCurve")
		var mx = v.get("maxCurve")
		if mn is Array and mx is Array:
			return {"mode": 2, "a": _keys(mn), "b": _keys(mx), "scalar": scalar, "active": true}
		var cu = v.get("curve")
		if cu is Array:
			return {"mode": 1, "a": _keys(cu), "scalar": scalar, "active": true}
		if v.has("min") or v.has("max"):
			var lo := float(v.get("min", 0.0))
			var hi := float(v.get("max", 0.0))
			return {"mode": 3, "min": lo, "max": hi, "scalar": scalar,
				"active": absf(lo) > 1e-6 or absf(hi) > 1e-6}
	if v is Array:
		return {"mode": 1, "a": _keys(v), "scalar": 1.0, "active": true}
	return {"mode": 0, "c": 0.0, "active": false}

func _velocity_axis(cfg: Dictionary, t: float, r: float) -> float:
	var scalar := float(cfg.get("scalar", 1.0))
	match int(cfg.get("mode", 0)):
		1:
			return _sample_signed(cfg["a"], t) * scalar
		2:
			return lerpf(_sample_signed(cfg["a"], t), _sample_signed(cfg["b"], t), r) * scalar
		3:
			return lerpf(float(cfg.get("min", 0.0)), float(cfg.get("max", 0.0)), r) * scalar
		_:
			return float(cfg.get("c", 0.0)) * scalar

## Signed curve keys for velocity curves. Godot's Curve clamps negative
## values to 0, which would drop the downward half of a bob curve and make
## the Snow moon/star particles rise and then teleport back on recycle.
func _keys(keys) -> Array:
	var out: Array = []
	if keys is Array:
		for k in keys:
			if k is Array and k.size() >= 2:
				out.append([clampf(float(k[0]), 0, 1), float(k[1])])
			elif k is Dictionary:
				out.append([clampf(float(k.get("time", 0)), 0, 1), float(k.get("value", 0))])
	out.sort_custom(func(a, b): return a[0] < b[0])
	return out

func _sample_signed(keys: Array, t: float) -> float:
	if keys.is_empty():
		return 0.0
	if t <= float(keys[0][0]):
		return float(keys[0][1])
	for i in range(1, keys.size()):
		var a: Array = keys[i - 1]
		var b: Array = keys[i]
		var t0 := float(a[0])
		var t1 := float(b[0])
		if t <= t1:
			if t1 <= t0:
				return float(b[1])
			return lerpf(float(a[1]), float(b[1]), (t - t0) / (t1 - t0))
	return float(keys[keys.size() - 1][1])

func _curve_any(v) -> Curve:
	if v == null:
		return null
	if v is Dictionary and not v.has("min") and not v.has("max"):
		if v.has("curve") and v["curve"] is Array:
			return _curve_scaled(v["curve"], float(v.get("scalar", 1.0)))
		return null
	if v is Array:
		return _curve(v)
	return null

## SizeModule curves multiply their `scalar` (the fish water ripples use
## scalar 0.5 / 1.2; ignoring it made them twice the authored size).
func _curve_scaled(keys: Array, scalar: float) -> Curve:
	var c := Curve.new(); c.bake_resolution = 32
	var pairs: Array = []
	for k in keys:
		if k is Array and k.size() >= 2:
			pairs.append([clampf(float(k[0]), 0, 1), maxf(float(k[1]) * scalar, 0.0)])
		elif k is Dictionary:
			pairs.append([clampf(float(k.get("time", 0)), 0, 1), maxf(float(k.get("value", 0)) * scalar, 0.0)])
	pairs.sort_custom(func(a, b): return a[0] < b[0])
	if pairs.is_empty(): pairs = [[0, 1], [1, 1]]
	for pair in pairs: c.add_point(Vector2(pair[0], pair[1]))
	return c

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

func _gradient(g: Dictionary) -> Gradient:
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
