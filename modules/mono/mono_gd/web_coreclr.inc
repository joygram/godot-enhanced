// CoreCLR browser host. Assembly bytes must stay pinned for the lifetime of the runtime.
extern "C" {
void *BrowserHost_CreateHostContract();
int coreclr_initialize(const char *, const char *, int, const char **, const char **, void **, unsigned *);
void LookupUnmanagedCallersOnlyMethodByName(const char *, const char *, void **);
#ifdef GD_WEB_CORECLR_MT12
void BrowserHost_RegisterAssembly(const char *, void *, unsigned);
int ExecuteInterpretedMethodFromUnmanaged(void *, int8_t *, size_t, int8_t *, uintptr_t);
#else
void ExecuteInterpretedMethodFromUnmanaged(void *, int8_t *, size_t, int8_t *, uintptr_t);
#endif

// The .NET 11 pack is built with Emscripten 6.0.2. Emscripten 7 renamed this ABI entry.
#if __EMSCRIPTEN_major__ >= 7 && !defined(GD_WEB_CORECLR_MT12)
int __gxx_wasm_personality_v0(void *);
int _Unwind_CallPersonality(void *p_exception) {
	return __gxx_wasm_personality_v0(p_exception);
}
#endif

bool BrowserHost_ExternalAssemblyProbe(const char *p_path, void **r_data, int64_t *r_size) {
	const String name = String::utf8(p_path).trim_prefix("/");
	if (!name.ends_with(".dll") || name.contains("..") || name.is_absolute_path()) {
		return false;
	}
	// Both eager registration and later runtime probes may request the same image.
	// Keep each buffer alive at a stable address, even when the map grows.
	static Mutex images_mutex;
	static HashMap<String, Vector<uint8_t>> images;
	{
		MutexLock lock(images_mutex);
		if (const Vector<uint8_t> *cached = images.getptr(name)) {
			*r_data = const_cast<uint8_t *>(cached->ptr());
			*r_size = cached->size();
			return true;
		}
	}
	const String path = GodotSharpDirs::get_api_assemblies_dir().path_join(name);
	if (!FileAccess::exists(path)) {
		return false;
	}
	Vector<uint8_t> data = FileAccess::get_file_as_bytes(path);
	if (data.is_empty()) {
		return false;
	}
	MutexLock lock(images_mutex);
	const Vector<uint8_t> *image = images.getptr(name);
	if (!image) {
		image = &images.insert(name, data)->value;
	}
	*r_data = const_cast<uint8_t *>(image->ptr());
	*r_size = image->size();
	return true;
}
}

static void *web_initialize_method = nullptr;

// Match the SDK-generated reverse call helper ABI. The game assembly name is only known at startup.
static bool web_initialize_game(void *p_handle, GDMonoCache::ManagedCallbacks *r_callbacks, const void **p_native, int32_t p_size) {
	int64_t args[] = { (intptr_t)p_handle, (intptr_t)r_callbacks, (intptr_t)p_native, p_size };
	uint32_t result = 0;
	ExecuteInterpretedMethodFromUnmanaged(web_initialize_method, (int8_t *)args, sizeof(args), (int8_t *)&result, (uintptr_t)&web_initialize_game);
	return result != 0;
}

static godot_plugins_initialize_fn initialize_web_coreclr(bool &r_initialized) {
	const String assembly = Path::get_csharp_project_name();
	const PackedStringArray files = DirAccess::get_files_at(GodotSharpDirs::get_api_assemblies_dir());
	PackedStringArray assemblies;
	for (const String &file : files) {
		if (file.ends_with(".dll")) {
#ifdef GD_WEB_CORECLR_MT12
			void *bytes = nullptr;
			int64_t size = 0;
			const CharString name = file.utf8();
			ERR_FAIL_COND_V(!BrowserHost_ExternalAssemblyProbe(name.get_data(), &bytes, &size), nullptr);
			BrowserHost_RegisterAssembly(name.get_data(), bytes, size);
#endif
			assemblies.push_back(file);
		}
	}
	ERR_FAIL_COND_V_MSG(assemblies.is_empty(), nullptr, "No CoreCLR assemblies in the game pack.");
	const CharString trusted = ("/" + String(":/").join(assemblies)).utf8();
	const CharString entry = assembly.utf8();
	const CharString contract = String::num_uint64((uintptr_t)BrowserHost_CreateHostContract(), 16).utf8();
	const CharString address = ("0x" + String::utf8(contract.get_data())).utf8();
	const char *keys[] = { "NATIVE_DLL_SEARCH_DIRECTORIES", "HOST_RUNTIME_CONTRACT", "TRUSTED_PLATFORM_ASSEMBLIES", "APP_PATHS", "APP_CONTEXT_BASE_DIRECTORY", "RUNTIME_IDENTIFIER", "System.Globalization.Invariant", "ENTRY_ASSEMBLY_NAME" };
	const char *values[] = { "/", address.get_data(), trusted.get_data(), "/", "/", "browser-wasm", "true", entry.get_data() };
	void *handle = nullptr;
	unsigned domain = 0;
	const int rc = coreclr_initialize("/managed", "corehost", 8, keys, values, &handle, &domain);
	ERR_FAIL_COND_V_MSG(rc != 0, nullptr, vformat("CoreCLR browser initialization failed: 0x%08x", rc));
	r_initialized = true;
	LookupUnmanagedCallersOnlyMethodByName(("GodotPlugins.Game.Main, " + assembly).utf8().get_data(), "InitializeFromGameProject", &web_initialize_method);
	ERR_FAIL_NULL_V(web_initialize_method, nullptr);
	print_verbose(".NET: CoreCLR browser initialized");
	return web_initialize_game;
}
