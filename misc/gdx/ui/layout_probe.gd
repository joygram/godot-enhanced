# GDX live layout measurements. Register only in a development session.
extends RefCounted

static func install(tree: SceneTree, locale: String, touch_min: float) -> void:
	if Engine.has_singleton("Gdx"):
		tree.set_meta("gdx_ui_motion", {"started": {}, "sampled": {}, "finished": {}})
		Engine.get_singleton("Gdx").register_probe("ui.motion", _motion.bind(tree))
		Engine.get_singleton("Gdx").register_probe("ui.components", _components.bind(tree, locale, touch_min))
		Engine.get_singleton("Gdx").register_probe("ui.layout", _snapshot.bind(tree, locale, touch_min))


static func _motion(_args: Dictionary, tree: SceneTree) -> Dictionary:
	return tree.get_meta("gdx_ui_motion").duplicate(true)


# Engine-generated names include a process-wide counter. Compare structural slots instead.
static func _layout_path(node: Node) -> String:
	var parts := PackedStringArray()
	while node != null:
		var part := str(node.name)
		if part.begins_with("@"):
			part = "@%s[%d]" % [node.get_class(), node.get_index()]
		parts.append(part)
		node = node.get_parent()
	parts.reverse()
	return "/" + "/".join(parts)


static func _components(_args: Dictionary, tree: SceneTree, locale: String, touch_min: float) -> Dictionary:
	return _snapshot({"components": true}, tree, locale, touch_min)


static func _snapshot(_args: Dictionary, tree: SceneTree, locale: String, touch_min: float) -> Dictionary:
	var items := []
	var screen := tree.root.get_visible_rect()
	var screen_to_root := tree.root.get_screen_transform().affine_inverse()
	for node in tree.root.find_children("*", "Control", true, false):
		var control := node as Control
		var window := control.get_viewport() as Window
		if window == null or not window.visible or not control.is_visible_in_tree():
			continue
		if window != tree.root and not window.is_embedded():
			continue
		var measured := (control is TextureRect or control is BaseButton or control is Label or control is RichTextLabel or control is PanelContainer or control is MarginContainer)
		if not measured and not _args.get("components", false): continue
		var to_root := Transform2D.IDENTITY if window == tree.root else screen_to_root * window.get_screen_transform()
		var rect := to_root * control.get_global_rect()
		if not rect.has_area() or not screen.intersects(rect):
			continue
		var visible := screen.intersection(to_root * window.get_visible_rect())
		var alpha := control.modulate.a * control.self_modulate.a
		var owner := control.get_parent_control()
		while owner != null:
			alpha *= owner.modulate.a
			if owner.clip_contents:
				visible = visible.intersection(to_root * owner.get_global_rect())
			owner = owner.get_parent_control()
		if not visible.intersects(rect) or alpha <= 0.0:
			continue
		var style := "panel" if control is PanelContainer or control is Panel else "normal"
		var box := control.get_theme_stylebox(style) if control.has_theme_stylebox(style) else null
		var pad := [0.0, 0.0, 0.0, 0.0]
		for side in 4:
			if control is MarginContainer:
				pad[side] = control.get_theme_constant(["margin_left", "margin_top", "margin_right", "margin_bottom"][side])
			elif box:
				pad[side] = box.get_margin(side)
		var item := {"path": str(control.get_path()), "layoutPath": _layout_path(control), "id": str(control.get_meta("gdx_id", "")),
			"role": str(control.theme_type_variation) if control.theme_type_variation else control.get_class(),
			"kind": control.get_class(), "button": control is BaseButton,
			"rect": [rect.position.x, rect.position.y, rect.size.x, rect.size.y], "padding": pad}
		if window != tree.root:
			item.window = str(window.get_path())
		var exposed := visible.intersection(rect)
		item.visibleRect = [exposed.position.x, exposed.position.y, exposed.size.x, exposed.size.y]
		if _args.get("components", false):
			var source: Node = control
			while source != null and source.scene_file_path.is_empty(): source = source.get_parent()
			item.source = source.scene_file_path if source != null else ""
			item.state = "default"
			if control is BaseButton:
				item.state = "disabled" if control.disabled else ("pressed" if control.button_pressed else "normal")
				if control.has_theme_stylebox(item.state): box = control.get_theme_stylebox(item.state)
			if box != null:
				item.style = box.get_class()
				var actual: Texture2D
				if box is StyleBoxTexture: actual = box.texture
				elif "frame" in box and box.frame is SurfaceFrame: actual = box.frame.texture
				if actual:
					item.art = actual.resource_path
					if "frame" in box and "region" in box and "tint" in box and box.frame is SurfaceFrame:
						item.style = "GdxFrame"
						item.tint = box.tint.to_html()
						item.slice = [box.frame.columns[0], box.frame.rows[0],
							box.region.size.x - box.frame.columns[1], box.region.size.y - box.frame.rows[1]]
					elif box is StyleBoxTexture: item.tint = box.modulate_color.to_html()
				elif box is StyleBoxFlat: item.fill = box.bg_color.to_html()
			item.custom = not measured
		if control is BaseButton:
			item.disabled = control.disabled
		if control is TextureRect or control is TextureButton or control is Button:
			var texture: Texture2D
			if control is TextureRect: texture = control.texture
			elif control is TextureButton: texture = control.texture_normal
			else: texture = control.icon
			item.image = texture != null and alpha > 0.0
			if texture != null: item.texture = texture.resource_path
		if control is Label or control is Button:
			var text := control.atr(control.text)
			if control is Label and control.uppercase:
				text = text.to_upper()
			if not text.is_empty():
				var settings: LabelSettings = control.label_settings if control is Label else null
				var font := settings.font if settings and settings.font else control.get_theme_font("font")
				var pixels := settings.font_size if settings else control.get_theme_font_size("font_size")
				var room: float = control.size.x - pad[0] - pad[2]
				if control is Button and control.icon and control.icon_alignment != HORIZONTAL_ALIGNMENT_CENTER:
					var icon_width := float(control.icon.get_width())
					var cap := control.get_theme_constant("icon_max_width")
					if control.expand_icon:
						var height := maxf(0, control.size.y - pad[1] - pad[3])
						icon_width = height * icon_width / maxf(1, control.icon.get_height())
					if cap > 0:
						icon_width = minf(icon_width, cap)
					room -= icon_width + control.get_theme_constant("h_separation")
				var width := 0.0
				for line in text.split("\n"):
					width = maxf(width, font.get_string_size(line, HORIZONTAL_ALIGNMENT_LEFT, -1, pixels).x)
				if _args.get("components", false):
					item.lineHeight = font.get_height(pixels)
					item.ink = control.get_theme_color("font_color").to_html()
				item.merge({"text": text, "font": pixels, "width": width, "room": room,
					"wrap": control.autowrap_mode != TextServer.AUTOWRAP_OFF})
				if control is Label:
					item.lines = control.get_line_count()
					item.visibleLines = control.get_visible_line_count()
		elif control is RichTextLabel:
			item.text = control.get_parsed_text()
			item.width = control.get_content_width()
			item.room = control.size.x - pad[0] - pad[2]
			item.font = control.get_theme_font_size("normal_font_size")
			item.wrap = control.autowrap_mode != TextServer.AUTOWRAP_OFF
			item.contentHeight = control.get_content_height()
			item.scroll = control.scroll_active
		items.append(item)
	return {"locale": locale, "viewport": [screen.size.x, screen.size.y], "touchMin": touch_min, "items": items}
