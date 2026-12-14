extends Node2D

## Yellow invincibility halo ported from Stronghold-Protocol's
## `public/js/render/fx/rings.js` `_aura` (the gold soft disc). The ground hex
## is intentionally omitted for the Slay the Spire 2 composition; the aura
## remains a soft gold halo that fades in/out and breathes.

@export var radius := 130.0
@export var squash := 0.52

var _time := 0.0
var _alpha := 0.0
var _target := 1.0
var _disc: Sprite2D
var _cross: Node2D

func _ready() -> void:
	var additive := CanvasItemMaterial.new()
	additive.blend_mode = CanvasItemMaterial.BLEND_MODE_ADD

	_disc = Sprite2D.new()
	_disc.texture = _soft_texture()
	_disc.material = additive
	_disc.modulate = Color(1.0, 0.72, 0.08, 1.0)
	_disc.scale = Vector2(radius / 64.0, radius / 64.0 * squash)
	add_child(_disc)

	_cross = Node2D.new()
	add_child(_cross)
	for angle in [PI / 4.0, -PI / 4.0]:
		var line := Line2D.new()
		line.points = PackedVector2Array([Vector2(-radius, 0), Vector2(radius, 0)])
		line.width = maxf(6.0, radius * 0.045)
		line.default_color = Color(1.0, 0.78, 0.18, 0.55)
		line.rotation = angle
		line.begin_cap_mode = Line2D.LINE_CAP_ROUND
		line.end_cap_mode = Line2D.LINE_CAP_ROUND
		line.material = additive
		_cross.add_child(line)

func set_on(on: bool) -> void:
	_target = 1.0 if on else 0.0

func _process(delta: float) -> void:
	_time += delta
	var speed := 5.0 if _target > _alpha else 3.0
	_alpha = move_toward(_alpha, _target, delta * speed)
	modulate.a = _alpha
	if _alpha <= 0.0 and _target <= 0.0:
		queue_free()
		return
	_disc.modulate.a = 0.55 + 0.12 * sin(_time * 4.0)
	_cross.rotation = _time * 0.65
	_cross.modulate.a = 0.55 + 0.25 * sin(_time * 3.2)

func _soft_texture() -> Texture2D:
	var gradient := Gradient.new()
	gradient.offsets = PackedFloat32Array([0.0, 1.0])
	gradient.colors = PackedColorArray([Color(1, 1, 1, 0.8), Color(1, 1, 1, 0)])
	var texture := GradientTexture2D.new()
	texture.gradient = gradient
	texture.width = 128
	texture.height = 128
	texture.fill = GradientTexture2D.FILL_RADIAL
	texture.fill_from = Vector2(0.5, 0.5)
	texture.fill_to = Vector2(1.0, 0.5)
	return texture
