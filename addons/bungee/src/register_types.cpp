#include "register_types.h"

#include "bungee_engine_node.h"

#include <gdextension_interface.h>
#include <godot_cpp/core/defs.hpp>
#include <godot_cpp/godot.hpp>

using namespace godot;

void initialize_bungee_engine_module(ModuleInitializationLevel p_level) {
	if (p_level != MODULE_INITIALIZATION_LEVEL_SCENE) {
		return;
	}
	GDREGISTER_CLASS(BungeeEngineNode);
}

void uninitialize_bungee_engine_module(ModuleInitializationLevel p_level) {
}

extern "C" {
// The entry symbol is the one the addon's original Windows library used, and the one
// bungee.gdextension names for every platform.
GDExtensionBool GDE_EXPORT bungee_library_init(GDExtensionInterfaceGetProcAddress p_get_proc_address,
		GDExtensionClassLibraryPtr p_library, GDExtensionInitialization *r_initialization) {
	GDExtensionBinding::InitObject init_obj(p_get_proc_address, p_library, r_initialization);
	init_obj.register_initializer(initialize_bungee_engine_module);
	init_obj.register_terminator(uninitialize_bungee_engine_module);
	init_obj.set_minimum_library_initialization_level(MODULE_INITIALIZATION_LEVEL_SCENE);
	return init_obj.init();
}
}
