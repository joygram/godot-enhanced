extends SceneTree

func _initialize() -> void:
	_test.call_deferred()

func _test() -> void:
	var helper = load("res://ui/press-helper.gd")
	var design := load("res://ui/press-demo.theme.tres") as Theme
	var button := Button.new()
	root.add_child(button)
	assert(helper.bind(button, design))
	assert(not helper.bind(button, design))
	button.button_down.emit()
	await create_timer(0.04).timeout
	assert(button.offset_transform_enabled)
	assert(button.offset_transform_scale.x < 1.0)
	button.button_up.emit()
	await create_timer(0.02).timeout
	button.button_down.emit()
	await create_timer(0.5).timeout
	assert(button.offset_transform_scale.x < 1.0)
	button.hide()
	assert(not button.offset_transform_enabled)
	button.show()
	button.button_down.emit()
	await create_timer(0.05).timeout
	button.button_up.emit()
	await create_timer(0.5).timeout
	assert(not button.offset_transform_enabled)
	assert(button.offset_transform_scale == Vector2.ONE)
	button.button_down.emit()
	await process_frame
	assert(button.offset_transform_enabled)
	assert(not helper.bind(button, Theme.new()))
	assert(not button.has_node("GdxPress") and not button.offset_transform_enabled)
	assert(helper.bind(button, design))
	assert(button.button_down.get_connections().size() == 1)
	print("PRESS_OK")
	quit()
