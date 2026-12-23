#include "style_box_layered.h"

#include "core/object/callable_mp.h"
#include "core/object/class_db.h"
#include "servers/rendering/rendering_server.h"
#include "servers/text/text_server.h"

namespace {

constexpr int CORNER_STEPS = 8;
constexpr int SHADOW_STEPS = 12;
constexpr int RADIAL_SECTORS = 48;
constexpr real_t EDGE_STEP = 16; // Radial fills need points along straight edges.

struct Point {
	Vector2 pos;
	real_t alpha = 1; // Coverage: edge feather or shadow strength.
};

using Polygon = LocalVector<Point>;

struct Mesh {
	Vector<int> indices;
	Vector<Vector2> points;
	Vector<Color> colors;

	template <typename F>
	void add(const Polygon &p_polygon, F p_color) {
		if (p_polygon.size() < 3) {
			return;
		}
		const int first = points.size();
		for (const Point &point : p_polygon) {
			Color color = p_color(point.pos);
			color.a *= point.alpha;
			points.push_back(point.pos);
			colors.push_back(color);
		}
		for (uint32_t i = 2; i < p_polygon.size(); i++) {
			indices.push_back(first);
			indices.push_back(first + i - 1);
			indices.push_back(first + i);
		}
	}
};

// Keeps the part where dot(pos, normal) >= limit.
Polygon clip(const Polygon &p_polygon, const Vector2 &p_normal, real_t p_limit) {
	Polygon out;
	const uint32_t count = p_polygon.size();
	for (uint32_t i = 0; i < count; i++) {
		const Point &a = p_polygon[i];
		const Point &b = p_polygon[(i + 1) % count];
		const real_t da = a.pos.dot(p_normal) - p_limit;
		const real_t db = b.pos.dot(p_normal) - p_limit;
		if (da >= 0) {
			out.push_back(a);
		}
		if ((da > 0 && db < 0) || (da < 0 && db > 0)) {
			const real_t t = da / (da - db);
			out.push_back({ a.pos.lerp(b.pos, t), Math::lerp(a.alpha, b.alpha, t) });
		}
	}
	return out;
}

// Outlines run clockwise on screen, so the inside is on this side of every edge.
Vector2 edge_normal(const Vector2 &p_from, const Vector2 &p_to) {
	return (p_to - p_from).orthogonal() * -1;
}

Polygon clip_inside(const Polygon &p_polygon, const LocalVector<Vector2> &p_shape) {
	Polygon rest(p_polygon);
	for (uint32_t i = 0; i < p_shape.size() && rest.size() >= 3; i++) {
		const Vector2 &from = p_shape[i];
		const Vector2 normal = edge_normal(from, p_shape[(i + 1) % p_shape.size()]);
		if (!normal.is_zero_approx()) {
			rest = clip(rest, normal, from.dot(normal));
		}
	}
	return rest;
}

// The part of a convex polygon outside a convex shape, as convex pieces.
template <typename F>
void clip_outside(const Polygon &p_polygon, const LocalVector<Vector2> &p_shape, F p_emit) {
	Polygon rest(p_polygon);
	for (uint32_t i = 0; i < p_shape.size() && rest.size() >= 3; i++) {
		const Vector2 &from = p_shape[i];
		const Vector2 normal = edge_normal(from, p_shape[(i + 1) % p_shape.size()]);
		if (!normal.is_zero_approx()) {
			p_emit(clip(rest, -normal, -from.dot(normal)));
			rest = clip(rest, normal, from.dot(normal));
		}
	}
}

struct Radii {
	Vector2 corner[4];

	Radii grown(real_t p_amount) const {
		Radii out;
		for (int i = 0; i < 4; i++) {
			// A sharp corner stays sharp when the box grows.
			out.corner[i] = corner[i].is_zero_approx() ? Vector2() : (corner[i] + Vector2(p_amount, p_amount)).maxf(0);
		}
		return out;
	}
};

// Scales radii down together when they do not fit, as CSS does.
Radii fit_radii(Radii p_radii, const Size2 &p_size) {
	const Vector2 *c = p_radii.corner;
	real_t scale = 1;
	const real_t sums[4] = { c[0].x + c[1].x, c[3].x + c[2].x, c[0].y + c[3].y, c[1].y + c[2].y };
	for (int i = 0; i < 4; i++) {
		const real_t length = i < 2 ? p_size.x : p_size.y;
		if (sums[i] > length) {
			scale = MIN(scale, MAX(length, 0) / sums[i]);
		}
	}
	for (Vector2 &corner : p_radii.corner) {
		corner *= scale;
	}
	return p_radii;
}

// Same number of points for every rect, so two outlines can be joined into a ring.
LocalVector<Vector2> outline(const Rect2 &p_rect, const Radii &p_radii, const Vector2i &p_edge_parts = Vector2i(1, 1)) {
	const Rect2 rect(p_rect.position, p_rect.size.maxf(0));
	const Radii radii = fit_radii(p_radii, rect.size);
	const Vector2 centers[4] = {
		rect.position + radii.corner[0],
		Vector2(rect.get_end().x - radii.corner[1].x, rect.position.y + radii.corner[1].y),
		rect.get_end() - radii.corner[2],
		Vector2(rect.position.x + radii.corner[3].x, rect.get_end().y - radii.corner[3].y),
	};
	const auto on_corner = [&](int p_corner, int p_step) {
		const real_t angle = Math::PI + (p_corner + p_step / real_t(CORNER_STEPS)) * Math::PI * 0.5;
		return centers[p_corner] + Vector2(Math::cos(angle), Math::sin(angle)) * radii.corner[p_corner];
	};
	LocalVector<Vector2> out;
	for (int corner = 0; corner < 4; corner++) {
		for (int step = 0; step <= CORNER_STEPS; step++) {
			out.push_back(on_corner(corner, step));
		}
		const Vector2 from = out[out.size() - 1];
		const Vector2 to = on_corner((corner + 1) % 4, 0);
		const int parts = corner % 2 == 0 ? p_edge_parts.x : p_edge_parts.y;
		for (int i = 1; i < parts; i++) {
			out.push_back(from.lerp(to, i / real_t(parts)));
		}
	}
	return out;
}

template <typename F>
void each_ring_part(const LocalVector<Vector2> &p_outer, real_t p_outer_alpha, const LocalVector<Vector2> &p_inner, real_t p_inner_alpha, F p_emit) {
	const uint32_t count = p_outer.size();
	for (uint32_t i = 0; i < count; i++) {
		const uint32_t next = (i + 1) % count;
		if (p_outer[i].is_equal_approx(p_outer[next]) && p_inner[i].is_equal_approx(p_inner[next])) {
			continue;
		}
		Polygon part;
		part.push_back({ p_outer[i], p_outer_alpha });
		part.push_back({ p_outer[next], p_outer_alpha });
		part.push_back({ p_inner[next], p_inner_alpha });
		part.push_back({ p_inner[i], p_inner_alpha });
		p_emit(part);
	}
}

Polygon to_polygon(const LocalVector<Vector2> &p_outline, real_t p_alpha = 1) {
	Polygon out;
	for (const Vector2 &point : p_outline) {
		if (out.is_empty() || !out[out.size() - 1].pos.is_equal_approx(point)) {
			out.push_back({ point, p_alpha });
		}
	}
	return out;
}

class Paint {
	SurfaceFill::Type type = SurfaceFill::TYPE_COLOR;
	Color color;
	Ref<Gradient> gradient;
	LocalVector<real_t> stops;
	Vector2 axis; // Linear: position along the gradient = dot(pos, axis) - start.
	real_t start = 0;
	Vector2 center;
	Vector2 radius;

public:
	Paint(const Ref<SurfaceFill> &p_fill, const Rect2 &p_box) {
		type = p_fill->get_type();
		color = p_fill->get_color();
		gradient = p_fill->get_gradient();
		if (type != SurfaceFill::TYPE_COLOR && gradient.is_null()) {
			type = SurfaceFill::TYPE_COLOR;
		}
		if (type == SurfaceFill::TYPE_COLOR) {
			return;
		}
		if (type == SurfaceFill::TYPE_LINEAR) {
			// 0 degrees points up, 90 right. The first and last color touch the corners of the box.
			const real_t angle = Math::deg_to_rad(p_fill->get_angle());
			const Vector2 direction(Math::sin(angle), -Math::cos(angle));
			const real_t length = Math::abs(p_box.size.x * direction.x) + Math::abs(p_box.size.y * direction.y);
			axis = direction / MAX(length, CMP_EPSILON);
			start = p_box.get_center().dot(axis) - 0.5;
		} else {
			center = p_box.position + p_box.size * p_fill->get_center();
			radius = (p_box.size * p_fill->get_radius()).maxf(CMP_EPSILON);
		}
		for (int i = 0; i < gradient->get_point_count(); i++) {
			stops.push_back(gradient->get_offset(i));
		}
		stops.sort();
	}

	bool is_radial() const { return type == SurfaceFill::TYPE_RADIAL; }

	Color at(const Vector2 &p_pos) const {
		if (type == SurfaceFill::TYPE_COLOR) {
			return color;
		}
		const real_t offset = type == SurfaceFill::TYPE_LINEAR ? p_pos.dot(axis) - start : ((p_pos - center) / radius).length();
		return gradient->get_color_at_offset(offset) * color;
	}

	// Cuts the polygon where the gradient bends, so vertex colors between the cuts are exact.
	void draw(Mesh &r_mesh, const Polygon &p_polygon) const {
		const auto shade = [this](const Vector2 &p_pos) { return at(p_pos); };
		if (type != SurfaceFill::TYPE_LINEAR) {
			r_mesh.add(p_polygon, shade);
			return;
		}
		Polygon rest(p_polygon);
		for (real_t stop : stops) {
			// Two stops at one place are a hard line: the colors on each side come from inside the part.
			r_mesh.add(clip(rest, -axis, -(start + stop)), [this, stop](const Vector2 &p_pos) {
				return gradient->get_color_at_offset(MIN(p_pos.dot(axis) - start, stop - real_t(0.0001))) * color;
			});
			rest = clip(rest, axis, start + stop);
		}
		r_mesh.add(rest, shade);
	}

	// Radial: rings between the stops, cut to the shape.
	void draw_radial(Mesh &r_mesh, const LocalVector<Vector2> &p_shape) const {
		real_t farthest = 0;
		for (const Vector2 &point : p_shape) {
			farthest = MAX(farthest, ((point - center) / radius).length());
		}
		LocalVector<real_t> rings;
		rings.push_back(0);
		for (real_t stop : stops) {
			if (stop > 0 && stop < farthest) {
				rings.push_back(stop);
			}
		}
		rings.push_back(farthest * 1.01);
		const auto shade = [this](const Vector2 &p_pos) { return at(p_pos); };
		for (int sector = 0; sector < RADIAL_SECTORS; sector++) {
			const real_t a = Math::TAU * sector / RADIAL_SECTORS;
			const real_t b = Math::TAU * (sector + 1) / RADIAL_SECTORS;
			const Vector2 from = Vector2(Math::cos(a), Math::sin(a)) * radius;
			const Vector2 to = Vector2(Math::cos(b), Math::sin(b)) * radius;
			for (uint32_t i = 1; i < rings.size(); i++) {
				// The chord of the outermost ring must still cover the shape.
				const real_t outer = i == rings.size() - 1 ? rings[i] / Math::cos(Math::PI / RADIAL_SECTORS) : rings[i];
				Polygon part;
				part.push_back({ center + from * rings[i - 1], 1 });
				part.push_back({ center + from * outer, 1 });
				part.push_back({ center + to * outer, 1 });
				if (i > 1) {
					part.push_back({ center + to * rings[i - 1], 1 });
				}
				r_mesh.add(clip_inside(part, p_shape), shade);
			}
		}
	}
};

// Strength of a blurred edge. p_distance > 0 = outside the shape.
real_t blurred(real_t p_distance, real_t p_blur) {
	// The blur radius is two standard deviations, as in CSS.
	return p_blur <= 0 ? (p_distance <= 0 ? 1 : 0) : 0.5 * std::erfc(p_distance / (p_blur * Math::SQRT12));
}

struct ShadowRings {
	LocalVector<LocalVector<Vector2>> outlines; // From outside to inside.
	LocalVector<real_t> alphas;

	ShadowRings(const Rect2 &p_rect, const Radii &p_radii, real_t p_blur) {
		// Blurring rounds the corners.
		Radii radii;
		for (int i = 0; i < 4; i++) {
			radii.corner[i] = Vector2(Math::sqrt(p_radii.corner[i].x * p_radii.corner[i].x + p_blur * p_blur * real_t(0.5)),
					Math::sqrt(p_radii.corner[i].y * p_radii.corner[i].y + p_blur * p_blur * real_t(0.5)));
		}
		const real_t half = MAX(MIN(p_rect.size.x, p_rect.size.y) * real_t(0.5), 0);
		const int steps = p_blur > 0 ? SHADOW_STEPS : 0;
		// A box thinner than the blur never reaches full strength.
		const real_t peak = p_blur > 0 ? real_t(1 - 2 * blurred(half, p_blur)) : 1;
		for (int i = 0; i <= steps; i++) {
			const real_t distance = steps ? p_blur * (1 - 2 * i / real_t(steps)) : 0;
			const real_t grow = MAX(distance, -half);
			outlines.push_back(outline(p_rect.grow(grow), radii.grown(grow)));
			alphas.push_back((i == 0 && steps ? 0 : blurred(distance, p_blur)) * peak);
		}
	}
};

} // namespace

void SurfaceFill::_gradient_changed() {
	emit_changed();
}

void SurfaceFill::_validate_property(PropertyInfo &p_property) const {
	if ((p_property.name == "gradient" && type == TYPE_COLOR) || (p_property.name == "angle" && type != TYPE_LINEAR) ||
			((p_property.name == "center" || p_property.name == "radius") && type != TYPE_RADIAL)) {
		p_property.usage = PROPERTY_USAGE_NO_EDITOR;
	}
}

void SurfaceFill::set_type(Type p_type) {
	type = p_type;
	notify_property_list_changed();
	emit_changed();
}

void SurfaceFill::set_color(const Color &p_color) {
	color = p_color;
	emit_changed();
}

void SurfaceFill::set_gradient(const Ref<Gradient> &p_gradient) {
	const Callable changed = callable_mp(this, &SurfaceFill::_gradient_changed);
	if (gradient.is_valid()) {
		gradient->disconnect_changed(changed);
	}
	gradient = p_gradient;
	if (gradient.is_valid()) {
		gradient->connect_changed(changed);
	}
	emit_changed();
}

void SurfaceFill::set_angle(real_t p_degrees) {
	angle = p_degrees;
	emit_changed();
}

void SurfaceFill::set_center(const Vector2 &p_center) {
	center = p_center;
	emit_changed();
}

void SurfaceFill::set_radius(const Vector2 &p_radius) {
	radius = p_radius;
	emit_changed();
}

void SurfaceFill::_bind_methods() {
	ClassDB::bind_method(D_METHOD("set_type", "type"), &SurfaceFill::set_type);
	ClassDB::bind_method(D_METHOD("get_type"), &SurfaceFill::get_type);
	ClassDB::bind_method(D_METHOD("set_color", "color"), &SurfaceFill::set_color);
	ClassDB::bind_method(D_METHOD("get_color"), &SurfaceFill::get_color);
	ClassDB::bind_method(D_METHOD("set_gradient", "gradient"), &SurfaceFill::set_gradient);
	ClassDB::bind_method(D_METHOD("get_gradient"), &SurfaceFill::get_gradient);
	ClassDB::bind_method(D_METHOD("set_angle", "degrees"), &SurfaceFill::set_angle);
	ClassDB::bind_method(D_METHOD("get_angle"), &SurfaceFill::get_angle);
	ClassDB::bind_method(D_METHOD("set_center", "center"), &SurfaceFill::set_center);
	ClassDB::bind_method(D_METHOD("get_center"), &SurfaceFill::get_center);
	ClassDB::bind_method(D_METHOD("set_radius", "radius"), &SurfaceFill::set_radius);
	ClassDB::bind_method(D_METHOD("get_radius"), &SurfaceFill::get_radius);

	ADD_PROPERTY(PropertyInfo(Variant::INT, "type", PROPERTY_HINT_ENUM, "Color,Linear,Radial"), "set_type", "get_type");
	ADD_PROPERTY(PropertyInfo(Variant::COLOR, "color"), "set_color", "get_color");
	ADD_PROPERTY(PropertyInfo(Variant::OBJECT, "gradient", PROPERTY_HINT_RESOURCE_TYPE, "Gradient"), "set_gradient", "get_gradient");
	ADD_PROPERTY(PropertyInfo(Variant::FLOAT, "angle", PROPERTY_HINT_RANGE, "0,360,0.1,or_less,or_greater,suffix:\u00b0"), "set_angle", "get_angle");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR2, "center", PROPERTY_HINT_RANGE, "0,1,0.01,or_less,or_greater"), "set_center", "get_center");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR2, "radius", PROPERTY_HINT_RANGE, "0,1,0.01,or_greater"), "set_radius", "get_radius");

	BIND_ENUM_CONSTANT(TYPE_COLOR);
	BIND_ENUM_CONSTANT(TYPE_LINEAR);
	BIND_ENUM_CONSTANT(TYPE_RADIAL);
}

void SurfaceShadow::set_color(const Color &p_color) {
	color = p_color;
	emit_changed();
}

void SurfaceShadow::set_offset(const Vector2 &p_offset) {
	offset = p_offset;
	emit_changed();
}

void SurfaceShadow::set_blur(real_t p_blur) {
	blur = MAX(p_blur, 0);
	emit_changed();
}

void SurfaceShadow::set_spread(real_t p_spread) {
	spread = p_spread;
	emit_changed();
}

void SurfaceShadow::set_inset(bool p_inset) {
	inset = p_inset;
	emit_changed();
}

void SurfaceShadow::_bind_methods() {
	ClassDB::bind_method(D_METHOD("set_color", "color"), &SurfaceShadow::set_color);
	ClassDB::bind_method(D_METHOD("get_color"), &SurfaceShadow::get_color);
	ClassDB::bind_method(D_METHOD("set_offset", "offset"), &SurfaceShadow::set_offset);
	ClassDB::bind_method(D_METHOD("get_offset"), &SurfaceShadow::get_offset);
	ClassDB::bind_method(D_METHOD("set_blur", "blur"), &SurfaceShadow::set_blur);
	ClassDB::bind_method(D_METHOD("get_blur"), &SurfaceShadow::get_blur);
	ClassDB::bind_method(D_METHOD("set_spread", "spread"), &SurfaceShadow::set_spread);
	ClassDB::bind_method(D_METHOD("get_spread"), &SurfaceShadow::get_spread);
	ClassDB::bind_method(D_METHOD("set_inset", "inset"), &SurfaceShadow::set_inset);
	ClassDB::bind_method(D_METHOD("is_inset"), &SurfaceShadow::is_inset);

	ADD_PROPERTY(PropertyInfo(Variant::COLOR, "color"), "set_color", "get_color");
	ADD_PROPERTY(PropertyInfo(Variant::VECTOR2, "offset", PROPERTY_HINT_NONE, "suffix:px"), "set_offset", "get_offset");
	ADD_PROPERTY(PropertyInfo(Variant::FLOAT, "blur", PROPERTY_HINT_RANGE, "0,100,0.1,or_greater,suffix:px"), "set_blur", "get_blur");
	ADD_PROPERTY(PropertyInfo(Variant::FLOAT, "spread", PROPERTY_HINT_RANGE, "-50,50,0.1,or_less,or_greater,suffix:px"), "set_spread", "get_spread");
	ADD_PROPERTY(PropertyInfo(Variant::BOOL, "inset"), "set_inset", "is_inset");
}

// Items may repeat, so the change signal is counted.
void StyleBoxLayered::_set_items(Array &r_items, const Array &p_new) {
	const Callable changed = callable_mp((Resource *)this, &Resource::emit_changed);
	for (int i = 0; i < r_items.size(); i++) {
		const Ref<Resource> item = r_items[i];
		if (item.is_valid()) {
			item->disconnect_changed(changed);
		}
	}
	r_items.assign(p_new.duplicate());
	for (int i = 0; i < r_items.size(); i++) {
		const Ref<Resource> item = r_items[i];
		if (item.is_valid()) {
			item->connect_changed(changed, Object::CONNECT_REFERENCE_COUNTED);
		}
	}
	emit_changed();
}

void StyleBoxLayered::set_fills(const TypedArray<SurfaceFill> &p_fills) {
	_set_items(fills, p_fills);
}

void StyleBoxLayered::set_shadows(const TypedArray<SurfaceShadow> &p_shadows) {
	_set_items(shadows, p_shadows);
}

void StyleBoxLayered::set_border(const Ref<SurfaceFill> &p_border) {
	const Callable changed = callable_mp((Resource *)this, &Resource::emit_changed);
	if (border.is_valid()) {
		border->disconnect_changed(changed);
	}
	border = p_border;
	if (border.is_valid()) {
		border->connect_changed(changed, Object::CONNECT_REFERENCE_COUNTED);
	}
	emit_changed();
}

void StyleBoxLayered::set_frame(const Ref<SurfaceFrame> &p_frame) {
	const Callable changed = callable_mp((Resource *)this, &Resource::emit_changed);
	if (frame.is_valid()) {
		frame->disconnect_changed(changed);
	}
	frame = p_frame;
	if (frame.is_valid()) {
		frame->connect_changed(changed, Object::CONNECT_REFERENCE_COUNTED);
	}
	emit_changed();
}

void StyleBoxLayered::set_pictures(const TypedArray<SurfacePicture> &p_pictures) {
	_set_items(pictures, p_pictures);
}

void StyleBoxLayered::set_border_width(Side p_side, real_t p_width) {
	ERR_FAIL_INDEX((int)p_side, 4);
	border_width[p_side] = MAX(p_width, 0);
	emit_changed();
}

real_t StyleBoxLayered::get_border_width(Side p_side) const {
	ERR_FAIL_INDEX_V((int)p_side, 4, 0);
	return border_width[p_side];
}

void StyleBoxLayered::set_corner_radius(Corner p_corner, real_t p_radius) {
	ERR_FAIL_INDEX((int)p_corner, 4);
	corner_radius[p_corner] = MAX(p_radius, 0);
	emit_changed();
}

real_t StyleBoxLayered::get_corner_radius(Corner p_corner) const {
	ERR_FAIL_INDEX_V((int)p_corner, 4, 0);
	return corner_radius[p_corner];
}

Rect2 StyleBoxLayered::get_draw_rect(const Rect2 &p_rect) const {
	Rect2 out = p_rect;
	for (int i = 0; i < shadows.size(); i++) {
		const Ref<SurfaceShadow> shadow = shadows[i];
		if (shadow.is_valid() && !shadow->is_inset()) {
			const Rect2 area = p_rect.grow(shadow->get_spread() + shadow->get_blur());
			out = out.merge(Rect2(area.position + shadow->get_offset(), area.size));
		}
	}
	if (frame.is_valid()) {
		out = out.merge(frame->get_frame_rect(p_rect));
	}
	for (int i = 0; i < pictures.size(); i++) {
		const Ref<SurfacePicture> picture = pictures[i];
		if (picture.is_valid()) {
			out = out.merge(picture->get_picture_rect(p_rect));
		}
	}
	return out;
}

void StyleBoxLayered::draw(RID p_canvas_item, const Rect2 &p_rect) const {
	if (p_rect.size.x <= 0 || p_rect.size.y <= 0) {
		return;
	}
	Mesh mesh;

	Radii radii;
	bool rounded = false;
	for (int i = 0; i < 4; i++) {
		radii.corner[i] = Vector2(corner_radius[i], corner_radius[i]);
		rounded = rounded || corner_radius[i] > 0;
	}
	radii = fit_radii(radii, p_rect.size);

	const Rect2 inner_rect = p_rect.grow_individual(-border_width[SIDE_LEFT], -border_width[SIDE_TOP], -border_width[SIDE_RIGHT], -border_width[SIDE_BOTTOM]);
	Radii inner_radii;
	const Side sides[4][2] = { { SIDE_LEFT, SIDE_TOP }, { SIDE_RIGHT, SIDE_TOP }, { SIDE_RIGHT, SIDE_BOTTOM }, { SIDE_LEFT, SIDE_BOTTOM } };
	for (int i = 0; i < 4; i++) {
		inner_radii.corner[i] = (radii.corner[i] - Vector2(border_width[sides[i][0]], border_width[sides[i][1]])).maxf(0);
		if (inner_radii.corner[i].x <= 0 || inner_radii.corner[i].y <= 0) {
			inner_radii.corner[i] = Vector2();
		}
	}
	const bool has_border = border.is_valid() && inner_rect != p_rect;

	// Half a screen pixel on each side of a curved edge.
	real_t feather = 0;
	if (rounded) {
		const real_t oversampling = TextServer::get_current_drawn_item_oversampling();
		feather = 0.5 / (oversampling > 0 ? oversampling : 1);
	}

	const LocalVector<Vector2> box = outline(p_rect, radii);
	bool opaque = false;
	for (int i = 0; i < fills.size(); i++) {
		const Ref<SurfaceFill> fill = fills[i];
		opaque = opaque || (fill.is_valid() && fill->get_type() == SurfaceFill::TYPE_COLOR && fill->get_color().a >= 1);
	}

	for (int i = 0; i < shadows.size(); i++) {
		const Ref<SurfaceShadow> shadow = shadows[i];
		if (shadow.is_null() || shadow->is_inset() || shadow->get_color().a <= 0) {
			continue;
		}
		const Color color = shadow->get_color();
		const auto shade = [color](const Vector2 &) { return color; };
		// Seen through a translucent box, a shadow would darken it. An opaque box covers it anyway.
		const auto emit = [&](const Polygon &p_part) {
			if (opaque) {
				mesh.add(p_part, shade);
			} else {
				clip_outside(p_part, box, [&](const Polygon &p_piece) { mesh.add(p_piece, shade); });
			}
		};
		Rect2 area = p_rect.grow(shadow->get_spread());
		area.position += shadow->get_offset();
		if (area.size.x <= 0 || area.size.y <= 0) {
			continue;
		}
		const ShadowRings rings(area, radii.grown(shadow->get_spread()), shadow->get_blur());
		const uint32_t last = rings.outlines.size() - 1;
		for (uint32_t ring = 0; ring < last; ring++) {
			each_ring_part(rings.outlines[ring], rings.alphas[ring], rings.outlines[ring + 1], rings.alphas[ring + 1], emit);
		}
		emit(to_polygon(rings.outlines[last], rings.alphas[last]));
	}

	// Under a border the fill ends in the middle of it, so its color does not leak at the outer edge.
	Rect2 fill_rect = p_rect;
	Radii fill_radii = radii;
	if (has_border && border->get_type() == SurfaceFill::TYPE_COLOR && border->get_color().a >= 1) {
		fill_rect = Rect2((p_rect.position + inner_rect.position) * 0.5, (p_rect.size + inner_rect.size) * 0.5);
		for (int i = 0; i < 4; i++) {
			fill_radii.corner[i] = (radii.corner[i] + inner_radii.corner[i]) * 0.5;
		}
	}
	for (int i = 0; i < fills.size(); i++) {
		const Ref<SurfaceFill> fill = fills[i];
		if (fill.is_null()) {
			continue;
		}
		const Paint paint(fill, inner_rect);
		const Vector2i parts = paint.is_radial() ? Vector2i((fill_rect.size / EDGE_STEP).ceil().maxf(1)) : Vector2i(1, 1);
		const LocalVector<Vector2> solid = outline(fill_rect.grow(-feather), fill_radii.grown(-feather), parts);
		if (paint.is_radial()) {
			paint.draw_radial(mesh, solid);
		} else {
			paint.draw(mesh, to_polygon(solid));
		}
		if (feather > 0) {
			each_ring_part(outline(fill_rect.grow(feather), fill_radii.grown(feather), parts), 0, solid, 1,
					[&](const Polygon &p_part) { paint.draw(mesh, p_part); });
		}
	}

	const LocalVector<Vector2> inner_box = outline(inner_rect, inner_radii);
	for (int i = 0; i < shadows.size(); i++) {
		const Ref<SurfaceShadow> shadow = shadows[i];
		if (shadow.is_null() || !shadow->is_inset() || shadow->get_color().a <= 0) {
			continue;
		}
		const Color color = shadow->get_color();
		const auto emit = [&](const Polygon &p_part) {
			mesh.add(clip_inside(p_part, inner_box), [color](const Vector2 &) { return color; });
		};
		// The light comes through a hole of this shape. Around the hole the shadow is full.
		Rect2 hole = inner_rect.grow(-shadow->get_spread());
		hole.position += shadow->get_offset();
		hole.size = hole.size.maxf(0);
		const ShadowRings rings(hole, inner_radii.grown(-shadow->get_spread()), shadow->get_blur());
		const uint32_t last = rings.outlines.size() - 1;
		const real_t reach = shadow->get_blur() + Math::abs(shadow->get_spread()) + shadow->get_offset().length() + p_rect.size.length();
		each_ring_part(outline(hole.grow(reach), Radii()), 1, rings.outlines[0], 1, emit);
		for (uint32_t ring = 0; ring < last; ring++) {
			each_ring_part(rings.outlines[ring], 1 - rings.alphas[ring], rings.outlines[ring + 1], 1 - rings.alphas[ring + 1], emit);
		}
		if (rings.alphas[last] < 1 && shadow->get_blur() > 0) {
			emit(to_polygon(rings.outlines[last], 1 - rings.alphas[last]));
		}
	}

	if (has_border) {
		const Paint paint(border, p_rect);
		const Vector2i parts = paint.is_radial() ? Vector2i((p_rect.size / EDGE_STEP).ceil().maxf(1)) : Vector2i(1, 1);
		const auto emit = [&](const Polygon &p_part) { paint.draw(mesh, p_part); };
		const LocalVector<Vector2> outer_solid = outline(p_rect.grow(-feather), radii.grown(-feather), parts);
		const LocalVector<Vector2> inner_solid = outline(inner_rect.grow(feather), inner_radii.grown(feather), parts);
		each_ring_part(outer_solid, 1, inner_solid, 1, emit);
		if (feather > 0) {
			each_ring_part(outline(p_rect.grow(feather), radii.grown(feather), parts), 0, outer_solid, 1, emit);
			each_ring_part(inner_solid, 1, outline(inner_rect.grow(-feather), inner_radii.grown(-feather), parts), 0, emit);
		}
	}

	if (!mesh.indices.is_empty()) {
		RenderingServer::get_singleton()->canvas_item_add_triangle_array(p_canvas_item, mesh.indices, mesh.points, mesh.colors);
	}

	if (frame.is_valid()) {
		frame->draw(p_canvas_item, p_rect);
	}
	for (int i = 0; i < pictures.size(); i++) {
		const Ref<SurfacePicture> picture = pictures[i];
		if (picture.is_valid()) {
			picture->draw(p_canvas_item, p_rect);
		}
	}
}

void StyleBoxLayered::_bind_methods() {
	ClassDB::bind_method(D_METHOD("set_fills", "fills"), &StyleBoxLayered::set_fills);
	ClassDB::bind_method(D_METHOD("get_fills"), &StyleBoxLayered::get_fills);
	ClassDB::bind_method(D_METHOD("set_shadows", "shadows"), &StyleBoxLayered::set_shadows);
	ClassDB::bind_method(D_METHOD("get_shadows"), &StyleBoxLayered::get_shadows);
	ClassDB::bind_method(D_METHOD("set_border", "border"), &StyleBoxLayered::set_border);
	ClassDB::bind_method(D_METHOD("get_border"), &StyleBoxLayered::get_border);
	ClassDB::bind_method(D_METHOD("set_frame", "frame"), &StyleBoxLayered::set_frame);
	ClassDB::bind_method(D_METHOD("get_frame"), &StyleBoxLayered::get_frame);
	ClassDB::bind_method(D_METHOD("set_pictures", "pictures"), &StyleBoxLayered::set_pictures);
	ClassDB::bind_method(D_METHOD("get_pictures"), &StyleBoxLayered::get_pictures);
	ClassDB::bind_method(D_METHOD("set_border_width", "margin", "width"), &StyleBoxLayered::set_border_width);
	ClassDB::bind_method(D_METHOD("get_border_width", "margin"), &StyleBoxLayered::get_border_width);
	ClassDB::bind_method(D_METHOD("set_corner_radius", "corner", "radius"), &StyleBoxLayered::set_corner_radius);
	ClassDB::bind_method(D_METHOD("get_corner_radius", "corner"), &StyleBoxLayered::get_corner_radius);

	ADD_PROPERTY(PropertyInfo(Variant::ARRAY, "fills", PROPERTY_HINT_ARRAY_TYPE, MAKE_RESOURCE_TYPE_HINT("SurfaceFill")), "set_fills", "get_fills");
	ADD_PROPERTY(PropertyInfo(Variant::ARRAY, "shadows", PROPERTY_HINT_ARRAY_TYPE, MAKE_RESOURCE_TYPE_HINT("SurfaceShadow")), "set_shadows", "get_shadows");
	ADD_PROPERTY(PropertyInfo(Variant::OBJECT, "border", PROPERTY_HINT_RESOURCE_TYPE, "SurfaceFill"), "set_border", "get_border");
	ADD_PROPERTY(PropertyInfo(Variant::OBJECT, "frame", PROPERTY_HINT_RESOURCE_TYPE, "SurfaceFrame"), "set_frame", "get_frame");
	ADD_PROPERTY(PropertyInfo(Variant::ARRAY, "pictures", PROPERTY_HINT_ARRAY_TYPE, MAKE_RESOURCE_TYPE_HINT("SurfacePicture")), "set_pictures", "get_pictures");

	ADD_GROUP("Border Width", "border_width_");
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "border_width_left", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_border_width", "get_border_width", SIDE_LEFT);
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "border_width_top", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_border_width", "get_border_width", SIDE_TOP);
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "border_width_right", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_border_width", "get_border_width", SIDE_RIGHT);
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "border_width_bottom", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_border_width", "get_border_width", SIDE_BOTTOM);

	ADD_GROUP("Corner Radius", "corner_radius_");
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "corner_radius_top_left", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_corner_radius", "get_corner_radius", CORNER_TOP_LEFT);
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "corner_radius_top_right", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_corner_radius", "get_corner_radius", CORNER_TOP_RIGHT);
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "corner_radius_bottom_right", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_corner_radius", "get_corner_radius", CORNER_BOTTOM_RIGHT);
	ADD_PROPERTYI(PropertyInfo(Variant::FLOAT, "corner_radius_bottom_left", PROPERTY_HINT_RANGE, "0,64,0.1,or_greater,suffix:px"), "set_corner_radius", "get_corner_radius", CORNER_BOTTOM_LEFT);
}
