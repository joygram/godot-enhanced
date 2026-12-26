"""Run standalone GE matrix correctness checks using the Mono browser-wasm runtime."""
from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
BIN = ROOT / "bin"


def run():
    with tempfile.TemporaryDirectory(dir=BIN, prefix="mono-matrix-") as tmp:
        work = Path(tmp)
        shutil.copy(ROOT / "misc/scripts/agent_tests/MatrixChecks.cs", work)
        shutil.copy(BIN / "GodotSharp/Api/Debug/godotEnhancedSharp.dll", work)
        (work / "MonoMatrix.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk.WebAssembly">
<PropertyGroup>
  <TargetFramework>net11.0</TargetFramework>
  <RuntimeIdentifier>browser-wasm</RuntimeIdentifier>
  <OutputType>Exe</OutputType>
  <WasmMainJSPath>main.mjs</WasmMainJSPath>
  <PublishTrimmed>false</PublishTrimmed>
  <WasmBuildNative>false</WasmBuildNative>
  <UseMonoRuntime>true</UseMonoRuntime>
</PropertyGroup>
<ItemGroup>
  <Reference Include="godotEnhancedSharp"><HintPath>godotEnhancedSharp.dll</HintPath></Reference>
</ItemGroup>
</Project>""")
        (work / "Program.cs").write_text("""using System;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
if (RuntimeInformation.RuntimeIdentifier != "browser-wasm" ||
    (Type.GetType("Mono.Runtime") == null && Type.GetType("Mono.RuntimeStructs") == null))
    throw new InvalidOperationException("Expected Mono WASM");
MatrixChecks.Run();
Console.WriteLine("MONO_MATRIX_OK SIMD=" + Vector128.IsHardwareAccelerated);
""")
        js = work / "main.mjs"
        js.write_text("import { dotnet } from './_framework/dotnet.js';\nawait dotnet.create();\nawait dotnet.run();\n")
        subprocess.run(["dotnet", "publish", "-c", "Release", "-clp:ErrorsOnly"], cwd=work, check=True, timeout=180)
        web = work / "bin/Release/net11.0/publish/wwwroot"
        shutil.copy(js, web)
        (web / "package.json").write_text('{"type":"module"}')
        options = subprocess.check_output(["node", "--v8-options"])
        flags = ["--experimental-wasm-exnref"] if b"--experimental-wasm-exnref" in options else []
        output = subprocess.check_output(["node", *flags, "main.mjs"], cwd=web, timeout=60, text=True)
        if "MONO_MATRIX_OK" not in output:
            raise SystemExit(output)
        print(output.strip())


if __name__ == "__main__":
    run()
