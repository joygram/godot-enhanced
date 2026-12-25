import glob
import os
import os.path
import re
import shutil


def is_desktop(platform):
    return platform in ["windows", "macos", "linuxbsd"]


def is_unix_like(platform):
    return platform in ["macos", "linuxbsd", "android", "ios"]


def module_supports_tools_on(platform):
    return is_desktop(platform)


def check_web_managed_callbacks(module_dir, get_runtime_pack_project_path):
    """
    GodotSharp callbacks missing from GetRuntimePack/ManagedCallbacks.cs get no wasm entry function: the template
    builds, then every C# game stops at startup ("Managed callback for '...' is null"). Fail the build instead.
    """
    with open(
        os.path.join(module_dir, "glue", "GodotSharp", "GodotSharp", "Core", "Bridge", "ManagedCallbacks.cs"),
        encoding="utf-8",
    ) as f:
        expected = set(re.findall(r"=\s*&(\w+)\.(\w+)\s*,", f.read()))
    with open(os.path.join(get_runtime_pack_project_path, "ManagedCallbacks.cs"), encoding="utf-8") as f:
        source = f.read()
    declared = set()
    for part in re.split(r"\bclass\s+", source)[1:]:
        class_name = re.match(r"\w+", part).group()
        declared |= {(class_name, m) for m in re.findall(r"\[UnmanagedCallersOnly\]\s+internal static [^(]*?(\w+)\(", part)}
    missing = sorted(".".join(m) for m in expected - declared)
    if not expected or missing:
        raise RuntimeError(
            "Web: add these GodotSharp callbacks to modules/mono/runtime/GetRuntimePack/ManagedCallbacks.cs: "
            + (", ".join(missing) or "(could not read the GodotSharp list)")
        )


def check_web_struct_returns(module_dir):
    """
    WebAssembly returns a struct with one scalar field by value and any other struct through memory. When C# and C++
    disagree on the shape, the first call stops the whole game with "function signature mismatch".
    """
    core = os.path.join(module_dir, "glue", "GodotSharp", "GodotSharp", "Core")
    with open(os.path.join(core, "NativeInterop", "InteropStructs.cs"), encoding="utf-8") as f:
        managed = f.read()
    with open(os.path.join(core, "Rid.cs"), encoding="utf-8") as f:
        managed += f.read().replace("struct Rid ", "struct godot_rid ")
    with open(os.path.join(module_dir, "interop_types.h"), encoding="utf-8") as f:
        native = {name: "[" not in body for body, name in re.findall(r"struct[^{;]*\{([^}]*)\}\s*(godot_\w+);", f.read())}
    wrong = []
    for part in re.split(r"^    public (?:readonly )?(?:ref )?(?:partial )?struct ", managed, flags=re.M)[1:]:
        name = re.match(r"\w+", part).group()
        if name not in native:
            continue
        # Fields of the struct itself, not of nested types.
        fields = re.findall(r"^        (?:\[FieldOffset\(\d+\)\] )?(?:private|internal|public) (?:readonly )?(?:unsafe )?[\w*]+ \w+;", part, flags=re.M)
        if (len(fields) == 1) != native[name]:
            wrong.append(name)
    if not native or wrong:
        raise RuntimeError(
            "Web: interop_types.h and InteropStructs.cs must agree on which structs have a single field: "
            + (", ".join(wrong) or "(could not read interop_types.h)")
        )


def configure(env, env_mono):
    if env.editor_build:
        if not module_supports_tools_on(env["platform"]):
            raise RuntimeError("This module does not currently support building for this platform for editor builds.")
        env_mono.Append(CPPDEFINES=["GD_MONO_HOT_RELOAD"])

    if env["platform"] == "web":
        rid = get_rid(env["platform"], env["arch"])

        this_script_dir = os.path.dirname(os.path.realpath(__file__))
        module_dir = os.path.abspath(os.path.join(this_script_dir, os.pardir))
        get_runtime_pack_project_path = os.path.join(module_dir, "runtime", "GetRuntimePack")

        check_web_managed_callbacks(module_dir, get_runtime_pack_project_path)
        check_web_struct_returns(module_dir)

        # Crash stacks need function names: debug templates carry them, release templates get a separate name table.
        env.Append(LINKFLAGS=["--profiling-funcs" if env.debug_features else "--emit-symbol-map"])

        mono_runtime_copy_path = os.path.join(get_runtime_pack_project_path, "bin", "mono_runtime")
        try:
            shutil.rmtree(mono_runtime_copy_path)
        except FileNotFoundError:
            # It's fine if this directory doesn't exist.
            pass

        # GetRuntimePack imports SdkPackageVersions.props, normally written by build_assemblies.py.
        # A fresh clone that builds only a web template doesn't have it yet.
        if not os.path.isfile(os.path.join(module_dir, "SdkPackageVersions.props")):
            import sys
            sys.path.insert(0, this_script_dir)
            from build_assemblies import generate_sdk_package_versions
            generate_sdk_package_versions()

        if env["dotnet_web_runtime"] == "coreclr12":
            from build_scripts import coreclr_mt

            coreclr_mt.configure(env, env_mono, module_dir, get_runtime_pack_project_path)
            return

        if env["dotnet_web_runtime"] == "coreclr":
            configure_web_coreclr(env, env_mono, module_dir, get_runtime_pack_project_path)
            return

        # NuGet packages with native browser-wasm code (mono_wasm_native_packages="Id@Version,...").
        native_packages_props = os.path.join(get_runtime_pack_project_path, "NativePackages.props")
        native_packages = [p.strip() for p in env.get("mono_wasm_native_packages", "").split(",") if p.strip()]
        native_references_path = os.path.join(get_runtime_pack_project_path, "bin", rid, "native-references.txt")
        if os.path.isfile(native_references_path):
            os.remove(native_references_path)
        if native_packages:
            with open(native_packages_props, "w", encoding="utf-8", newline="\n") as f:
                f.write("<Project>\n  <ItemGroup>\n")
                for package in native_packages:
                    package_id, _, version = package.replace("/", "@").partition("@")
                    f.write(f'    <PackageReference Include="{package_id}" Version="{version}" />\n')
                f.write("  </ItemGroup>\n</Project>\n")
        elif os.path.isfile(native_packages_props):
            os.remove(native_packages_props)

        # The generated tables list the callbacks of one runtime pack flavor. An incremental publish keeps those of
        # the other flavor, and then .NET timers stop a single-threaded game ("timerHandler" is null). The published
        # assemblies have to go too: the generator reads them, and publish does not replace a file with an older one.
        intermediate_dir = os.path.join(get_runtime_pack_project_path, "obj", "Release")
        published_dir = os.path.join(get_runtime_pack_project_path, "bin", "Release")
        flavor = "threads" if env["threads"] else "nothreads"
        flavor_path = os.path.join(published_dir, "flavor.txt")
        published_flavor = ""
        if os.path.isfile(flavor_path):
            with open(flavor_path, encoding="utf-8") as f:
                published_flavor = f.read()
        if published_flavor != flavor:
            shutil.rmtree(intermediate_dir, ignore_errors=True)
            shutil.rmtree(published_dir, ignore_errors=True)
            os.makedirs(published_dir)
            with open(flavor_path, "w", encoding="utf-8") as f:
                f.write(flavor)

        import subprocess
        exit_code = subprocess.call(
            [
                "dotnet", "publish",
                get_runtime_pack_project_path,
                "-r", "browser-wasm",
                "--self-contained",
                "-c", "Release",
                # Threaded or single-threaded runtime pack, matching the template (threads=yes/no).
                "-p:GodotWebThreads=" + ("true" if env["threads"] else "false"),
            ]
        )
        if exit_code != 0:
            raise RuntimeError("Couldn't retrieve Mono runtime pack for '" + rid + "'.")

        with open(os.path.join(get_runtime_pack_project_path, "bin", rid, "runtime-pack-dir.txt")) as f:
            mono_runtime_path = os.path.join(f.readline().strip(), "runtimes", rid, "native")
            shutil.copytree(mono_runtime_path, mono_runtime_copy_path)
            mono_runtime_path = mono_runtime_copy_path

        # Exception flags (exnref, matching the .NET 11 runtime pack) are set in platform/web/detect.py so
        # that every environment gets them; appending here would miss env_modules/env_mono (already cloned).

        env_mono.Prepend(CPPPATH=os.path.join(mono_runtime_path, "include", "mono-2.0"))

        env_mono.Append(LIBPATH=[mono_runtime_path])

        # Mono libraries.
        add_mono_library(env, "libmonosgen-2.0.a", mono_runtime_path)
        add_mono_library(env, "libmono-wasm-eh-wasm.a", mono_runtime_path)
        add_mono_library(env, "libmono-ee-interp.a", mono_runtime_path)
        add_mono_library(env, "libSystem.Native.a", mono_runtime_path)
        add_mono_library(env, "libSystem.Globalization.Native.a", mono_runtime_path)
        add_mono_library(env, "libSystem.IO.Compression.Native.a", mono_runtime_path)
        # Time zone data (named wasm-bundled-timezones.a before .NET 10; the Invariant variant is for InvariantTimezone).
        add_mono_library(env, "libSystem.Native.TimeZoneData.a", mono_runtime_path)
        add_mono_library(env, "libmono-wasm-simd.a", mono_runtime_path)
        add_mono_library(env, "libmono-icall-table.a", mono_runtime_path)
        # ICU: the runtime starts with System.Globalization.Invariant=true (gd_mono.cpp), so only what
        # System.Globalization.Native references is kept. Linked as plain libraries (after the objects),
        # not whole-archive, so the linker drops the unused ICU code.
        for icu in ["libicuuc.a", "libicui18n.a", "libicudata.a"]:
            env.Append(LIBS=[env.File(os.path.join(mono_runtime_path, icu))])
        add_mono_library(env, "libz.a", mono_runtime_path)

        # Native code of mono_wasm_native_packages (listed by GetRuntimePack's publish).
        if native_packages:
            with open(native_references_path, encoding="utf-8") as f:
                native_references = [line.strip() for line in f if line.strip().endswith(".a")]
            if not native_references:
                raise RuntimeError("mono_wasm_native_packages: no native browser-wasm libraries in " + ", ".join(native_packages))
            for lib in native_references:
                print("Linking native package library '" + lib + "'.")
                env.Append(LIBS=[env.File(lib)])

        # Mono components. Release templates use the stubs for the development-only ones
        # (debugger, hot reload, EventPipe tracing).
        is_release = env["target"] == "template_release"
        add_mono_component(env, "debugger", mono_runtime_path, is_stub=is_release)
        # Single-threaded runtime pack: the real component needs the browser EventPipe profiler (not linked) → stub.
        add_mono_component(env, "diagnostics_tracing", mono_runtime_path, is_stub=is_release or not env["threads"])
        add_mono_component(env, "hot_reload", mono_runtime_path, is_stub=is_release)
        add_mono_component(env, "marshal-ilgen", mono_runtime_path)

        # WASM additional sources.
        env_thirdparty = env_mono.Clone()
        env_thirdparty.disable_warnings()
        env_thirdparty.Append(CPPDEFINES=["GEN_PINVOKE"])
        if env["dlink_enabled"]:
            env_thirdparty.Append(CPPDEFINES=["WASM_SUPPORTS_DLOPEN"])
            # The runtime pack's runtime.c calls wasm_dl_is_pinvoke_tables, pinvoke.c defines
            # wasm_dl_is_pinvoke_table (only reached with dlopen support).
            env_thirdparty.Append(CPPDEFINES=[("wasm_dl_is_pinvoke_tables", "wasm_dl_is_pinvoke_table")])
        env_thirdparty.Prepend(CPPPATH=os.path.join(mono_runtime_path, "include", "wasm"))
        # The target framework is set in one place, GetRuntimePack.csproj. Game projects must target the same one.
        with open(os.path.join(get_runtime_pack_project_path, "GetRuntimePack.csproj"), encoding="utf-8") as f:
            runtime_pack_tfm = re.search(r"<TargetFramework>([^<]+)</TargetFramework>", f.read()).group(1)
        get_runtime_pack_project_includes = os.path.join(get_runtime_pack_project_path, "obj", "Release", runtime_pack_tfm, rid, "wasm", "for-publish")

        aot_dir = env.get("mono_wasm_aot_dir", "")
        if aot_dir:
            # Link a game's AOT-compiled assemblies into the template. The game's publish generated
            # the tables runtime.c and pinvoke.c include (driver-gen.c registers the AOT modules and
            # selects llvmonly+interpreter mode), so use its folder instead of GetRuntimePack's.
            aot_dir = os.path.abspath(os.path.expanduser(aot_dir))
            if not os.path.isfile(os.path.join(aot_dir, "driver-gen.c")):
                raise RuntimeError(
                    "mono_wasm_aot_dir '" + aot_dir + "' has no driver-gen.c. Publish the game with RunAOTCompilation=true first."
                )
            aot_objects = sorted(glob.glob(os.path.join(aot_dir, "*.dll.o")))
            if not aot_objects:
                raise RuntimeError("mono_wasm_aot_dir '" + aot_dir + "' has no AOT objects (*.dll.o).")
            print("Linking " + str(len(aot_objects)) + " AOT-compiled assemblies from '" + aot_dir + "'.")
            get_runtime_pack_project_includes = aot_dir
            env_thirdparty.Append(CPPDEFINES=["ENABLE_AOT", "DRIVER_GEN"])
            env_mono.Append(CPPDEFINES=["GD_MONO_WASM_AOT"])
            env.Append(LINKFLAGS=aot_objects)
            # SCons doesn't treat files in LINKFLAGS as inputs; platform/web/SCsub makes the program
            # depend on these, so a new AOT compile relinks the template.
            env.Append(WEB_LINK_DEPENDS=aot_objects)

        if not env["threads"]:
            with open(os.path.join(get_runtime_pack_project_includes, "pinvoke-table.h"), encoding="utf-8") as f:
                if "SystemJS_ExecuteTimerCallback" not in f.read():
                    raise RuntimeError(
                        "The callback table in '" + get_runtime_pack_project_includes + "' has no .NET timer callback: "
                        "it was generated from the threaded runtime pack. Delete that project's bin and obj folders."
                    )

        env_thirdparty.Prepend(CPPPATH=os.path.join(get_runtime_pack_project_includes))
        env_thirdparty.add_source_files(
            env.modules_sources,
            [
                os.path.join(mono_runtime_path, "src", "runtime.c"),
                os.path.join(mono_runtime_path, "src", "driver.c"),
                os.path.join(mono_runtime_path, "src", "corebindings.c"),
                os.path.join(mono_runtime_path, "src", "pinvoke.c"),
            ],
        )

        env.AddJSLibraries([os.path.join(mono_runtime_path, "src", "es6", "dotnet.es6.lib.js")])
        if not env["threads"]:
            env.AddJSLibraries([os.path.join(module_dir, "runtime", "library_dotnet_schedule.js")])


"""
Get the .NET runtime identifier for the given Godot platform and architecture names.
"""
def get_rid(platform: str, arch: str):
    # Web runtime identifier is always browser-wasm.
    if platform == "web":
        return "browser-wasm"

    # Platform renames.
    if platform == "macos":
        platform = "osx"
    elif platform == "linuxbsd":
        platform = "linux"

    # Arch renames.
    if arch == "x86_32":
        arch = "x86"
    elif arch == "x86_64":
        arch = "x64"
    elif arch == "arm32":
        arch = "arm"

    return platform + "-" + arch


"""
Link mono components statically (use the stubs to load them dynamically at runtime).
See: https://github.com/dotnet/runtime/blob/main/docs/design/mono/components.md
"""
def add_mono_component(env, name: str, mono_runtime_path: str, is_stub: bool = False):
    stub_suffix = "-stub" if is_stub else ""
    component_filename = "libmono-component-" + name + stub_suffix + "-static.a"
    add_mono_library(env, component_filename, mono_runtime_path)


"""
Link mono library archive (.a) statically.
"""
def add_mono_library(env, filename: str, mono_runtime_path: str):
    assert(filename.endswith(".a"))
    env.Append(
        LINKFLAGS=[
            "-Wl,-whole-archive",
            os.path.join(mono_runtime_path, filename),
            "-Wl,-no-whole-archive",
        ]
    )


def configure_web_coreclr(env, env_mono, module_dir, project):
    import subprocess

    output = os.path.join(project, "bin", "coreclr")
    import re

    # .NET 11's signature mapper cannot describe arbitrary multi-field structs.
    # Lower their wasm32 indirect returns to an explicit result pointer.
    os.makedirs(output, exist_ok=True)
    signatures = os.path.join(output, "CoreSignatures.cs")
    with open(os.path.join(project, "GodotSharpSignatures.g.cs"), encoding="utf-8-sig") as src:
        with open(signatures, "w", encoding="utf-8") as dst:
            dst.write(re.sub(r"extern S[0-9]+ (s[0-9]+)\(", r"extern void \1(nint result, ", src.read()))
    subprocess.run([
        "dotnet", "publish", project, "-c", "Release", "-r", "browser-wasm", "--self-contained",
        "-p:UseMonoRuntime=false", "-p:GodotWebThreads=false", "-p:InvariantGlobalization=true",
        "-p:WasmEmitSymbolMap=false", "-p:EmccLinkOptimizationFlag=-O1", "-p:ArtifactsPath=" + output,
    ], check=True)
    # Use the SDK's list of native libraries, never its standalone browser boot script.
    rsp = os.path.join(output, "obj", "GetRuntimePack", "release_browser-wasm", "wasm", "for-publish", "emcc-link.rsp")
    with open(rsp, encoding="utf-8-sig") as source:
        files = [line.strip().strip('"') for line in source if line.strip().strip('"').endswith((".o", ".a"))]
    if not any(os.path.basename(f) == "libcoreclr_static.a" for f in files):
        raise RuntimeError("Missing CoreCLR runtime in " + rsp)
    env_mono.Append(CPPDEFINES=["GD_WEB_CORECLR"])
    env.Append(LINKFLAGS=[f for f in files if f.endswith(".o")] + ["-sALLOW_TABLE_GROWTH=1"])
    env.Append(WEB_LINK_DEPENDS=files)
    env.Append(LIBS=[env.File(f) for f in files if f.endswith(".a")])
    env["EXPORTED_FUNCTIONS"] += ["___coreclr_wasm_rtlrestorecontext_tag", "___async_continuation"]
    env.AddJSLibraries([os.path.join(module_dir, "runtime", "library_coreclr.js")])
