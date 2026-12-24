# One resource per visual theme. Compose from the unmodified source on each switch.
extends Resource

const Frames := preload("gdx_frames.gd")
const Motion := preload("theme_motion.gd")

@export var overrides: Theme
@export var press_curves: Theme
@export_range(0.25, 2.5, 0.01) var press_duration_scale := 1.0
@export var fallback_press_role := ""
@export_range(0, 2, 0.01) var open_seconds := 0.0
@export_range(0, 2, 0.01) var close_seconds := 0.0


func compose(original: Theme) -> Theme:
	var base := original
	if overrides != null:
		base = original.duplicate() as Theme
		base.merge_with(overrides)
	var active := Frames.compose(base, press_curves)
	if not fallback_press_role.is_empty():
		active.set_meta("gdx_default_press", fallback_press_role)
	active.set_meta("gdx_press_scale", press_duration_scale)
	active.set_meta("gdx_open_seconds", open_seconds)
	active.set_meta("gdx_close_seconds", close_seconds)
	return active


func apply(host: Control, original: Theme) -> Theme:
	host.theme = compose(original)
	install(host)
	return host.theme


# The caller owns visibility, input and close signals. Reversing cancels stale callbacks.
static func transition(panel: Control, active: Theme, opening: bool, finished := Callable()) -> void:
	var previous := panel.get_meta("gdx_transition", null) as Tween if panel.has_meta("gdx_transition") else null
	if previous != null and previous.is_valid(): previous.kill()
	var duration := float(active.get_meta("gdx_open_seconds" if opening else "gdx_close_seconds", 0.0))
	var target := 1.0 if opening else 0.0
	if duration <= 0.0 or not panel.is_inside_tree() or is_equal_approx(panel.modulate.a, target):
		panel.remove_meta("gdx_transition")
		panel.modulate.a = target
		if finished.is_valid(): finished.call()
		return
	var tween := panel.create_tween().set_pause_mode(Tween.TWEEN_PAUSE_PROCESS)
	panel.set_meta("gdx_transition", tween)
	tween.tween_property(panel, "modulate:a", target, duration * absf(target - panel.modulate.a)).set_trans(Tween.TRANS_SINE)
	tween.tween_callback(func() -> void:
		panel.remove_meta("gdx_transition")
		if finished.is_valid(): finished.call())


static func install(host: Control) -> void:
	var tree := host.get_tree()
	if tree == null:
		return
	var callback := _added.bind(host)
	if not tree.node_added.is_connected(callback):
		tree.node_added.connect(callback)
		host.tree_exiting.connect(func() -> void:
			tree.node_added.disconnect(callback)
		, CONNECT_ONE_SHOT)
	for button in host.find_children("*", "BaseButton", true, false):
		_bind(button, host)


static func _added(node: Node, host: Control) -> void:
	if node is BaseButton:
		_bind.call_deferred(node, host)


static func _bind(node: Node, host: Control) -> void:
	if not is_instance_valid(host) or not is_instance_valid(node) or not host.is_ancestor_of(node):
		return
	if node is BaseButton and host.theme != null:
		Motion.bind(node, host.theme)
