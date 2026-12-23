extends SceneTree

func _init() -> void:
	run.call_deferred()


func run() -> void:
	var package = load("res://ui/test-package/package.tres")
	var host := Control.new()
	root.add_child(host)
	var original := Theme.new()
	var frame := StyleBoxTexture.new()
	frame.texture = GradientTexture2D.new()
	frame.content_margin_left = 9
	original.set_stylebox("normal", "Button", frame)
	original.set_color("font_color", "Button", Color.WHITE)
	var other := Theme.new()
	other.set_color("font_color", "Button", Color.GOLD)
	var button := Button.new()
	host.add_child(button)
	package.apply(host, original)
	assert(package.Frames.audit(original, host.theme).converted == 1)
	package.overrides = other
	package.apply(host, original)
	assert(host.theme.get_color("font_color", "Button") == Color.GOLD)
	assert(original.get_color("font_color", "Button") == Color.WHITE)
	package.overrides = null
	package.apply(host, original)
	assert(host.theme.get_color("font_color", "Button") == Color.WHITE)
	assert(host.theme.get_stylebox("normal", "Button").get_margin(SIDE_LEFT) == 9)
	package.close_seconds = 0.2
	package.open_seconds = 0.05
	package.apply(host, original)
	var events := []
	var before := button.get_rect()
	package.transition(button, host.theme, false, func(): events.append("stale"))
	await process_frame
	package.transition(button, host.theme, true, func(): events.append("open"))
	await create_timer(0.3).timeout
	assert(events == ["open"] and button.modulate.a == 1.0)
	assert(button.get_rect() == before)
	package.transition(button, host.theme, false, func(): events.append("closed"))
	await create_timer(0.3).timeout
	assert(events == ["open", "closed"] and button.modulate.a == 0.0)
	print("PACKAGE_OK")
	quit()
