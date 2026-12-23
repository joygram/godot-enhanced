#pragma once

#include "core/io/resource.h"
#include "scene/resources/texture.h"

// A picture that grows with the box. Only its bands grow, any number per axis, so its shape is free.
// Sides in a Vector4: left, top, right, bottom. Design: patches/gdx-ui.md.
class SurfaceFrame : public Resource {
	GDCLASS(SurfaceFrame, Resource);

	Ref<Texture2D> texture;
	PackedFloat32Array columns; // Start and end of each band in pixels of the texture.
	PackedFloat32Array rows;
	float density = 1;
	Vector4 outset;
	bool draw_center = false;
	bool tiled = false;

protected:
	static void _bind_methods();

public:
	void set_texture(const Ref<Texture2D> &p_texture);
	Ref<Texture2D> get_texture() const { return texture; }
	void set_columns(const PackedFloat32Array &p_columns);
	PackedFloat32Array get_columns() const { return columns; }
	void set_rows(const PackedFloat32Array &p_rows);
	PackedFloat32Array get_rows() const { return rows; }
	void set_density(float p_density);
	float get_density() const { return density; }
	void set_outset(const Vector4 &p_outset);
	Vector4 get_outset() const { return outset; }
	void set_draw_center(bool p_enable);
	bool is_draw_center_enabled() const { return draw_center; }
	void set_tiled(bool p_tiled);
	bool is_tiled() const { return tiled; }

	Rect2 get_frame_rect(const Rect2 &p_box) const;
	void draw(RID p_canvas_item, const Rect2 &p_box) const;
};

// A decoration of fixed size held at a place of the box, such as a gem in the middle of an edge. It never stretches.
class SurfacePicture : public Resource {
	GDCLASS(SurfacePicture, Resource);

	Ref<Texture2D> texture;
	Vector2 size;
	Vector2 anchor = Vector2(0.5, 0);
	Vector2 offset;
	Vector4 outset;

protected:
	static void _bind_methods();

public:
	void set_texture(const Ref<Texture2D> &p_texture);
	Ref<Texture2D> get_texture() const { return texture; }
	void set_size(const Vector2 &p_size);
	Vector2 get_size() const { return size; }
	void set_anchor(const Vector2 &p_anchor);
	Vector2 get_anchor() const { return anchor; }
	void set_offset(const Vector2 &p_offset);
	Vector2 get_offset() const { return offset; }
	void set_outset(const Vector4 &p_outset);
	Vector4 get_outset() const { return outset; }

	Rect2 get_picture_rect(const Rect2 &p_box) const;
	void draw(RID p_canvas_item, const Rect2 &p_box) const;
};
