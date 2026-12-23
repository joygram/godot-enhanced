extends SceneTree


func _initialize() -> void:
	_test.call_deferred()


func _test() -> void:
	var frames = load("res://ui/test-frames.gd")
	var source := StyleBoxTexture.new()
	source.texture = GradientTexture2D.new()
	source.modulate_color = Color.BROWN
	source.axis_stretch_vertical = StyleBoxTexture.AXIS_STRETCH_MODE_TILE
	source.set_texture_margin_all(5)
	source.content_margin_left = 12
	var converted = frames.convert_frame(source)
	assert(converted != source and frames.texture(converted) == source.texture)
	assert(converted.get_minimum_size() == source.get_minimum_size())
	assert(converted.tint == Color.BROWN and converted.vertical == RenderingServer.NINE_PATCH_TILE)
	assert(converted.frame.columns[0] == 5)
	var original := Theme.new()
	original.set_stylebox("normal", "Button", source)
	original.set_stylebox("disabled", "Button", StyleBoxTexture.new())
	var active: Theme = frames.compose(original, null)
	var report: Dictionary = frames.audit(original, active)
	assert(report.converted == 1 and report.preserved == ["Button.disabled"] and report.issues.is_empty())
	active.get_stylebox("normal", "Button").content_margin_left = 9
	assert(frames.audit(original, active).issues == ["Button.normal content margin changed"])
	active.clear_stylebox("normal", "Button")
	assert(frames.audit(original, active).issues == ["Button.normal missing"])
	assert(original.get_stylebox("normal", "Button") == source and source.content_margin_left == 12)
	root.gui_embed_subwindows = true
	var layer := Window.new()
	layer.name = "Results"
	layer.borderless = true
	layer.size = Vector2i(200, 120)
	root.add_child(layer)
	layer.position = Vector2i(30, 40)
	var icon := TextureRect.new()
	icon.set_meta("gdx_id", "reward")
	icon.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	icon.texture = GradientTexture1D.new()
	icon.position = Vector2(10, 15)
	icon.size = Vector2(24, 24)
	layer.add_child(icon)
	layer.show()
	await process_frame
	await process_frame
	var probe = load("res://ui/test-layout-probe.gd")
	var visible: Array = probe._snapshot({}, self, "en", 24).items
	assert(visible.size() == 1)
	assert(visible[0].window == "/root/Results" and visible[0].image)
	var rect: Array = visible[0].rect
	assert(Rect2(rect[0], rect[1], rect[2], rect[3]).is_equal_approx(Rect2(40, 55, 24, 24)))
	layer.hide()
	await process_frame
	assert(probe._snapshot({}, self, "en", 24).items.is_empty())
	print("EMBEDDED_LAYOUT_OK")
	quit()
