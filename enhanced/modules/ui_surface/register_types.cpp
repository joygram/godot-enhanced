#include "register_types.h"

#include "style_box_layered.h"

#include "core/object/class_db.h"

void initialize_ui_surface_module(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_CLASS(SurfaceFill);
		GDREGISTER_CLASS(SurfaceShadow);
		GDREGISTER_CLASS(SurfaceFrame);
		GDREGISTER_CLASS(SurfacePicture);
		GDREGISTER_CLASS(StyleBoxLayered);
	}
}

void uninitialize_ui_surface_module(ModuleInitializationLevel p_level) {
}
