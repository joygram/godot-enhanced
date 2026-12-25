using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using GodotTools.Build;
using GodotTools.Internals;
using GodotTools.Shared;
using Directory = GodotTools.Utils.Directory;
using File = GodotTools.Utils.File;
using OS = GodotTools.Utils.OS;
using Path = System.IO.Path;
using System.Globalization;

namespace GodotTools.Export
{
    public partial class ExportPlugin : EditorExportPlugin
    {
        public override string _GetName() => "C#";

        private const string WebCoreClr = "dotnet/web_use_coreclr";
        private const string CompactCoreClr = "dotnet/web_coreclr12_referenced_only";
        private const string ProtectWeb = "dotnet/web_release_protection";
        private const string ExpandProtection = "dotnet/web_protect_game_logic";
        private bool _protectWeb;

        private List<string> _tempFolders = new List<string>();

        private static bool ProjectContainsDotNet()
        {
            return File.Exists(GodotSharpDirs.ProjectSlnPath);
        }

        public override string[] _GetExportFeatures(EditorExportPlatform platform, bool debug)
        {
            if (!ProjectContainsDotNet())
                return Array.Empty<string>();

            return new string[] { "dotnet" };
        }

        public override Godot.Collections.Array<Godot.Collections.Dictionary> _GetExportOptions(EditorExportPlatform platform)
        {
            var exportOptionList = new Godot.Collections.Array<Godot.Collections.Dictionary>();

            if (platform.GetOsName().Equals(OS.Platforms.Web, StringComparison.OrdinalIgnoreCase))
            {
                foreach (string option in new[] { WebCoreClr, CompactCoreClr, ProtectWeb, ExpandProtection })
                {
                    exportOptionList.Add(new Godot.Collections.Dictionary
                    {
                        { "option", new Godot.Collections.Dictionary
                            {
                                { "name", option },
                                { "type", (int)Variant.Type.Bool }
                            }
                        },
                        { "default_value", false }
                    });
                }
            }

            if (platform.GetOsName().Equals(OS.Platforms.Android, StringComparison.OrdinalIgnoreCase))
            {
                exportOptionList.Add
                (
                    new Godot.Collections.Dictionary()
                    {
                        {
                            "option", new Godot.Collections.Dictionary()
                            {
                                { "name", "dotnet/android_use_linux_bionic" },
                                { "type", (int)Variant.Type.Bool }
                            }
                        },
                        { "default_value", false }
                    }
                );
            }

            exportOptionList.Add
            (
                new Godot.Collections.Dictionary()
                {
                    {
                        "option", new Godot.Collections.Dictionary()
                        {
                            { "name", "dotnet/include_scripts_content" },
                            { "type", (int)Variant.Type.Bool }
                        }
                    },
                    { "default_value", false }
                }
            );
            exportOptionList.Add
            (
                new Godot.Collections.Dictionary()
                {
                    {
                        "option", new Godot.Collections.Dictionary()
                        {
                            { "name", "dotnet/include_debug_symbols" },
                            { "type", (int)Variant.Type.Bool }
                        }
                    },
                    { "default_value", true }
                }
            );
            exportOptionList.Add
            (
                new Godot.Collections.Dictionary()
                {
                    {
                        "option", new Godot.Collections.Dictionary()
                        {
                            { "name", "dotnet/embed_build_outputs" },
                            { "type", (int)Variant.Type.Bool }
                        }
                    },
                    { "default_value", false }
                }
            );
            return exportOptionList;
        }

        private void AddExceptionMessage(EditorExportPlatform platform, Exception exception)
        {
            string? exceptionMessage = exception.Message;
            if (string.IsNullOrEmpty(exceptionMessage))
            {
                exceptionMessage = $"Exception thrown: {exception.GetType().Name}";
            }

            platform.AddMessage(EditorExportPlatform.ExportMessageType.Error, "Export .NET Project", exceptionMessage);

            // We also print exceptions as we receive them to stderr.
            Console.Error.WriteLine(exception);
        }

        // With this method we can override how a file is exported in the PCK
        public override void _ExportFile(string path, string type, string[] features)
        {
            base._ExportFile(path, type, features);

            if (type != Internal.CSharpLanguageType)
                return;

            if (Path.GetExtension(path) != Internal.CSharpLanguageExtension)
                throw new ArgumentException(
                    $"Resource of type {Internal.CSharpLanguageType} has an invalid file extension: {path}",
                    nameof(path));

            if (!ProjectContainsDotNet())
            {
                GetExportPlatform().AddMessage(EditorExportPlatform.ExportMessageType.Error, "Export .NET Project", $"This project contains C# files but no solution file was found at the following path: {GodotSharpDirs.ProjectSlnPath}\n" +
                    "A solution file is required for projects with C# files. Please ensure that the solution file exists in the specified location and try again.");
                throw new InvalidOperationException($"{path} is a C# file but no solution file exists.");
            }

            // TODO: What if the source file is not part of the game's C# project?

            bool includeScriptsContent = (bool)GetOption("dotnet/include_scripts_content");

            if (_protectWeb || !includeScriptsContent)
            {
                // We don't want to include the source code on exported games.

                // Sadly, Godot prints errors when adding an empty file (nothing goes wrong, it's just noise).
                // Because of this, we add a file which contains a line break.
                AddFile(path, System.Text.Encoding.UTF8.GetBytes("\n"), remap: false);

                // Tell the Godot exporter that we already took care of the file.
                Skip();
            }
        }

        public override void _ExportBegin(string[] features, bool isDebug, string path, uint flags)
        {
            _protectWeb = false;
            base._ExportBegin(features, isDebug, path, flags);

            try
            {
                _ExportBeginImpl(features, isDebug, path, flags);
            }
            catch (Exception e)
            {
                AddExceptionMessage(GetExportPlatform(), e);
            }
        }

        private void _ExportBeginImpl(string[] features, bool isDebug, string path, long flags)
        {
            _ = flags; // Unused.

            if (!ProjectContainsDotNet())
                return;

            string osName = GetExportPlatform().GetOsName();

            if (!TryDeterminePlatformFromOSName(osName, out string? platform))
                throw new NotSupportedException("Target platform not supported.");

            _protectWeb = !isDebug && platform == OS.Platforms.Web && (bool)GetOption(ProtectWeb);
            string? threadedBcl = null;
            bool coreClr = platform == OS.Platforms.Web && (bool)GetOption(WebCoreClr);
            if (platform == OS.Platforms.Web)
            {
                string template = (string)GetOption(isDebug ? "custom_template/debug" : "custom_template/release");
                bool experimental = coreClr && (bool)GetOption("variant/thread_support");
                template = VerifyEnhancedTemplate(template, isDebug, experimental ? "coreclr12" : coreClr ? "coreclr" : "mono");
                if (experimental)
                {
                    if ((int)GetOption("threads/emscripten_pool_size") <= 8)
                        GetExportPlatform().AddMessage(EditorExportPlatform.ExportMessageType.Warning, "CoreCLR 12",
                            "The default worker pool can stall managed Thread.Start. Test Emscripten Pool Size 16 with Godot Pool Size 4.");
                    if (_protectWeb)
                        throw new InvalidOperationException("Disable assembly protection for experimental CoreCLR 12.");
                    threadedBcl = System.Environment.GetEnvironmentVariable("GODOT_CORECLR_MT_BCL");
                    if (string.IsNullOrWhiteSpace(threadedBcl))
                    {
                        threadedBcl = System.IO.Directory.CreateTempSubdirectory("ge-coreclr12-").FullName;
                        _tempFolders.Add(threadedBcl);
                        using var archive = System.IO.Compression.ZipFile.OpenRead(template);
                        long remaining = 128 * 1024 * 1024;
                        foreach (var dll in archive.Entries)
                        {
                            if (dll.FullName != "coreclr12/" + dll.Name || !dll.Name.EndsWith(".dll", StringComparison.Ordinal))
                                continue;
                            if (dll.Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || (remaining -= dll.Length) < 0)
                                throw new InvalidOperationException("Invalid CoreCLR framework entry.");
                            using var input = dll.Open();
                            using var output = System.IO.File.Open(Path.Combine(threadedBcl, dll.Name), FileMode.CreateNew);
                            input.CopyTo(output);
                        }
                    }
                    using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    foreach (string dll in System.IO.Directory.EnumerateFiles(threadedBcl, "*.dll").OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal))
                    {
                        digest.AppendData(Encoding.UTF8.GetBytes(Path.GetFileName(dll)));
                        digest.AppendData(SHA256.HashData(System.IO.File.ReadAllBytes(dll)));
                    }
                    if (Convert.ToHexString(digest.GetHashAndReset()) != "A9135C4338062F35F7ABE9DC79BDA0232267118EC3EA52C37601C8F15AA37F44")
                        throw new InvalidOperationException("Mismatched experimental CoreCLR framework. Regenerate the managed directory.");
                }
            }
            bool useAndroidLinuxBionic = (bool)GetOption("dotnet/android_use_linux_bionic");
            PublishConfig publishConfig = new()
            {
                BuildConfig = isDebug ? "ExportDebug" : "ExportRelease",
                IncludeDebugSymbols = !_protectWeb && (bool)GetOption("dotnet/include_debug_symbols"),
                RidOS = DetermineRuntimeIdentifierOS(platform, useAndroidLinuxBionic),
                Archs = [],
                UseTempDir = platform != OS.Platforms.iOS, // xcode project links directly to files in the publish dir, so use one that sticks around.
                BundleOutputs = true,
            };

            if (features.Contains("x86_64"))
            {
                publishConfig.Archs.Add("x86_64");
            }

            if (features.Contains("x86_32"))
            {
                publishConfig.Archs.Add("x86_32");
            }

            if (features.Contains("arm64"))
            {
                publishConfig.Archs.Add("arm64");
            }

            if (features.Contains("arm32"))
            {
                publishConfig.Archs.Add("arm32");
            }

            if (features.Contains("universal"))
            {
                if (platform == OS.Platforms.MacOS)
                {
                    publishConfig.Archs.Add("x86_64");
                    publishConfig.Archs.Add("arm64");
                }
            }

            if (features.Contains("wasm32"))
            {
                publishConfig.Archs.Add("wasm32");
            }

            var targets = new List<PublishConfig> { publishConfig };

            if (platform == OS.Platforms.iOS)
            {
                targets.Add(new PublishConfig
                {
                    BuildConfig = publishConfig.BuildConfig,
                    Archs = ["arm64", "x86_64"],
                    BundleOutputs = false,
                    IncludeDebugSymbols = publishConfig.IncludeDebugSymbols,
                    RidOS = OS.DotNetOS.iOSSimulator,
                    UseTempDir = false,
                });
            }

            List<string> outputPaths = new();

            bool embedBuildResults = ((bool)GetOption("dotnet/embed_build_outputs") || platform == OS.Platforms.Android || platform == OS.Platforms.Web) && platform != OS.Platforms.MacOS;

            var exportedJars = new HashSet<string>();

            foreach (PublishConfig config in targets)
            {
                string ridOS = config.RidOS;
                string buildConfig = config.BuildConfig;
                bool includeDebugSymbols = config.IncludeDebugSymbols;

                foreach (string arch in config.Archs)
                {
                    string ridArch = DetermineRuntimeIdentifierArch(arch);
                    string runtimeIdentifier = $"{ridOS}-{ridArch}";
                    string projectDataDirName = $"data_{GodotSharpDirs.CSharpProjectName}_{platform}_{arch}";
                    if (platform == OS.Platforms.MacOS)
                    {
                        projectDataDirName = Path.Combine("Contents", "Resources", projectDataDirName);
                    }

                    // Create temporary publish output directory.
                    string publishOutputDir;

                    if (config.UseTempDir)
                    {
                        publishOutputDir = Path.Combine(Path.GetTempPath(), "godot-publish-dotnet",
                            $"{System.Environment.ProcessId}-{buildConfig}-{runtimeIdentifier}");
                        _tempFolders.Add(publishOutputDir);
                    }
                    else
                    {
                        publishOutputDir = Path.Combine(GodotSharpDirs.ProjectBaseOutputPath, "godot-publish-dotnet",
                            $"{buildConfig}-{runtimeIdentifier}");
                    }

                    outputPaths.Add(publishOutputDir);

                    if (!Directory.Exists(publishOutputDir))
                        Directory.CreateDirectory(publishOutputDir);

                    // Execute dotnet publish.
                    // Web: threaded or single-threaded runtime, following the preset's "Thread Support".
                    var extraProperties = new List<string>();
                    if (platform == OS.Platforms.Web)
                    {
                        extraProperties.Add(coreClr ? "UseMonoRuntime=false" : "UseMonoRuntime=true");
                        // All packs share a RID. Reusing linked DLLs across packs can silently disable threads.
                        bool threaded = (bool)GetOption("variant/thread_support");
                        if (threadedBcl != null)
                            extraProperties.Add("PublishTrimmed=false");
                        string pack = threadedBcl != null ? "coreclr12" : coreClr ? "coreclr" : threaded ? "mono-threads" : "mono-single";
                        string root = Path.Combine(GodotSharpDirs.ProjectBaseOutputPath, GeneratedGodotNupkgsVersions.EnhancedIdentity, pack, buildConfig, runtimeIdentifier);
                        extraProperties.Add($"IntermediateOutputPath={Path.Combine(root, "obj")}/");
                        extraProperties.Add($"OutputPath={Path.Combine(root, "bin")}/");
                        if (coreClr)
                            extraProperties.AddRange(new[] { "WasmBuildNative=false", "WasmEnableWebcil=false", "RunAOTCompilation=false", "InvariantGlobalization=true" });
                        extraProperties.Add($"GodotWebThreads={(threaded && !coreClr ? "true" : "false")}");
                    }
                    if (_protectWeb)
                    {
                        // The protected DLL must never be paired with precompiled method tokens.
                        extraProperties.Add("RunAOTCompilation=false");
                        extraProperties.Add("WasmEmitSymbolMap=false");
                    }
                    // godot-enhanced: Android NativeAOT (linux-bionic) links with the NDK clang → tell the SDK where it is.
                    if (ridOS == OS.DotNetOS.LinuxBionic)
                    {
                        string ndk = FindAndroidNdk()
                            ?? throw new InvalidOperationException("Android NativeAOT (dotnet/android_use_linux_bionic) needs the Android NDK. Set ANDROID_NDK_ROOT or install an NDK under the Android SDK (Editor Settings → export/android/android_sdk_path).");
                        // All as global properties: restore and the runtime-pack ILCompiler only see globals
                        // (SDK props do not reach them). linux-bionic is not a .NET-supported publish target yet.
                        string host = OperatingSystem.IsWindows() ? "windows-x86_64" : OperatingSystem.IsMacOS() ? "darwin-x86_64" : "linux-x86_64";
                        string exe = OperatingSystem.IsWindows() ? ".exe" : "";
                        string toolchain = Path.Combine(ndk, "toolchains", "llvm", "prebuilt", host);
                        extraProperties.Add("GodotAndroidNativeAot=true");
                        extraProperties.Add("PublishAot=true");
                        extraProperties.Add("PublishAotUsingRuntimePack=true");
                        extraProperties.Add("DisableUnsupportedError=true");
                        extraProperties.Add("NativeLib=Shared");
                        extraProperties.Add($"CppCompilerAndLinker={Path.Combine(toolchain, "bin", "clang" + exe)}");
                        extraProperties.Add($"SysRoot={Path.Combine(toolchain, "sysroot")}");
                        extraProperties.Add($"ObjCopyName={Path.Combine(toolchain, "bin", "llvm-objcopy" + exe)}");
                        extraProperties.Add("LinkerFlavor=lld");
                    }
                    if (!BuildManager.PublishProjectBlocking(buildConfig, platform,
                            runtimeIdentifier, publishOutputDir, includeDebugSymbols, extraProperties))
                    {
                        throw new InvalidOperationException("Failed to build project. Check MSBuild panel for details.");
                    }

                    if (platform == OS.Platforms.Web)
                    {
                        string api = Path.Combine(publishOutputDir, "godotEnhancedSharp.dll");
                        if (System.IO.File.Exists(Path.Combine(publishOutputDir, "GodotSharp.dll")) ||
                            !System.IO.File.Exists(api) || !MatchesEnhancedApi(api))
                            throw new InvalidOperationException($"Expected godotEnhancedSharp.dll for {GeneratedGodotNupkgsVersions.EnhancedIdentity}. Restore Godot.NET.Sdk/{GeneratedGodotNupkgsVersions.GodotNETSdk} from the matching GE kit.");
                    }

                    HashSet<string>? omittedFrameworkFiles = null;
                    // Build the game with the .NET 11 SDK, then pair it with the CI host's untrimmed BCL.
                    if (threadedBcl != null)
                    {
                        var framework = System.IO.Directory.EnumerateFiles(threadedBcl, "*.dll")
                            .Where(path => Path.GetFileName(path) != "System.Runtime.InteropServices.JavaScript.dll")
                            .ToDictionary(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);
                        if ((bool)GetOption(CompactCoreClr))
                            omittedFrameworkFiles = FindUnusedFrameworkFiles(publishOutputDir, framework);
                        foreach (string source in framework.Values)
                        {
                            string name = Path.GetFileName(source);
                            if (name.Equals(GodotSharpDirs.ProjectAssemblyName + ".dll", StringComparison.OrdinalIgnoreCase))
                                throw new InvalidOperationException("Game assembly conflicts with the runtime pack.");
                            if (omittedFrameworkFiles?.Contains(Path.Combine(publishOutputDir, name)) == true)
                                continue;
                            System.IO.File.Copy(source, Path.Combine(publishOutputDir, name), overwrite: true);
                        }
                    }

                    string soExt = ridOS switch
                    {
                        OS.DotNetOS.Win or OS.DotNetOS.Win10 => "dll",
                        OS.DotNetOS.OSX or OS.DotNetOS.iOS or OS.DotNetOS.iOSSimulator => "dylib",
                        _ => "so"
                    };

                    string assemblyPath = Path.Combine(publishOutputDir, $"{GodotSharpDirs.ProjectAssemblyName}.dll");
                    string nativeAotPath = Path.Combine(publishOutputDir,
                        $"{GodotSharpDirs.ProjectAssemblyName}.{soExt}");

                    // godot-enhanced: .NET 11 NativeAOT names shared libraries lib<Name>.<ext> (UseNativeLibPrefix
                    // does not reach the runtime-pack ILCompiler used for iOS). Godot looks for <Name>.<ext>
                    // here, in the xcframework and at runtime (gd_mono), so drop the prefix once, right after publish.
                    string prefixedNativeAotPath = Path.Combine(publishOutputDir,
                        $"lib{GodotSharpDirs.ProjectAssemblyName}.{soExt}");
                    if (!File.Exists(nativeAotPath) && File.Exists(prefixedNativeAotPath))
                    {
                        System.IO.File.Move(prefixedNativeAotPath, nativeAotPath);
                        if (soExt == "dylib")
                        {
                            // The app links the xcframework by install name → must match the new file name.
                            var startInfo = new System.Diagnostics.ProcessStartInfo("install_name_tool");
                            startInfo.ArgumentList.Add("-id");
                            startInfo.ArgumentList.Add($"@rpath/{GodotSharpDirs.ProjectAssemblyName}.dylib");
                            startInfo.ArgumentList.Add(nativeAotPath);
                            using var installName = System.Diagnostics.Process.Start(startInfo);
                            installName?.WaitForExit();
                            if (installName == null || installName.ExitCode != 0)
                                throw new InvalidOperationException($"install_name_tool failed for '{nativeAotPath}'.");
                        }
                    }

                    if (!File.Exists(assemblyPath) && !File.Exists(nativeAotPath))
                    {
                        throw new NotSupportedException(
                            $"Publish succeeded but project assembly not found at '{assemblyPath}' or '{nativeAotPath}'.");
                    }

                    // For ios simulator builds, skip packaging the build outputs.
                    if (!config.BundleOutputs)
                        continue;

                    bool packedProtectedAssembly = false;
                    var manifest = new StringBuilder();

                    // Add to the exported project shared object list or packed resources.
                    RecursePublishContents(publishOutputDir,
                        filterDir: dir =>
                        {
                            if (platform == OS.Platforms.iOS)
                            {
                                // Exclude dsym folders.
                                return !dir.EndsWith(".dsym", StringComparison.OrdinalIgnoreCase);
                            }

                            return true;
                        },
                        filterFile: file =>
                        {
                            // The SDK may already have published a .NET 11 copy of an unused DLL.
                            if (omittedFrameworkFiles?.Contains(file) == true)
                                return false;

                            if (_protectWeb && WebReleaseProtection.IsDevelopmentFile(file))
                                return false;

                            if (platform == OS.Platforms.iOS)
                            {
                                // Exclude the dylib artifact, since it's included separately as an xcframework.
                                return Path.GetFileName(file) != $"{GodotSharpDirs.ProjectAssemblyName}.dylib";
                            }

                            return true;
                        },
                        recurseDir: dir =>
                        {
                            if (platform == OS.Platforms.iOS)
                            {
                                // Don't recurse into dsym folders.
                                return !dir.EndsWith(".dsym", StringComparison.OrdinalIgnoreCase);
                            }

                            return true;
                        },
                        addEntry: (path, isFile) =>
                        {
                            // We get called back for both directories and files, but we only package files for now.
                            if (isFile)
                            {
                                if (path.EndsWith(".cpp") || path.EndsWith(".hpp") || path.EndsWith(".c") || path.EndsWith(".h") || path.EndsWith(".ts") || path.EndsWith(".js") || path.EndsWith(".js.map") || path.EndsWith(".js.symbols") || path.EndsWith(".rsp") || path.EndsWith(".wasm"))
                                {
                                    // Ignore source files and other output files that we don't use in the final build.
                                    // These files may be included by some runtime packs but we don't need them at this
                                    // point. Libraries are provided as `.dll` and/or `.a` archive files (we currently
                                    // don't support Webcil wrapped wasm files).
                                    return;
                                }

                                if (platform == OS.Platforms.Web)
                                {
                                    string webFileName = Path.GetFileName(path);
                                    if (webFileName.EndsWith(".a") ||
                                        (webFileName.StartsWith("icudt") && webFileName.EndsWith(".dat")) ||
                                        webFileName == "package.json" || webFileName == "wasm-props.json")
                                    {
                                        // The runtime is statically linked into the export template, so `.a` archives
                                        // are only needed when building the template. Godot starts Mono in
                                        // globalization-invariant mode and never loads ICU data. The JSON files are
                                        // build metadata of the runtime pack.
                                        return;
                                    }
                                }

                                if (embedBuildResults)
                                {
                                    if (platform == OS.Platforms.Android)
                                    {
                                        string fileName = Path.GetFileName(path);

                                        if (IsSharedObject(fileName))
                                        {
                                            if (fileName.EndsWith(".so") && !fileName.StartsWith("lib"))
                                            {
                                                // Add 'lib' prefix required for all native libraries in Android.
                                                string newPath = string.Concat(path.AsSpan(0, path.Length - fileName.Length), "lib", fileName);
                                                Godot.DirAccess.RenameAbsolute(path, newPath);
                                                path = newPath;
                                            }

                                            if (fileName.EndsWith(".a"))
                                            {
                                                // Don't export static libraries for Android.
                                                return;
                                            }

                                            AddSharedObject(path, tags: new string[] { arch },
                                                Path.Join(projectDataDirName,
                                                    Path.GetRelativePath(publishOutputDir,
                                                        Path.GetDirectoryName(path)!)));

                                            return;
                                        }

                                        bool IsSharedObject(string fileName)
                                        {
                                            if (fileName.EndsWith(".jar"))
                                            {
                                                // Don't export the same jar twice. Otherwise we will have conflicts.
                                                // This can happen when exporting for multiple architectures. Dotnet
                                                // stores the jars in .godot/mono/temp/bin/Export[Debug|Release] per
                                                // target architecture. Jars are cpu agnostic so only 1 is needed.
                                                var jarName = Path.GetFileName(fileName);
                                                return exportedJars.Add(jarName);
                                            }

                                            if (fileName.EndsWith(".so") || fileName.EndsWith(".a") || fileName.EndsWith(".dex"))
                                            {
                                                return true;
                                            }

                                            return false;
                                        }
                                    }

                                    string filePath = SanitizeSlashes(Path.GetRelativePath(publishOutputDir, path));
                                    byte[] fileData;
                                    if (_protectWeb && filePath.Equals(Path.GetFileName(assemblyPath), StringComparison.OrdinalIgnoreCase))
                                    {
                                        string maps = ProjectSettings.GlobalizePath("res://.godot/mono/release-maps");
                                        fileData = WebReleaseProtection.Apply(path, maps, (bool)GetOption(ExpandProtection));
                                        packedProtectedAssembly = true;
                                    }
                                    else
                                    {
                                        fileData = File.ReadAllBytes(path);
                                    }
                                    string hash = Convert.ToBase64String(SHA512.HashData(fileData));

                                    manifest.Append(CultureInfo.InvariantCulture, $"{filePath}\t{hash}\n");

                                    AddFile($"res://.godot/mono/publish/{arch}/{filePath}", fileData, false);
                                }
                                else
                                {
                                    if (platform == OS.Platforms.iOS && path.EndsWith(".dat", StringComparison.OrdinalIgnoreCase))
                                    {
                                        AddAppleEmbeddedPlatformBundleFile(path);
                                    }
                                    else
                                    {
                                        AddSharedObject(path, tags: null,
                                            Path.Join(projectDataDirName,
                                                Path.GetRelativePath(publishOutputDir,
                                                    Path.GetDirectoryName(path)!)));
                                    }
                                }
                            }
                        });

                    if (_protectWeb && !packedProtectedAssembly)
                        throw new InvalidDataException("Web release protection could not find the game assembly.");

                    if (embedBuildResults)
                    {
                        byte[] fileData = Encoding.Default.GetBytes(manifest.ToString());
                        AddFile($"res://.godot/mono/publish/{arch}/.dotnet-publish-manifest", fileData, false);
                    }
                }
            }

            if (platform == OS.Platforms.iOS)
            {
                if (outputPaths.Count > 2)
                {
                    // lipo the simulator binaries together

                    string outputPath = Path.Combine(outputPaths[1], $"{GodotSharpDirs.ProjectAssemblyName}.dylib");
                    string[] files = outputPaths
                        .Skip(1)
                        .Select(path => Path.Combine(path, $"{GodotSharpDirs.ProjectAssemblyName}.dylib"))
                        .ToArray();

                    if (!Internal.LipOCreateFile(outputPath, files))
                    {
                        throw new InvalidOperationException($"Failed to 'lipo' simulator binaries.");
                    }

                    outputPaths.RemoveRange(2, outputPaths.Count - 2);
                }

                string xcFrameworkPath = Path.Combine(GodotSharpDirs.ProjectBaseOutputPath, publishConfig.BuildConfig, $"{GodotSharpDirs.ProjectAssemblyName}_aot.xcframework");
                if (!BuildManager.GenerateXCFrameworkBlocking(outputPaths, xcFrameworkPath))
                {
                    throw new InvalidOperationException("Failed to generate xcframework.");
                }

                AddAppleEmbeddedPlatformEmbeddedFramework(xcFrameworkPath);
            }
        }

        private string VerifyEnhancedTemplate(string template, bool isDebug, string runtime)
        {
            if (string.IsNullOrWhiteSpace(template))
            {
                string extensions = (bool)GetOption("variant/extensions_support") ? "_dlink" : "";
                string threads = (bool)GetOption("variant/thread_support") ? "" : "_nothreads";
                string mode = isDebug ? "debug" : "release";
                string prefix = runtime == "mono" ? "web" : "web_" + runtime;
                var result = GetExportPlatform().FindExportTemplate($"{prefix}{extensions}{threads}_{mode}.zip");
                template = (string)result["path"];
            }

            string identity = GeneratedGodotNupkgsVersions.EnhancedIdentity;
            if (string.IsNullOrEmpty(template))
                throw new InvalidOperationException($"Install the C# web template for {identity}.");

            using var zip = System.IO.Compression.ZipFile.OpenRead(ProjectSettings.GlobalizePath(template.Trim()));
            var entry = zip.GetEntry("godotEnhancedSharp.props");
            if (entry != null && entry.Length <= 65536)
            {
                using var contents = entry.Open();
                var props = System.Xml.Linq.XElement.Load(contents);
                if ((string?)props.Element("PropertyGroup")?.Element("GodotEnhancedIdentity") == identity &&
                    zip.GetEntry("godot.wasm") is { } wasm && HasRuntimeBanner(wasm, runtime))
                    return ProjectSettings.GlobalizePath(template.Trim());
            }
            throw new InvalidOperationException($"Web template {template} does not match {identity} ({runtime}). Install the matching godotEnhancedSharp template.");
        }

        // A renamed ZIP can still contain a callback table for the other runtime.
        private static bool HasRuntimeBanner(System.IO.Compression.ZipArchiveEntry wasm, string runtime)
        {
            using var stream = wasm.Open();
            byte[] marker = Encoding.ASCII.GetBytes($".{runtime}.enhanced-");
            byte[] buffer = new byte[65536];
            int carry = 0;
            int read;
            while ((read = stream.Read(buffer, carry, buffer.Length - carry)) > 0)
            {
                var chunk = buffer.AsSpan(0, carry + read);
                if (chunk.IndexOf(marker) >= 0)
                    return true;
                carry = Math.Min(chunk.Length, marker.Length - 1);
                chunk[^carry..].CopyTo(buffer);
            }
            return false;
        }

        // Validate the actual post-link assembly without loading game code in the editor.
        private static bool MatchesEnhancedApi(string path)
        {
            using var stream = System.IO.File.OpenRead(path);
            using var pe = new PEReader(stream);
            var metadata = pe.GetMetadataReader();
            return metadata.StringComparer.Equals(metadata.GetAssemblyDefinition().Name, "godotEnhancedSharp") &&
                metadata.ManifestResources.Any(handle => metadata.StringComparer.Equals(
                    metadata.GetManifestResource(handle).Name, GeneratedGodotNupkgsVersions.EnhancedIdentity));
        }

        // Keep complete assemblies so interface implementations survive the ABI change.
        // Opt in only for games that do not dynamically load unreferenced framework DLLs.
        private static HashSet<string> FindUnusedFrameworkFiles(string output, Dictionary<string, string> framework)
        {
            var unused = new HashSet<string>(framework.Keys, StringComparer.OrdinalIgnoreCase);
            var pending = new Queue<string>(System.IO.Directory.EnumerateFiles(output, "*.dll", SearchOption.AllDirectories)
                .Where(path => !framework.ContainsKey(Path.GetFileName(path))));
            void Require(string name)
            {
                if (unused.Remove(name))
                    pending.Enqueue(framework[name]);
            }

            Require("System.Private.CoreLib.dll");
            while (pending.TryDequeue(out string? path))
            {
                using var stream = System.IO.File.OpenRead(path);
                using var pe = new PEReader(stream);
                if (!pe.HasMetadata)
                    continue;
                var metadata = pe.GetMetadataReader();
                foreach (var reference in metadata.AssemblyReferences)
                    Require(metadata.GetString(metadata.GetAssemblyReference(reference).Name) + ".dll");
            }

            return unused.Select(name => Path.Combine(output, name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private static void RecursePublishContents(string path, Func<string, bool> filterDir,
            Func<string, bool> filterFile, Func<string, bool> recurseDir,
            Action<string, bool> addEntry)
        {
            foreach (string file in Directory.GetFiles(path, "*", SearchOption.TopDirectoryOnly))
            {
                if (filterFile(file))
                {
                    addEntry(file, true);
                }
            }

            foreach (string dir in Directory.GetDirectories(path, "*", SearchOption.TopDirectoryOnly))
            {
                if (filterDir(dir))
                {
                    addEntry(dir, false);
                    if (recurseDir(dir))
                    {
                        RecursePublishContents(dir, filterDir, filterFile, recurseDir, addEntry);
                    }
                }
            }
        }

        private string SanitizeSlashes(string path)
        {
            if (Path.DirectorySeparatorChar == '\\')
                return path.Replace('\\', '/');
            return path;
        }

        // godot-enhanced: NDK for Android NativeAOT. ANDROID_NDK_ROOT / ANDROID_NDK_HOME, else the newest
        // <sdk>/ndk/<version> under the editor's Android SDK path, ANDROID_HOME or ANDROID_SDK_ROOT.
        private static string? FindAndroidNdk()
        {
            foreach (string env in new[] { "ANDROID_NDK_ROOT", "ANDROID_NDK_HOME" })
            {
                string? dir = System.Environment.GetEnvironmentVariable(env);
                if (!string.IsNullOrEmpty(dir) && System.IO.Directory.Exists(dir))
                    return dir;
            }

            var sdks = new List<string?>
            {
                EditorInterface.Singleton.GetEditorSettings().GetSetting("export/android/android_sdk_path").AsString(),
                System.Environment.GetEnvironmentVariable("ANDROID_HOME"),
                System.Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
            };
            foreach (string? sdk in sdks)
            {
                if (string.IsNullOrEmpty(sdk) || !System.IO.Directory.Exists(Path.Combine(sdk, "ndk")))
                    continue;
                string? newest = System.IO.Directory.GetDirectories(Path.Combine(sdk, "ndk"))
                    .Where(d => Version.TryParse(Path.GetFileName(d), out _))
                    .OrderBy(d => Version.Parse(Path.GetFileName(d)))
                    .LastOrDefault();
                if (newest != null)
                    return newest;
            }
            return null;
        }

        private string DetermineRuntimeIdentifierOS(string platform, bool useAndroidLinuxBionic)
        {
            if (platform == OS.Platforms.Android && useAndroidLinuxBionic)
            {
                return OS.DotNetOS.LinuxBionic;
            }
            return OS.DotNetOSPlatformMap[platform];
        }

        private string DetermineRuntimeIdentifierArch(string arch)
        {
            return arch switch
            {
                "x86" => "x86",
                "x86_32" => "x86",
                "x64" => "x64",
                "x86_64" => "x64",
                "armeabi-v7a" => "arm",
                "arm64-v8a" => "arm64",
                "arm32" => "arm",
                "arm64" => "arm64",
                "wasm32" => "wasm",
                _ => throw new ArgumentOutOfRangeException(nameof(arch), arch, "Unexpected architecture")
            };
        }

        public override void _ExportEnd()
        {
            _protectWeb = false;
            base._ExportEnd();

            string aotTempDir = Path.Combine(Path.GetTempPath(), $"godot-aot-{System.Environment.ProcessId}");

            if (Directory.Exists(aotTempDir))
                Directory.Delete(aotTempDir, recursive: true);

            foreach (string folder in _tempFolders)
            {
                Directory.Delete(folder, recursive: true);
            }
            _tempFolders.Clear();
        }

        /// <summary>
        /// Tries to determine the platform from the export preset's platform OS name.
        /// </summary>
        /// <param name="osName">Name of the export operating system.</param>
        /// <param name="platform">Platform name for the recognized supported platform.</param>
        /// <returns>
        /// <see langword="true"/> when the platform OS name is recognized as a supported platform,
        /// <see langword="false"/> otherwise.
        /// </returns>
        private static bool TryDeterminePlatformFromOSName(string osName, [NotNullWhen(true)] out string? platform)
        {
            if (OS.PlatformFeatureMap.TryGetValue(osName, out platform))
            {
                return true;
            }

            platform = null;
            return false;
        }

        private struct PublishConfig
        {
            public bool UseTempDir;
            public bool BundleOutputs;
            public string RidOS;
            public HashSet<string> Archs;
            public string BuildConfig;
            public bool IncludeDebugSymbols;
        }
    }
}
