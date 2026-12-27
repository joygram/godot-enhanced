using System.Runtime.InteropServices;

// Mono's Web interpreter generates native call trampolines from the imports it
// sees while making the runtime pack. The engine resolves e_sqlite3 itself.
internal static class SqliteSignatures
{
	private const string Library = "godotsharp_signatures";

	[DllImport(Library)] internal static extern int Handle(nint handle);
	[DllImport(Library)] internal static extern nint ColumnPointer(nint statement, int column);
	[DllImport(Library)] internal static extern long ColumnInt64(nint statement, int column);
	[DllImport(Library)] internal static extern double ColumnDouble(nint statement, int column);
	[DllImport(Library)] internal static extern int BindInt64(nint statement, int index, long value);
	[DllImport(Library)] internal static extern int BindDouble(nint statement, int index, double value);
	[DllImport(Library)] internal static extern int BindZeroBlob(nint statement, int index, int length);
	[DllImport(Library)] internal static extern int Open(nint path, nint db, int flags, nint vfs);
	[DllImport(Library)] internal static extern int Prepare(nint db, nint sql, int length, nint statement, nint tail);
}
