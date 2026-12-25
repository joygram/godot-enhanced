# Web C# binding audit

Use a disposable .NET 11 test game with the GE SDK. Match the editor, managed packages, generated glue and template revision.
Generate the normal C# glue first. From the GE root run the following commands, replacing the game path.

```sh
python misc/scripts/web_binding_audit/manifest.py path/to/game/bindings.tsv
cp misc/scripts/web_binding_audit/WebBindingAudit.cs path/to/game/
```

In the test game's project file add this item.

```xml
<ItemGroup>
  <EmbeddedResource Include="bindings.tsv" LogicalName="bindings.tsv" />
</ItemGroup>
```

Call `WebBindingAudit.Run();` once on the main thread after the first scene is ready with rendering enabled.
[Export for each runtime](../../../patches/dotnet-web-runtimes.md) and capture the browser console.

- `BIND class` identifies a class missing from the current engine. Each absent class is logged once.
- `BIND method` and `BIND signature` identify missing methods or rejected compatibility hashes.
- `BIND totals` counts distinct lookups in order of resolved, absent class, missing method and rejected signature.
- Require `BIND values OK` and no exceptions. Compare missing APIs against the [recorded web configuration](../../../patches/dotnet-web-unavailable.csv).
  A new missing API needs investigation. Changes in compiled modules can change the expected set.

The manifest covers generated core method lookups, including singleton wrappers. It excludes editor-only wrappers, native-only methods,
and callbacks with no generated MethodBind. A successful lookup alone cannot verify an argument layout or return value.
The test invokes representative methods and signals separately and frees its nodes. Keep it out of production scenes.
