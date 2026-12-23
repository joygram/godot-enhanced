#include "surface_frame.h"

#include "core/object/class_db.h"
#include "core/templates/local_vector.h"
#include "scene/resources/atlas_texture.h"
#include "servers/rendering/rendering_server.h"

namespace {

Rect2 grow_sides(const Rect2 &p_rect, const Vector4 &p_sides) {
	return p_rect.grow_individual(p_sides.x, p_sides.y, p_sides.z, p_sides.w);
}

// Textured quads that share their corner points, so no gap opens between them at fractional scales.
struct TexturedMesh {
	Ref<Texture2D> texture;
	Vector<Vector2> points;
	Vector<Vector2> uvs;
	Vector<int> indices;
	Vector2 origin;
	Vector2 full;

	explicit TexturedMesh(const Ref<Texture2D> &p_texture) {
		texture = p_texture;
		full = p_texture->get_size();
		const Ref<AtlasTexture> atlas = p_texture;
		if (atlas.is_valid() && atlas->get_atlas().is_valid()) {
			origin = atlas->get_region().position;
			full = atlas->get_atlas()->get_size();
		}
	}

	void add(const Vector2 &p_from, const Vector2 &p_to, const Vector2 &p_source_from, const Vector2 &p_source_to) {
		if (p_to.x <= p_from.x || p_to.y <= p_from.y) {
			return;
		}
		const int first = points.size();
		const Vector2 from = (origin + p_source_from) / full;
		const Vector2 to = (origin + p_source_to) / full;
		points.append_array({ p_from, Vector2(p_to.x, p_from.y), p_to, Vector2(p_from.x, p_to.y) });
		uvs.append_array({ from, Vector2(to.x, from.y), to, Vector2(from.x, to.y) });
		indices.append_array({ first, first + 1, first + 2, first, first + 2, first + 3 });
	}

	void draw(RID p_canvas_item) const {
		if (!indices.is_empty()) {
			RenderingServer::get_singleton()->canvas_item_add_triangle_array(p_canvas_item, indices, points, { Color(1, 1, 1) }, uvs, Vector<int>(), Vector<float>(), texture->get_rid());
		}
	}
};

bool are_bands(const PackedFloat32Array &p_bands) {
	for (int i = 0; i < p_bands.size(); i++) {
		if (p_bands[i] < (i > 0 ? p_bands[i - 1] : 0)) {
			return false;
		}
	}
	return p_bands.size() % 2 == 0;
}

// One axis of the picture: parts of fixed size and bands in turn.
struct Axis {
	struct Piece {
		real_t from = 0;
		real_t to = 0;
		bool band = false;
	};
	struct Span {
		real_t start = 0;
		real_t end = 0;
		Piece source;
	};
	LocalVector<Piece> pieces;
	real_t fixed = 0;
	real_t loose = 0;
	bool whole = false; // No bands given: one copy, scaled.

	Axis(const PackedFloat32Array &p_bands, real_t p_source, real_t p_density) :
			whole(p_bands.is_empty()) {
		real_t at = 0;
		for (int i = 0; i + 1 < p_bands.size(); i += 2) {
			add(at, MIN(p_bands[i], p_source), false, p_density);
			add(MIN(p_bands[i], p_source), MIN(p_bands[i + 1], p_source), true, p_density);
			at = MIN(p_bands[i + 1], p_source);
		}
		add(at, p_source, whole, p_density);
	}

	void add(real_t p_from, real_t p_to, bool p_band, real_t p_density) {
		if (p_to > p_from) {
			pieces.push_back({ p_from, p_to, p_band });
			(p_band ? loose : fixed) += (p_to - p_from) / p_density;
		}
	}

	LocalVector<Span> lay(real_t p_start, real_t p_length, real_t p_density, real_t p_fit, bool p_tiled) const {
		LocalVector<Span> spans;
		const real_t rest = MAX(p_length - fixed * p_fit, 0);
		real_t at = p_start;
		for (uint32_t i = 0; i < pieces.size(); i++) {
			const Piece &piece = pieces[i];
			const real_t size = (piece.to - piece.from) / p_density;
			const real_t end = i + 1 == pieces.size() ? p_start + p_length : at + (piece.band ? rest * size / loose : size * p_fit);
			// Whole copies only, so a pattern meets its neighbors at the same place at every size.
			const int copies = piece.band && p_tiled && !whole ? CLAMP(int(Math::round((end - at) / size)), 1, 256) : 1;
			Piece source = piece;
			if (piece.band && p_tiled && !whole && end - at < size) {
				// Less room than one copy: show its beginning. Squeezed, a pattern turns into stripes.
				source.to = source.from + (end - at) * p_density;
			}
			for (int copy = 0; copy < copies; copy++) {
				spans.push_back({ at + (end - at) * copy / copies, copy + 1 == copies ? end : at + (end - at) * (copy + 1) / copies, source });
			}
			at = end;
		}
		return spans;
	}
};

} // namespace

void SurfaceFrame::set_texture(const Ref<Texture2D> &p_texture) {
	texture = p_texture;
	emit_changed();
}

void SurfaceFrame::set_columns(const PackedFloat32Array &p_columns) {
	ERR_FAIL_COND_MSG(!are_bands(p_columns), "Bands are pairs of start and end in rising order.");
	columns = p_columns;
	emit_changed();
}

void SurfaceFrame::set_rows(const PackedFloat32Array &p_rows) {
	ERR_FAIL_COND_MSG(!are_bands(p_rows), "Bands are pairs of start and end in rising order.");
	rows = p_rows;
	emit_changed();
}

void SurfaceFrame::set_density(float p_density) {
	ERR_FAIL_COND_MSG(p_density <= 0, "The density must be greater than 0.");
	density = p_density;
	emit_changed();
}

void SurfaceFrame::set_outset(const Vector4 &p_outset) {
	outset = p_outset;
	emit_changed();
}

void SurfaceFrame::set_draw_center(bool p_enable) {
	draw_center = p_enable;
	emit_changed();
}

void SurfaceFrame::set_tiled(bool p_tiled) {
	tiled = p_tiled;
	emit_changed();
}

Rect2 SurfaceFrame::get_frame_rect(const Rect2 &p_box) const {
	return grow_sides(p_box, outset);
}

void SurfaceFrame::draw(RID p_canvas_item, const Rect2 &p_box) const {
	const Rect2 rect = get_frame_rect(p_box);
	if (texture.is_null() || rect.size.x <= 0 || rect.size.y <= 0) {
		return;
	}
	const Vector2 source = texture->get_size();
	const Axis across(columns, source.x, density);
	const Axis down(rows, source.y, density);
	// A box smaller than its fixed parts shrinks them all alike instead of letting them overlap.
	real_t fit = 1;
	if (across.fixed > 0) {
		fit = MIN(fit, rect.size.x / across.fixed);
	}
	if (down.fixed > 0) {
		fit = MIN(fit, rect.size.y / down.fixed);
	}
	const LocalVector<Axis::Span> x = across.lay(rect.position.x, rect.size.x, density, fit, tiled);
	const LocalVector<Axis::Span> y = down.lay(rect.position.y, rect.size.y, density, fit, tiled);

	TexturedMesh mesh(texture);
	for (const Axis::Span &row : y) {
		for (const Axis::Span &column : x) {
			if (row.source.band && column.source.band && !draw_center) {
				continue;
			}
			mesh.add(Vector2(column.start, row.start), Vector2(column.end, row.end), Vector2(column.source.from, row.source.from), Vector2(column.source.to, row.source.to));
		}
	}
	mesh.draw(p_canvas_item);
}

void SurfaceFrame::_bind_methods() {
	ClassDB::bind_method(D_METHOD("set_texture", "texture"), &SurfaceFrame::set_texture);
	ClassDB::bind_method(D_METHOD("get_texture"), &SurfaceFrame::get_texture);
	ClassDB::bind_method(D_METHOD("set_columns", "columns"), &SurfaceFrame::set_columns);
	ClassDB::bind_method(D_METHOD("get_columns"), &SurfaceFrame::get_columns);
	ClassDB::bind_method(D_METHOD("set_rows", "rows"), &SurfaceFrame::set_rows);
	ClassDB::bind_method(D_METHOD("get_rows"), &SurfaceFrame::get_rows);
	ClassDB::bind_method(D_METHOD("set_density", "density"), &SurfaceFrame::set_density);
	ClassDB::bind_method(D_METHOD("get_density"), &SurfaceFrame::get_density);
	ClassDB::bind_method(D_METHOD("set_outset", "outset"), &SurfaceFrame::set_outset);
	ClassDB::bind_method(D_METHOD("get_outset"), &SurfaceFrame::get_outset);
	ClassDB::bind_method(D_METHOD("set_draw_center", "enable"), &SurfaceFrame::set_draw_center);
	ClassDB::bind_method(D_METHOD("is_draw_center_enabled"), &SurfaceFrame::is_draw_center_enabled);
	ClassDB::bind_method(D_METHOD("set_tiled", "tiled"), &SurfaceFrame::set_tiled);
	ClassDB::bind_method(D_METHOD("is_tiled"), &SurfaceFrame::is_tiled);

	ADD_PROPERTY(PropertyInfo(Variant::OBJECT, "texture", PROPERTY_HINT_RESOURCE_TYPE, "Texture2D"), "set_texture", "get_texture");
	ADD_PROPERTY(PropertyInfo(Variant::PACKED_FLOAT32_ARRAY, "columns"), "set_columns", "get_columns");
	ADD_PROPERTY(PropertyInfo(Variant::PACKED_FLOAT32_ARRAY, "rows"), "set_rows", "get_rows");
	ADD_PROPERTY(PropertyInfo(Variant::FLOAT, "density", PROPERTY_HINT_RANGE, "0.01,8,0.01,or_greater"), "set_density", "get_density");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR4, "outset", PROPERTY_HINT_NONE, "suffix:px"), "set_outset", "get_outset");
	ADD_PROPERTY(PropertyInfo(Variant::BOOL, "draw_center"), "set_draw_center", "is_draw_center_enabled");
	ADD_PROPERTY(PropertyInfo(Variant::BOOL, "tiled"), "set_tiled", "is_tiled");
}

void SurfacePicture::set_texture(const Ref<Texture2D> &p_texture) {
	texture = p_texture;
	emit_changed();
}

void SurfacePicture::set_size(const Vector2 &p_size) {
	size = p_size;
	emit_changed();
}

void SurfacePicture::set_anchor(const Vector2 &p_anchor) {
	anchor = p_anchor;
	emit_changed();
}

void SurfacePicture::set_offset(const Vector2 &p_offset) {
	offset = p_offset;
	emit_changed();
}

void SurfacePicture::set_outset(const Vector4 &p_outset) {
	outset = p_outset;
	emit_changed();
}

Rect2 SurfacePicture::get_picture_rect(const Rect2 &p_box) const {
	const Rect2 area = grow_sides(p_box, outset);
	return Rect2(area.position + (area.size - size) * anchor + offset, size);
}

void SurfacePicture::draw(RID p_canvas_item, const Rect2 &p_box) const {
	if (texture.is_null()) {
		return;
	}
	const Rect2 rect = get_picture_rect(p_box);
	TexturedMesh mesh(texture);
	mesh.add(rect.position, rect.get_end(), Vector2(), texture->get_size());
	mesh.draw(p_canvas_item);
}

void SurfacePicture::_bind_methods() {
	ClassDB::bind_method(D_METHOD("set_texture", "texture"), &SurfacePicture::set_texture);
	ClassDB::bind_method(D_METHOD("get_texture"), &SurfacePicture::get_texture);
	ClassDB::bind_method(D_METHOD("set_size", "size"), &SurfacePicture::set_size);
	ClassDB::bind_method(D_METHOD("get_size"), &SurfacePicture::get_size);
	ClassDB::bind_method(D_METHOD("set_anchor", "anchor"), &SurfacePicture::set_anchor);
	ClassDB::bind_method(D_METHOD("get_anchor"), &SurfacePicture::get_anchor);
	ClassDB::bind_method(D_METHOD("set_offset", "offset"), &SurfacePicture::set_offset);
	ClassDB::bind_method(D_METHOD("get_offset"), &SurfacePicture::get_offset);
	ClassDB::bind_method(D_METHOD("set_outset", "outset"), &SurfacePicture::set_outset);
	ClassDB::bind_method(D_METHOD("get_outset"), &SurfacePicture::get_outset);

	ADD_PROPERTY(PropertyInfo(Variant::OBJECT, "texture", PROPERTY_HINT_RESOURCE_TYPE, "Texture2D"), "set_texture", "get_texture");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR2, "size", PROPERTY_HINT_NONE, "suffix:px"), "set_size", "get_size");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR2, "anchor", PROPERTY_HINT_RANGE, "0,1,0.01,or_less,or_greater"), "set_anchor", "get_anchor");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR2, "offset", PROPERTY_HINT_NONE, "suffix:px"), "set_offset", "get_offset");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR4, "outset", PROPERTY_HINT_NONE, "suffix:px"), "set_outset", "get_outset");
}
