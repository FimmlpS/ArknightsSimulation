extends Node

## Cross-effect depth ordering for a 2D battle.
##
## Inside one descriptor the player keeps the authored sorting order; between
## different effects this node assigns a depth bucket from the effect root's
## screen Y and/or an explicit bucket:
##   0 default (sort with the unit)
##   1 ground (under everything on the tile)
##   2 behind the unit
##   3 over the unit
##   4 front (screen overlay)
## The player shifts all of its layers together, so the source-internal order
## is preserved.
##
## True per-pixel depth (a splash wrapping behind one unit and in front of
## another) needs the 3D SubViewport path; this depth-bucket model is the cheap
## 2D approximation that is enough for a handful of overlapping STS2 effects.

@export var depth_scale := 8.0
## Y considered depth 0; usually the arena's horizon.
@export var bias := 0.0
@export var units: Array[NodePath] = []
@export var effects: Array[NodePath] = []
## Optional explicit bucket per effect (parallel to `effects`; empty = auto).
@export var effect_buckets: Array[int] = []

func _process(_delta: float) -> void:
	_sort()

func _sort() -> void:
	for p in units:
		var n := get_node_or_null(p)
		if n is Node2D:
			n.z_index = _z(n as Node2D)
	for i in effects.size():
		var n := get_node_or_null(effects[i])
		if n == null:
			continue
		if n.has_method("set_depth_bucket"):
			var bucket := effect_buckets[i] if i < effect_buckets.size() else 0
			if bucket == 0:
				bucket = 2 if _y(n) < bias else 0
			n.call("set_depth_bucket", bucket)
		elif n is Node2D:
			n.z_index = _z(n as Node2D)

func _y(n: Node) -> float:
	return (n as Node2D).global_position.y if n is Node2D else 0.0

func _z(n: Node2D) -> int:
	return clampi(int((n.global_position.y - bias) * depth_scale), -4000, 4000)
