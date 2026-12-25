Godot Enhanced — C# (.NET) web export kit (version: see version.txt)
===================================================================

Experimental. See https://github.com/joygram/godot-enhanced/blob/main/patches/dotnet-web-export.md

1. Extract this zip.
2. Run install.bat (Windows) or `bash install.sh` (macOS / Linux).
   It installs web_mono_release.zip as web_release.zip and adds optional templates in the folder
   named in version.txt, registers ./nuget as a local NuGet source and
   installs the .NET workload wasm-tools (.NET 11 SDK required).
3. In your project's .csproj set <TargetFramework>net11.0</TargetFramework>.
   It must match the framework the web templates were built for (net11.0).
4. Copy Program.cs (a single `{}`) to your project root if it has none.
5. Open the project with the editor from this zip and export for the web.
   Use the GE SDK and godotEnhancedSharp.dll from the same kit. Rebuild third-party
   assemblies that reference GodotSharp.dll. Older web templates are incompatible.

Limits: no GDExtension in C# web builds; threaded template, so the web server
must send COOP / COEP headers (itch.io: enable "SharedArrayBuffer support").

한국어: 압축을 풀고 install.bat(Windows) 또는 `bash install.sh`(macOS·Linux)를 실행한 뒤,
프로젝트의 TargetFramework 를 net11.0 으로 바꾸고(.NET 11 SDK 필요, 템플릿과 같은 버전이어야 함) Program.cs 를 프로젝트 루트에 복사하세요.
이 압축 파일의 편집기로 프로젝트를 열어 웹으로 내보내면 됩니다.

Based on work by Raul Santos (godotengine/godot#106125), ComplexRobot and Dom Finn.
This work was made with AI assistance. / 본 작업은 AI와 함께함

Optional .NET 11 CoreCLR preview
If web_coreclr_nothreads_release.zip is included, select it under Web > Custom Template > Release.
Enable dotnet/web_use_coreclr and disable Thread Support. Debug needs a separate CoreCLR debug zip.
For Mono, clear the CoreCLR custom template and switch off dotnet/web_use_coreclr.
