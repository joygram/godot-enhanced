# Convert a scene's own nine-slice artwork for GDX UI. Never substitute unrelated art.
extends RefCounted


# Keep GE frame guides, but submit one nine-patch so partial repeats, tint and
# small destinations use the same sampling as the source scene.
class GdxFrame extends StyleBox:
	@export var frame: SurfaceFrame
	@export var region: Rect2
	@export var tint := Color.WHITE
	@export var horizontal: RenderingServer.NinePatchAxisMode
	@export var vertical: RenderingServer.NinePatchAxisMode

	func _get_draw_rect(rect: Rect2) -> Rect2:
		var pad := frame.outset
		return rect.grow_individual(pad.x, pad.y, pad.z, pad.w)

	func _draw(canvas: RID, rect: Rect2) -> void:
		var start := Vector2(frame.columns[0], frame.rows[0])
		var end := region.size - Vector2(frame.columns[1], frame.rows[1])
		RenderingServer.canvas_item_add_nine_patch(canvas, _get_draw_rect(rect), region,
			frame.texture.get_rid(), start, end, horizontal, vertical, frame.draw_center, tint)


static func convert_frame(source: StyleBoxTexture) -> StyleBox:
	var image := source.texture
	if image == null or image is AtlasTexture: return source
	var region := source.region_rect
	if not region.has_area(): region = Rect2(Vector2.ZERO, image.get_size())
	var extent := region.size
	var x0 := source.get_texture_margin(SIDE_LEFT)
	var x1 := extent.x - source.get_texture_margin(SIDE_RIGHT)
	var y0 := source.get_texture_margin(SIDE_TOP)
	var y1 := extent.y - source.get_texture_margin(SIDE_BOTTOM)
	var art := SurfaceFrame.new()
	art.texture = image
	art.columns = PackedFloat32Array([x0, x1])
	art.rows = PackedFloat32Array([y0, y1])
	art.draw_center = source.draw_center
	art.outset = Vector4(source.expand_margin_left, source.expand_margin_top, source.expand_margin_right, source.expand_margin_bottom)
	var result := GdxFrame.new()
	result.region = region
	result.tint = source.modulate_color
	result.horizontal = int(source.axis_stretch_horizontal) as RenderingServer.NinePatchAxisMode
	result.vertical = int(source.axis_stretch_vertical) as RenderingServer.NinePatchAxisMode
	result.frame = art
	for side in 4: result.set_content_margin(side, source.get_margin(side))
	return result


static func compose(original: Theme, design: Theme) -> Theme:
	var result := original.duplicate() as Theme
	var count := 0
	for role in original.get_type_list():
		for state in original.get_stylebox_list(role):
			var box := original.get_stylebox(state, role)
			if not box is StyleBoxTexture: continue
			var converted := convert_frame(box)
			if converted == box: continue
			result.set_stylebox(state, role, converted)
			count += 1
	result.set_meta("gdx_frames", count)
	if design != null and design.has_meta("gdx_press"):
		result.set_meta("gdx_press", design.get_meta("gdx_press"))
	return result


static func texture(box: StyleBox) -> Texture2D:
	if box is StyleBoxTexture: return box.texture
	if (box is GdxFrame or box is StyleBoxLayered) and box.frame != null: return box.frame.texture
	return null


# Check the actual attached Theme. Pixel and scene comparisons are separate tests.
static func audit(original: Theme, active: Theme) -> Dictionary:
	var converted := 0
	var preserved: Array[String] = []
	var issues: Array[String] = []
	for role in original.get_type_list():
		for state in original.get_stylebox_list(role):
			var source := original.get_stylebox(state, role) as StyleBoxTexture
			if source == null: continue
			var key := "%s.%s" % [role, state]
			if not active.has_stylebox(state, role):
				issues.append(key + " missing")
				continue
			var box := active.get_stylebox(state, role)
			if box == source:
				preserved.append(key)
				continue
			if not box is GdxFrame or texture(box) != source.texture:
				issues.append(key + " frame or texture changed")
				continue
			converted += 1
			for side in 4:
				if not is_equal_approx(source.get_margin(side), box.get_margin(side)):
					issues.append(key + " content margin changed")
					break
	return {"converted": converted, "preserved": preserved, "issues": issues}
