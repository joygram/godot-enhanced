extends Control

var count := 0


func _ready() -> void:
	$Add.pressed.connect(func() -> void: _set_count(count + 1))
	if not Engine.has_singleton("Gdx"):
		return
	var gdx := Engine.get_singleton("Gdx")
	gdx.register_state("count.set", _state_count, {"value": TYPE_INT}, "Set the counter")
	gdx.register_state("later.show", _state_later, {"frames?": TYPE_INT})
	gdx.register_probe("count", func(_args: Dictionary) -> int: return count)
	gdx.register_probe("save.works", _save_works)
	gdx.register_command("broken", _broken)
	gdx.register_event("count.changed", "The counter has a new value")


func _set_count(value: int) -> void:
	count = value
	$Count.text = str(count)
	if Engine.has_singleton("Gdx"):
		Engine.get_singleton("Gdx").emit_event("count.changed", {"value": count})


func _state_count(args: Dictionary) -> int:
	_set_count(args.value)
	return count


func _state_later(args: Dictionary) -> String:
	for i in args.get("frames", 5):
		await get_tree().process_frame
	$Later.show()
	return "shown"


func _save_works(_args: Dictionary) -> bool:
	DirAccess.make_dir_recursive_absolute("user://saves")
	var file := FileAccess.open("user://saves/slot.txt", FileAccess.WRITE)
	return file != null and file.store_string("saved") and DirAccess.open("user://saves") != null


func _broken(_args: Dictionary) -> int:
	var nothing: Node = null
	return nothing.get_child_count()
