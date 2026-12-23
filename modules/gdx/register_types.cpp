#include "register_types.h"

#include "gdx.h"

#include "core/object/class_db.h"

void initialize_gdx_module(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		GDREGISTER_ABSTRACT_CLASS(Gdx);
		Gdx::start_if_requested();
	}
}

void uninitialize_gdx_module(ModuleInitializationLevel p_level) {
	if (p_level == MODULE_INITIALIZATION_LEVEL_SCENE) {
		Gdx::stop();
	}
}
