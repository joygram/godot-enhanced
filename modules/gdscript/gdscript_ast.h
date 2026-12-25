/**************************************************************************/
/*  gdscript_ast.h                                                        */
/**************************************************************************/
/* godot-enhanced: typed GDScript syntax tree as JSON (patches/gdscript-ast.md) */
/**************************************************************************/

#pragma once

#ifdef TOOLS_ENABLED

#include "core/object/ref_counted.h"

// Editor builds only. Input for tools that translate or inspect GDScript with the types the analyzer resolved.
class GDScriptAst : public RefCounted {
	GDCLASS(GDScriptAst, RefCounted);

protected:
	static void _bind_methods();

public:
	// Empty string and an error message when the script does not analyze.
	static String dump(const String &p_path);
};

#endif // TOOLS_ENABLED
