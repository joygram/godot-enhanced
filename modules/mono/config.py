def can_build(env, platform):
    return True


def get_opts(platform):
    if platform != "web":
        return []
    return [
        ("dotnet_web_runtime", "Web .NET runtime (mono, coreclr or experimental coreclr12)", "mono"),
        (
            "mono_wasm_aot_dir",
            "Web only: the wasm/for-publish folder of a game's AOT publish (RunAOTCompilation=true). "
            + "Its AOT objects and generated tables are linked into the template, which then only suits that build.",
            "",
        ),
        (
            "mono_wasm_native_packages",
            "Web only: comma-separated NuGet packages with native browser-wasm libraries (e.g. "
            + "SQLitePCLRaw.bundle_e_sqlite3@2.1.11, or Id/Version). Their native code and P/Invoke entries are linked into the template.",
            "",
        ),
    ]


def configure(env):
    # Check if the platform has marked mono as supported.
    supported = env.get("supported", [])
    if "mono" not in supported:
        import sys

        print("The 'mono' module does not currently support building for this platform. Aborting.")
        sys.exit(255)

    runtime = env.get("dotnet_web_runtime", "mono")
    if runtime not in ("mono", "coreclr", "coreclr12"):
        raise ValueError("dotnet_web_runtime must be mono, coreclr or coreclr12")
    if runtime == "coreclr" and (env["threads"] or env["dlink_enabled"] or env.get("mono_wasm_aot_dir") or env.get("mono_wasm_native_packages")):
        raise ValueError("CoreCLR web requires threads=no, dlink_enabled=no and no Mono AOT or native packages")
    if runtime == "coreclr12" and (not env["threads"] or env["dlink_enabled"] or env.get("mono_wasm_aot_dir") or env.get("mono_wasm_native_packages")):
        raise ValueError("Experimental CoreCLR 12 requires threads=yes, dlink_enabled=no and no Mono AOT or native packages")
    env.add_module_version_string(runtime)


def get_doc_classes():
    return [
        "CSharpScript",
        "GodotSharp",
    ]


def get_doc_path():
    return "doc_classes"


def is_enabled():
    # The module is disabled by default. Use module_mono_enabled=yes to enable it.
    return False
