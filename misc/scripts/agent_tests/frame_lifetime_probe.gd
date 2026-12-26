extends SceneTree

class ShortcutReceiver extends Control:
	var hits := 0

	func _shortcut_input(_event):
		hits += 1

class ShortcutRemover extends Node:
	var detached: Control
	var disabled: Control
	var calls := 0

	func _shortcut_input(_event):
		calls += 1
		detached.get_parent().remove_child(detached)
		disabled.set_process_shortcut_input(false)

class GroupOwner extends Node:
	var payload: RefCounted

class MovingNode extends Node:
	var target: Node
	var ticks := 0
	var physics_ticks := 0

	func _process(_delta):
		ticks += 1
		if target:
			target.process_thread_group = Node.PROCESS_THREAD_GROUP_MAIN_THREAD
			target = null

	func _physics_process(_delta):
		physics_ticks += 1

class CancelOnce extends Object:
	var attempts := 0

	func _notification(what):
		if what == NOTIFICATION_PREDELETE:
			attempts += 1
			if attempts == 1:
				cancel_free()

var frames := []
var order := []
var posts := 0
var submitted := 0
var expected := []

func _initialize():
	RenderingServer.frame_pre_draw.connect(before_draw)
	RenderingServer.frame_post_draw.connect(after_draw)
	run.call_deferred()

func before_draw():
	submitted += 1

func schedule():
	expected.append(submitted + 1)
	RenderingServer.request_frame_drawn_callback(first)

func after_draw():
	posts += 1

func first():
	frames.append(posts + 1)
	order.append("first")
	if frames.size() < 3:
		schedule()

func retire_group(mode):
	var owner := GroupOwner.new()
	owner.process_thread_group = mode
	root.add_child(owner)
	var payload := RefCounted.new()
	var weak: WeakRef = weakref(payload)
	owner.set_deferred_thread_group(&"payload", payload)
	owner.free()
	return weak

func run():
	var remover := ShortcutRemover.new()
	remover.detached = ShortcutReceiver.new()
	remover.disabled = ShortcutReceiver.new()
	var live := ShortcutReceiver.new()
	root.add_child(remover)
	root.add_child(remover.detached)
	root.add_child(remover.disabled)
	root.add_child(live)
	var event := InputEventKey.new()
	event.keycode = KEY_F9
	event.pressed = true
	root.push_input(event)
	assert(remover.calls == 1 and live.hits == 1)
	assert(remover.detached.hits == 0 and remover.disabled.hits == 0)
	remover.detached.free()
	remover.disabled.free()
	remover.free()
	live.free()
	var refs := []
	for i in 130:
		refs.append(retire_group(Node.PROCESS_THREAD_GROUP_MAIN_THREAD if i % 2 else Node.PROCESS_THREAD_GROUP_SUB_THREAD))
	var obj := CancelOnce.new()
	queue_delete(obj)
	queue_delete(obj)
	var dead := Node.new()
	dead.queue_free()
	dead.free()
	await process_frame
	await process_frame
	assert(is_instance_valid(obj) and obj.attempts == 1 and not obj.is_queued_for_deletion())
	queue_delete(obj)
	for weak in refs:
		assert(weak.get_ref() == null)
	var mover := MovingNode.new()
	var moved := MovingNode.new()
	mover.target = moved
	mover.process_priority = -5
	root.add_child(mover)
	root.add_child(moved)
	await process_frame
	assert(mover.ticks == 1 and moved.ticks == 0)
	await process_frame
	assert(mover.ticks == 2 and moved.ticks == 1)
	await physics_frame
	await physics_frame
	assert(moved.physics_ticks > 0)
	mover.queue_free()
	moved.queue_free()
	var vp := SubViewport.new()
	vp.size = Vector2i(32, 32)
	root.add_child(vp)
	RenderingServer.viewport_set_measure_render_time(vp.get_viewport_rid(), true)
	schedule()
	RenderingServer.request_frame_drawn_callback(func(): order.append("second"))
	while frames.size() < 3:
		await RenderingServer.frame_post_draw
	assert(frames.size() == 3 and frames == expected, "Frames %s expected %s" % [frames, expected])
	assert(order == ["first", "second", "first", "first"])
	assert(not is_instance_valid(obj))
	RenderingServer.frame_pre_draw.disconnect(before_draw)
	RenderingServer.frame_post_draw.disconnect(after_draw)
	RenderingServer.viewport_set_measure_render_time(vp.get_viewport_rid(), false)
	RenderingServer.viewport_set_measure_render_time(vp.get_viewport_rid(), true)
	vp.queue_free()
	await process_frame
	await process_frame
	assert(not is_instance_valid(vp))
	print("FRAME_LIFETIME_OK")
	quit()
