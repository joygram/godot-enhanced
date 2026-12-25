"""Opt-in Linux x64 builder for dotnet/runtime PR 139689 (9d0fe6aa), never used by stable builds."""
import hashlib
import io
from pathlib import Path
import platform
import shutil
import subprocess
import sys
import urllib.request
import zipfile

URL = ("https://dev.azure.com/dnceng-public/cbb18261-c48f-4abb-8651-8cdcb5474649/"
       "_apis/build/builds/1746615/artifacts?artifactName=BuildArtifacts_browser_wasm_linux_Release_CoreCLR&%24format=zip")
PACK = "Microsoft.NETCore.App.Runtime.multithread.browser-wasm.12.0.0-ci.nupkg"
TOOL = "Microsoft.NETCore.App.Crossgen2.linux-x64.12.0.0-ci.nupkg"
HASHES = {PACK: "e6ea864a2195058923b5b57787d85251e4c898141d3e3f72b2037eb6ba9b30d1",
          TOOL: "b1ab5922dd2081a953783d14571fc7da7e3d6dba150b0ac068c12fca10d5cb92"}
LIBS = """BrowserHost coreclr_static nativeresourcestring gcinfo_unix_wasm coreclrminipal coreclrpal minipal
System.Native.Browser System.Runtime.InteropServices.JavaScript.Native System.Native System.IO.Compression.Native
z zstd eventpipe-disabled System.Native.TimeZoneData.Invariant""".split()


def prepare(root, archive=None):
    root.mkdir(parents=True, exist_ok=True)
    if archive is None:
        archive = root / "linux12.zip"
        if not archive.is_file():
            with urllib.request.urlopen(URL, timeout=180) as response, archive.with_suffix(".part").open("wb") as dst:
                shutil.copyfileobj(response, dst)
            archive.with_suffix(".part").replace(archive)
    with zipfile.ZipFile(archive) as ci:
        for name, digest in HASHES.items():
            data = ci.read(next(x for x in ci.namelist() if x.endswith("/" + name)))
            if hashlib.sha256(data).hexdigest() != digest:
                raise RuntimeError("Unexpected experimental package: " + name)
            with zipfile.ZipFile(io.BytesIO(data)) as package:
                for x in package.namelist():
                    if name == TOOL and x.startswith("tools/") and not x.endswith("/"):
                        folder = "tools"
                    elif name == PACK and x in ("LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT"):
                        folder = "managed"
                    elif name == PACK and x.startswith("runtimes/browser-wasm/") and x.endswith((".a", ".dll")):
                        folder = "managed" if x.endswith(".dll") else "native"
                    else:
                        continue
                    target = root / folder / Path(x).name
                    target.parent.mkdir(exist_ok=True)
                    content = package.read(x)
                    if target.name == "libcoreclr_static.a":
                        # Both libraries define ::Thread::~Thread(). Namespace the two destructor
                        # symbols in this pinned Wasm archive (including its index and references).
                        # Equal-length names preserve section lengths and archive member offsets.
                        for symbol, count in ((b"_ZN6ThreadD1Ev", 2), (b"_ZN6ThreadD2Ev", 3)):
                            if content.count(symbol) != count:
                                raise RuntimeError("Unexpected CoreCLR thread symbol layout")
                            content = content.replace(symbol, symbol.replace(b"Thread", b"ClrThr"))
                    if not target.exists() or target.read_bytes() != content:
                        target.write_bytes(content)
    (root / "tools/crossgen2").chmod(0o755)
    (root / "managed/runtime.sha256").write_text(HASHES[PACK], encoding="ascii")


def configure(env, env_mono, module, project):
    if sys.platform != "linux" or platform.machine() != "x86_64":
        raise RuntimeError("Build experimental CoreCLR MT on a Linux x64 worker")
    root = Path(project) / "bin/coreclr-mt12"
    prepare(root)
    subprocess.run(["dotnet", "build", project, "-r", "browser-wasm", "--self-contained", "-c", "Release",
                    "--artifacts-path", str(root / "stubs"), "-p:WasmBuildNative=false", "-p:GodotWebThreads=false"], check=True)
    args = ["--targetos:browser", "--targetarch:wasm", "--generate-portable-callhelpers:" + str(root) + "/"]
    args += ["--directpinvoke:" + n for n in ("System.Native", "System.IO.Compression.Native",
             "System.Native.Browser", "System.Runtime.InteropServices.JavaScript.Native", "__Internal")]
    args.append(str(root / "stubs/bin/GetRuntimePack/release_browser-wasm/godotEnhancedSharp.dll"))
    # GE owns the JS bridge. The independent dotnet.js interop dispatcher isn't embedded.
    args.extend(str(f) for f in sorted((root / "managed").glob("*.dll")) if f.name != "System.Runtime.InteropServices.JavaScript.dll")
    subprocess.run([str(root / "tools/crossgen2")] + args, check=True)
    obj = str(root / "callhelpers.o")
    libs = [str(root / "native" / ("lib" + name + ".a")) for name in LIBS]
    env_mono.Append(CPPDEFINES=["GD_WEB_CORECLR", "GD_WEB_CORECLR_MT12"])
    env.Append(LINKFLAGS=[obj, "-sALLOW_TABLE_GROWTH=1"], WEB_LINK_DEPENDS=[obj] + libs)
    env.Append(LIBS=[env.File(f) for f in libs])
    env["EXPORTED_FUNCTIONS"] += ["___coreclr_wasm_rtlrestorecontext_tag", "___async_continuation"]
    env.AddJSLibraries([str(Path(module) / "runtime/library_coreclr.js")])


if __name__ == "__main__":
    prepare(Path("bin/coreclr-mt12"), Path(sys.argv[1]) if len(sys.argv) > 1 else None)
