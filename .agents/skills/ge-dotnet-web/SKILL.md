---
name: ge-dotnet-web
description: Build, package, export or troubleshoot Godot Enhanced C# Web templates for Mono or CoreCLR. Use for GE browser-wasm, template ZIP and runtime selection requests.
---

Read patches/dotnet-web-runtimes.md in the GE checkout. Verify the requested configuration and editor version before building.
Match the GE SDK, godotEnhancedSharp.dll identity, and template marker. Do not reuse stock GodotSharp.dll or pre-rename templates.
For native binding regressions use misc/scripts/web_binding_audit and test actual values separately from lookup counts.
Default to Mono. Use threads=no for CoreCLR 11. Only explicitly requested experimental tests use coreclr12 with threads=yes on Linux x64.
Both CoreCLR variants require dlink_enabled=no, no Mono AOT and no native package list.
For coreclr12 verify the pinned pack, GODOT_CORECLR_MT_BCL, template filename, runtime version, shared memory and distinct managed worker IDs. Keep standalone probes separate from GE measurements.
For coreclr12, keep dotnet/web_coreclr12_referenced_only off for dynamic assembly loading. When testing it, compare the same Wasm and worker configuration and verify real game paths.
Use separate machines at the same revision for concurrent builds. Serialize builds within a checkout.
Match the Web preset to the runtime, thread flag and debug or release ZIP. Re-export the game after switching.
Use NO_UPLOAD=1 for local kit checks. Verify the ZIP and run the game through HTTP in Chromium.
Record the engine banner, managed scene transitions, errors and untested features. Keep build success and gameplay verification separate.

For a maintainer release, check all three products with `npm run release:versions`. Finish the optimization checklist in TODO.md, verify the DeukBuilder release-all dry run, then run `npm run release` and `npm run release:check` from the same revision. Keep experimental CoreCLR packages separate from the default Mono kits.
