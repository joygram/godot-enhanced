# GDX UI — use the theme's CSS press curves on an existing button.
extends Node

var _button: BaseButton
@export_storage var _motion: Dictionary
@export_storage var _duration_scale := 1.0
var _tween: Tween
var _amount := 0.0
var _saved := {}
@export_storage var _paths: Array[NodePath] = []


static func bind(button: BaseButton, design: Theme) -> bool:
	var role := str(button.theme_type_variation)
	if role.is_empty():
		role = button.get_class()
	var motions: Dictionary = design.get_meta("gdx_press", {})
	if not motions.has(role) and design.has_meta("gdx_default_press"):
		role = str(design.get_meta("gdx_default_press"))
	var duration := float(design.get_meta("gdx_press_scale", 1.0))
	var existing := button.get_node_or_null("GdxPress")
	if existing != null:
		if not existing.has_meta("gdx_press_driver"): return false
		if motions.has(role) and existing.get("_motion") == motions[role] and existing.get("_duration_scale") == duration: return false
		existing.call("_reset")
		existing.free()
	if not motions.has(role) or button.offset_transform_enabled:
		return false
	for link in button.button_down.get_connections():
		if link.callable.get_object() is AnimationPlayer:
			return false
	var driver := new()
	driver.name = "GdxPress"
	driver.set_meta("gdx_press_driver", true)
	driver._button = button
	driver._duration_scale = duration
	driver._motion = motions[role]
	var down: Animation = driver._motion.down
	if not down.get_track_count():
		driver.free()
		return false
	for index in down.get_track_count():
		driver._paths.append(NodePath(":" + str(down.track_get_path(index).get_concatenated_subnames())))
	button.add_child(driver)
	return true


func _ready() -> void:
	# Node.duplicate() copies stored motion data, but the clone must drive its own button.
	_button = get_parent() as BaseButton
	if _button == null or _motion.is_empty(): return
	_button.button_down.connect(_play.bind(true))
	_button.button_up.connect(_play.bind(false))
	_button.visibility_changed.connect(_visibility)


func _visibility() -> void:
	if not _button.is_visible_in_tree():
		_reset()


func _exit_tree() -> void:
	_reset()


func _reset() -> void:
	if _tween and _tween.is_valid():
		_tween.kill()
	if not _saved.is_empty():
		for path: NodePath in _saved:
			_button.set_indexed(path, _saved[path])
		_saved.clear()
		_amount = 0.0
		_button.offset_transform_enabled = false
	_tween = null


var _measured := false


func _record(event: String) -> void:
	if not get_tree().has_meta("gdx_ui_motion"): return
	var counts: Dictionary = get_tree().get_meta("gdx_ui_motion")[event]
	counts["button.press"] = int(counts.get("button.press", 0)) + 1


func _play(down: bool) -> void:
	if not is_inside_tree() or not _button.is_visible_in_tree():
		return
	if _tween and _tween.is_valid():
		_tween.kill()
	var clip: Animation = _motion.down if down else _motion.up
	var start := _amount
	var finish := 1.0 if down else 0.0
	if _saved.is_empty():
		if _button.offset_transform_enabled or not down:
			return
		for path in _paths:
			_saved[path] = _button.get_indexed(path)
		for path: NodePath in [^":offset_transform_visual_only", ^":offset_transform_pivot_ratio"]:
			_saved[path] = _button.get_indexed(path)
	_button.offset_transform_enabled = true
	_button.offset_transform_visual_only = true
	_button.offset_transform_pivot_ratio = _motion.pivot
	_measured = false
	_record("started")
	_tween = create_tween()
	_tween.tween_method(_sample.bind(clip, start, finish), 0.0, 1.0, clip.length * _duration_scale)
	if not down:
		_tween.tween_callback(_reset)


func _sample(progress: float, clip: Animation, start: float, finish: float) -> void:
	var from := clip.bezier_track_interpolate(0, 0.0)
	var to := clip.bezier_track_interpolate(0, clip.length)
	var ratio := progress if is_equal_approx(from, to) else inverse_lerp(from, to, clip.bezier_track_interpolate(0, clip.length * progress))
	_amount = lerpf(start, finish, ratio)
	if not _measured and not is_equal_approx(start, _amount) and _duration_scale > 0.0:
		_record("sampled")
		_measured = true
	if progress >= 1.0: _record("finished")
	var down: Animation = _motion.down
	for index in down.get_track_count():
		var path := _paths[index]
		var a := down.bezier_track_interpolate(index, 0.0)
		var b := down.bezier_track_interpolate(index, down.length)
		_button.set_indexed(path, lerpf(a, b, _amount))
