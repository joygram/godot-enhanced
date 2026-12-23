#pragma once

#include "surface_frame.h"

#include "core/variant/typed_array.h"
#include "scene/resources/gradient.h"
#include "scene/resources/style_box.h"

// One paint: a color, or a gradient placed relative to the box.
class SurfaceFill : public Resource {
	GDCLASS(SurfaceFill, Resource);

public:
	enum Type {
		TYPE_COLOR,
		TYPE_LINEAR,
		TYPE_RADIAL,
	};

private:
	Type type = TYPE_COLOR;
	Color color = Color(1, 1, 1);
	Ref<Gradient> gradient;
	real_t angle = 180;
	Vector2 center = Vector2(0.5, 0.5);
	Vector2 radius = Vector2(0.5, 0.5);

	void _gradient_changed();

protected:
	static void _bind_methods();
	void _validate_property(PropertyInfo &p_property) const;

public:
	void set_type(Type p_type);
	Type get_type() const { return type; }
	void set_color(const Color &p_color);
	Color get_color() const { return color; }
	void set_gradient(const Ref<Gradient> &p_gradient);
	Ref<Gradient> get_gradient() const { return gradient; }
	void set_angle(real_t p_degrees);
	real_t get_angle() const { return angle; }
	void set_center(const Vector2 &p_center);
	Vector2 get_center() const { return center; }
	void set_radius(const Vector2 &p_radius);
	Vector2 get_radius() const { return radius; }
};

VARIANT_ENUM_CAST(SurfaceFill::Type);

class SurfaceShadow : public Resource {
	GDCLASS(SurfaceShadow, Resource);

	Color color = Color(0, 0, 0, 0.5);
	Vector2 offset;
	real_t blur = 8;
	real_t spread = 0;
	bool inset = false;

protected:
	static void _bind_methods();

public:
	void set_color(const Color &p_color);
	Color get_color() const { return color; }
	void set_offset(const Vector2 &p_offset);
	Vector2 get_offset() const { return offset; }
	void set_blur(real_t p_blur);
	real_t get_blur() const { return blur; }
	void set_spread(real_t p_spread);
	real_t get_spread() const { return spread; }
	void set_inset(bool p_inset);
	bool is_inset() const { return inset; }
};

// Several gradients, shadows, a gradient border and an ornate frame in one StyleBox. All but the frame and the
// pictures is geometry with vertex colors: the same in every renderer, sharp at any scale. Design: patches/gdx-ui.md.
class StyleBoxLayered : public StyleBox {
	GDCLASS(StyleBoxLayered, StyleBox);

	TypedArray<SurfaceFill> fills; // Last one is on top.
	TypedArray<SurfaceShadow> shadows; // Last one is on top.
	Ref<SurfaceFill> border;
	Ref<SurfaceFrame> frame;
	TypedArray<SurfacePicture> pictures; // Last one is on top.
	real_t border_width[4] = {};
	real_t corner_radius[4] = {};

	void _set_items(Array &r_items, const Array &p_new);

protected:
	static void _bind_methods();
	virtual float get_style_margin(Side p_side) const override { return border_width[p_side]; }

public:
	void set_fills(const TypedArray<SurfaceFill> &p_fills);
	TypedArray<SurfaceFill> get_fills() const { return fills; }
	void set_shadows(const TypedArray<SurfaceShadow> &p_shadows);
	TypedArray<SurfaceShadow> get_shadows() const { return shadows; }
	void set_border(const Ref<SurfaceFill> &p_border);
	Ref<SurfaceFill> get_border() const { return border; }
	void set_frame(const Ref<SurfaceFrame> &p_frame);
	Ref<SurfaceFrame> get_frame() const { return frame; }
	void set_pictures(const TypedArray<SurfacePicture> &p_pictures);
	TypedArray<SurfacePicture> get_pictures() const { return pictures; }
	void set_border_width(Side p_side, real_t p_width);
	real_t get_border_width(Side p_side) const;
	void set_corner_radius(Corner p_corner, real_t p_radius);
	real_t get_corner_radius(Corner p_corner) const;

	virtual Rect2 get_draw_rect(const Rect2 &p_rect) const override;
	virtual void draw(RID p_canvas_item, const Rect2 &p_rect) const override;
};
