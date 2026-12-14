@tool
extends EditorPlugin

## The Stronghold FX runtime is descriptor-driven and needs no editor
## singleton; this plugin exists so projects can enable it in Project Settings
## and find the shared player / particle / shader files as one addon.

func _enter_tree() -> void:
	print("Stronghold FX runtime available at res://addons/stronghold_fx/")
