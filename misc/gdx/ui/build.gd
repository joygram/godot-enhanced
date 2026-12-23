# 노드 설명(JSON) → 씬 저장, 크기마다 실측과 그림. gdx ui 가 실행한다. 설계 = patches/gdx-ui.md.
extends SceneTree

const CHANNELS := {
	"alpha": "modulate:a",
	"x": "offset_transform_position:x", "y": "offset_transform_position:y",
	"rx": "offset_transform_position_ratio:x", "ry": "offset_transform_position_ratio:y",
	"sx": "offset_transform_scale:x", "sy": "offset_transform_scale:y",
	"rot": "offset_transform_rotation",
}
const STYLE_STATES := ["normal", "hover", "pressed", "hover_pressed", "disabled"]

var _root: Control
var _by_key := {}
var _names := {}
var _pivots := {}
var _missing: Array[String] = []
var _fonts := {}
var _surfaces := {}
var _art := {}
var _art_scale := 1.0
var _presses: Array[Dictionary] = []
var _button_roles := {}
var _theme_motion := {}
var _count := 0
var _theme := Theme.new()
var _problems: Array[String] = []


func _initialize() -> void:
	_run.call_deferred()


func _run() -> void:
	var folder := OS.get_cmdline_user_args()[0]
	var spec: Dictionary = JSON.parse_string(FileAccess.get_file_as_string(folder.path_join("spec.json")))
	_art_scale = spec.art_scale
	for item: Dictionary in spec.art:
		_load_art(folder, item)
	_root = _build(spec.root, null)
	if not _missing.is_empty():
		return _finish(folder, {"error": "not loaded: %s" % ", ".join(_missing)})
	_root.set_meta("gdx_ui", {"source": spec.source, "hash": spec.blank_hash})
	for press: Dictionary in _presses:
		_add_press(press)
	if spec.motions.enter:
		_add_player(_root, "Enter", {"enter": spec.motions.enter}, "enter")
	for loop: Dictionary in spec.motions.loops:
		loop.repeat = true
		_add_player(_root, "Loop%s" % str(loop.name).to_pascal_case(), {"loop": loop}, "loop")

	var scene := PackedScene.new()
	var paths := {}
	for key: String in _by_key:
		paths[key] = str(_root.get_path_to(_by_key[key]))
	var problem := scene.pack(_root)
	if problem == OK:
		problem = ResourceSaver.save(scene, folder.path_join("scene.tscn"))
	_root.free()
	if not _problems.is_empty():
		return _finish(folder, {"error": ", ".join(_problems)})
	if problem == OK and not _theme.get_type_list().is_empty():
		if not _theme_motion.is_empty():
			_theme.set_meta("gdx_press", _theme_motion)
		_theme.set_meta("gdx_ui", {"source": spec.source, "hash": spec.blank_hash})
		problem = ResourceSaver.save(_theme, folder.path_join("theme.tres"))
	if problem != OK:
		return _finish(folder, {"error": "scene not saved: %s" % error_string(problem)})

	var results := []
	for size: Array in spec.sizes:
		results.append(await _measure(folder, paths, Vector2i(int(size[0]), int(size[1])), int(spec.scale)))
	_finish(folder, {"sizes": results})


func _finish(folder: String, report: Dictionary) -> void:
	FileAccess.open(folder.path_join("report.json"), FileAccess.WRITE).store_string(JSON.stringify(report))
	quit()


func _measure(folder: String, paths: Dictionary, size: Vector2i, scale: int) -> Dictionary:
	var view := SubViewport.new()
	view.size = size * scale
	view.size_2d_override = size
	view.size_2d_override_stretch = true
	view.transparent_bg = true
	view.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	root.add_child(view)
	var saved := ResourceLoader.load(folder.path_join("scene.tscn"), "", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene
	var screen := saved.instantiate() as Control
	# 비교는 움직임이 끝난 모습으로 한다.
	for player: AnimationPlayer in screen.find_children("*", "AnimationPlayer", true, false):
		player.autoplay = ""
	view.add_child(screen)
	# 줄바꿈하는 글자는 폭이 정해진 다음 높이가 정해져 배치가 여러 번 돈다.
	for i in 6:
		await process_frame
	await RenderingServer.frame_post_draw
	var picture := "godot-%dx%d.png" % [size.x, size.y]
	view.get_texture().get_image().save_png(folder.path_join(picture))
	var rects := {}
	for key: String in paths:
		var rect := (screen.get_node(paths[key]) as Control).get_global_rect()
		rects[key] = [rect.position.x, rect.position.y, rect.size.x, rect.size.y]
	view.free()
	return {"size": [size.x, size.y], "picture": picture, "rects": rects}


func _build(spec: Dictionary, parent: Node) -> Control:
	var node := ClassDB.instantiate(spec.type) as Control
	node.name = spec.name
	if parent:
		parent.add_child(node)
		node.owner = _root
	else:
		_root = node
	_names[spec.name] = node
	for property: String in spec.props:
		node.set(property, _value(property, spec.props[property]))
	if spec.has("key"):
		_by_key[str(int(spec.key))] = node
	if spec.get("id"):
		node.set_meta("gdx_id", spec.id)
	for color: String in spec.colors:
		node.add_theme_color_override(color, _color(spec.colors[color]))
	for constant: String in spec.constants:
		node.add_theme_constant_override(constant, int(spec.constants[constant]))
	if spec.has("font"):
		_apply_font(node, spec)
	for style: String in spec.get("styles", {}):
		node.add_theme_stylebox_override(style, _surface(spec.styles[style]))
	if spec.get("emptyFocus"):
		node.add_theme_stylebox_override("focus", _surface(null))
	for type: String in spec.get("themeTypes", []):
		_add_theme_type(node, type)
	if spec.has("pivot"):
		_pivots[node] = spec.pivot
	if spec.has("transform"):
		_enable_transform(node)
		var move: Dictionary = spec.transform
		node.offset_transform_position = Vector2(move.x, move.y)
		node.offset_transform_position_ratio = Vector2(move.rx, move.ry)
		node.offset_transform_scale = Vector2(move.sx, move.sy)
		node.offset_transform_rotation = move.rot
	for child: Dictionary in spec.get("children", []):
		_build(child, node)
	if spec.has("press"):
		_presses.append({"node": node, "press": spec.press})
	return node


# data-theme 요소의 모양 → 테마 항목. 기존 화면은 씬을 고치지 않고 이 이름으로 새 모양을 받는다.
func _add_theme_type(node: Control, type: String) -> void:
	if type in _theme.get_type_list():
		_problems.append("theme type %s is on two elements" % type)
		return
	if node is Button:
		if not _button_roles.has(node):
			_button_roles[node] = []
		_button_roles[node].append(type)
	_theme.add_type(type)
	if type != node.get_class():
		_theme.set_type_variation(type, node.get_class())
	var kinds := {"theme_override_styles/": Theme.DATA_TYPE_STYLEBOX, "theme_override_colors/": Theme.DATA_TYPE_COLOR,
		"theme_override_fonts/": Theme.DATA_TYPE_FONT, "theme_override_font_sizes/": Theme.DATA_TYPE_FONT_SIZE}
	for property in node.get_property_list():
		for prefix: String in kinds:
			if property.name.begins_with(prefix) and property.usage & PROPERTY_USAGE_CHECKED:
				_theme.set_theme_item(kinds[prefix], property.name.trim_prefix(prefix), type, node.get(property.name))


func _enable_transform(node: Control) -> void:
	var pivot: Array = _pivots.get(node, [0.5, 0.5])
	node.offset_transform_enabled = true
	node.offset_transform_pivot_ratio = Vector2(pivot[0], pivot[1])


func _value(property: String, value: Variant) -> Variant:
	match property:
		"custom_minimum_size", "custom_maximum_size":
			return Vector2(value[0], value[1])
		"texture":
			return _load(value)
		"modulate":
			return _color(value)
	return value


func _load(path: String) -> Resource:
	var found := load(path) if ResourceLoader.exists(path) else null
	if not found and path not in _missing:
		_missing.append(path)
	return found


func _color(value: Array) -> Color:
	return Color(value[0], value[1], value[2], value[3])


# 줄 높이는 글자 위아래에 반씩 나뉜다. 엔진의 줄 간격과 안쪽 여백으로 같은 자리를 만든다.
func _apply_font(node: Control, spec: Dictionary) -> void:
	var font := _load(spec.font) as Font
	if not font:
		return
	if node is Label:
		node.add_theme_constant_override("line_spacing", 0)
	var spacing := int(spec.get("letterSpacing", 0))
	if spacing:
		var id := "%s|%d" % [spec.font, spacing]
		if not _fonts.has(id):
			var variation := FontVariation.new()
			variation.base_font = font
			variation.spacing_glyph = spacing
			variation.resource_scene_unique_id = _next_id("font")
			_fonts[id] = variation
		font = _fonts[id]
	node.add_theme_font_override("font", font)
	node.add_theme_font_size_override("font_size", int(spec.fontSize))
	if spec.has("lineHeight"):
		var extra := float(spec.lineHeight) - font.get_height(int(spec.fontSize))
		if node is Label:
			node.add_theme_constant_override("line_spacing", roundi(extra))
		for style: String in spec.styles:
			if style in STYLE_STATES:
				var margin: Array = spec.styles[style].margin
				spec.styles[style] = spec.styles[style].duplicate()
				spec.styles[style].margin = [margin[0], maxf(margin[1] + floorf(extra / 2.0), 0.0), margin[2], maxf(margin[3] + ceilf(extra / 2.0), 0.0)]


func _surface(spec: Variant) -> StyleBox:
	var id := JSON.stringify(spec)
	if _surfaces.has(id):
		return _surfaces[id]
	var box: StyleBox
	if spec == null:
		box = StyleBoxEmpty.new()
		box.resource_scene_unique_id = _next_id("empty")
		_surfaces[id] = box
		return box
	if spec.fills.is_empty() and spec.shadows.is_empty() and not spec.border and not spec.frame and spec.pictures.is_empty():
		box = StyleBoxEmpty.new()
	else:
		var layered := StyleBoxLayered.new()
		var fills: Array[SurfaceFill] = []
		for fill: Dictionary in spec.fills:
			fills.append(_fill(fill))
		layered.fills = fills
		var shadows: Array[SurfaceShadow] = []
		for from: Dictionary in spec.shadows:
			var shadow := SurfaceShadow.new()
			shadow.color = _color(from.color)
			shadow.offset = Vector2(from.offset[0], from.offset[1])
			shadow.blur = from.blur
			shadow.spread = from.spread
			shadow.inset = from.inset
			shadow.resource_scene_unique_id = _next_id("shadow")
			shadows.append(shadow)
		layered.shadows = shadows
		if spec.border:
			layered.border = _fill(spec.border)
		if spec.frame:
			layered.frame = _frame(spec.frame)
		var pictures: Array[SurfacePicture] = []
		for from: Dictionary in spec.pictures:
			var picture := SurfacePicture.new()
			picture.texture = _art[from.art]
			picture.size = Vector2(from.size[0], from.size[1])
			picture.anchor = Vector2(from.anchor[0], from.anchor[1])
			picture.offset = Vector2(from.offset[0], from.offset[1])
			picture.outset = _sides(from.outset)
			picture.resource_scene_unique_id = _next_id("picture")
			pictures.append(picture)
		layered.pictures = pictures
		for side in 4:
			layered.set_border_width(side, spec.width[side])
			layered.set_corner_radius(side, spec.radius[side])
		box = layered
	for side in 4:
		box.set_content_margin(side, spec.margin[side])
	box.resource_scene_unique_id = _next_id("surface")
	_surfaces[id] = box
	return box


func _sides(values: Array) -> Vector4:
	return Vector4(values[0], values[1], values[2], values[3])


func _frame(spec: Dictionary) -> SurfaceFrame:
	var frame := SurfaceFrame.new()
	frame.texture = _art[spec.art]
	if spec.has("columns"):
		frame.columns = PackedFloat32Array(spec.columns)
		frame.rows = PackedFloat32Array(spec.rows)
		frame.density = spec.density
	else:
		# 화면 크기로 구운 그림. 네 모서리 사이가 띠 하나씩이다.
		var size := frame.texture.get_size()
		var corners := _sides(spec.width) * _art_scale
		frame.columns = PackedFloat32Array([corners.x, size.x - corners.z])
		frame.rows = PackedFloat32Array([corners.y, size.y - corners.w])
		frame.density = _art_scale
	frame.outset = _sides(spec.outset)
	frame.draw_center = spec.center
	frame.tiled = spec.tiled
	frame.resource_scene_unique_id = _next_id("frame")
	return frame


# 구운 그림을 자원으로 바꾼다. 씬에는 저장될 자리를 적어 두고, 옮기는 일은 ui.mjs 가 검사 뒤에 한다.
func _load_art(folder: String, item: Dictionary) -> void:
	var image := Image.load_from_file(item.png)
	image.fix_alpha_edges()
	var texture := PortableCompressedTexture2D.new()
	texture.keep_compressed_buffer = true # 없으면 저장된 파일에 그림이 들어가지 않는다.
	texture.create_from_image(image, PortableCompressedTexture2D.COMPRESSION_MODE_LOSSLESS)
	texture.set_meta("gdx_ui_art", item.digest)
	var file := folder.path_join("art/%s.res" % item.id)
	ResourceSaver.save(texture, file)
	# 저장된 파일로 화면을 그려야, 파일이 잘못됐을 때 비교에서 드러난다.
	var saved := ResourceLoader.load(file, "", ResourceLoader.CACHE_MODE_IGNORE) as Texture2D
	if not saved or not saved.get_image() or Vector2i(saved.get_size()) != image.get_size():
		_problems.append("picture not saved: %s" % item.path)
		saved = texture
	saved.take_over_path(item.path)
	_art[item.id] = saved


func _fill(spec: Dictionary) -> SurfaceFill:
	var fill := SurfaceFill.new()
	fill.resource_scene_unique_id = _next_id("fill")
	if spec.type == "color":
		fill.color = _color(spec.color)
		return fill
	var gradient := Gradient.new()
	var offsets := PackedFloat32Array()
	var colors := PackedColorArray()
	for stop: Array in spec.stops:
		offsets.append(stop[0])
		colors.append(_color(stop[1]))
	gradient.offsets = offsets
	gradient.colors = colors
	gradient.resource_scene_unique_id = _next_id("gradient")
	fill.gradient = gradient
	if spec.type == "linear":
		fill.type = SurfaceFill.TYPE_LINEAR
		fill.angle = spec.angle
	else:
		fill.type = SurfaceFill.TYPE_RADIAL
		fill.center = Vector2(spec.center[0], spec.center[1])
		fill.radius = Vector2(spec.radius[0], spec.radius[1])
	return fill


# 같은 시안은 늘 같은 파일이 된다.
func _next_id(kind: String) -> String:
	_count += 1
	return "%s_%d" % [kind, _count]


func _add_player(host: Node, player_name: String, clips: Dictionary, autoplay: String) -> AnimationPlayer:
	var player := AnimationPlayer.new()
	player.name = player_name
	host.add_child(player, true)
	player.owner = _root
	var library := AnimationLibrary.new()
	library.resource_scene_unique_id = _next_id("motions")
	for clip: String in clips:
		library.add_animation(clip, _animation(clips[clip], host))
	player.add_animation_library("", library)
	player.autoplay = autoplay
	return player


func _animation(spec: Dictionary, host: Node) -> Animation:
	var animation := Animation.new()
	animation.resource_scene_unique_id = _next_id("motion")
	animation.length = spec.length
	if spec.get("repeat"):
		animation.loop_mode = Animation.LOOP_LINEAR
	for track: Dictionary in spec.tracks:
		var node: Control = track.node if track.has("node") else _by_key[str(int(track.key))]
		if track.channel != "alpha":
			_enable_transform(node)
		var index := animation.add_track(Animation.TYPE_BEZIER)
		animation.track_set_path(index, NodePath("%s:%s" % [host.get_path_to(node), CHANNELS[track.channel]]))
		_add_keys(animation, index, track.keys)
	return animation


# cubic-bezier 의 손잡이 = 베지어 키의 손잡이. 값과 시간의 배율만 다르다.
func _add_keys(animation: Animation, track: int, keys: Array) -> void:
	var points: Array[Dictionary] = []
	for i in keys.size():
		var key: Dictionary = keys[i]
		if points.is_empty() or not is_equal_approx(points[-1].at, key.at):
			points.append({"at": key.at, "value": key.value, "in": Vector2.ZERO, "out": Vector2.ZERO})
		if i == keys.size() - 1:
			break
		var next: Dictionary = keys[i + 1]
		var span := Vector2(next.at - key.at, next.value - key.value)
		if key.easing.has("bezier"):
			var curve: Array = key.easing.bezier
			points[-1].out = Vector2(curve[0], curve[1]) * span
			points.append({"at": next.at, "value": next.value, "in": Vector2(curve[2] - 1.0, curve[3] - 1.0) * span, "out": Vector2.ZERO})
			continue
		var steps: Array = key.easing.points
		for j in range(1, steps.size()):
			var at := Vector2(key.at, key.value) + Vector2(steps[j][0], steps[j][1]) * span
			var third := (at - Vector2(points[-1].at, points[-1].value)) / 3.0
			points[-1].out = third
			points.append({"at": at.x, "value": at.y, "in": -third, "out": Vector2.ZERO})
	for point in points:
		animation.bezier_track_insert_key(track, point.at, point.value, point.in, point.out)


func _add_press(entry: Dictionary) -> void:
	var host: Control = entry.node
	var press: Dictionary = entry.press
	var clip := func(from: Dictionary, to: Dictionary, timing: Dictionary) -> Dictionary:
		var length: float = maxf(timing.duration, 0.001)
		var tracks := []
		for channel: String in ["x", "y", "sx", "sy", "rot"]:
			if not is_equal_approx(from[channel], to[channel]):
				tracks.append({"node": host, "channel": channel, "keys": [
					{"at": 0.0, "value": from[channel], "easing": timing.easing}, {"at": length, "value": to[channel], "easing": timing.easing}]})
		return {"length": length, "tracks": tracks}
	var player := _add_player(host, "Press", {
		"down": clip.call(press.from, press.to, press.down), "up": clip.call(press.to, press.from, press.up)}, "")
	var button: Button = _names[press.button]
	for role: String in _button_roles.get(button, []):
		_theme_motion[role] = {"down": player.get_animation("down"), "up": player.get_animation("up"), "pivot": host.offset_transform_pivot_ratio}
	button.button_down.connect(player.play.bind(&"down"), CONNECT_PERSIST)
	button.button_up.connect(player.play.bind(&"up"), CONNECT_PERSIST)
