// Expose the engine's statically linked SQLite to managed e_sqlite3 imports.
#include "enhanced/modules/sqlite/godot-sqlite/sqlite/sqlite3.h"

#include <mono/utils/mono-dl-fallback.h>

#include <cstring>

namespace {
char web_sqlite_handle;

void *load_web_sqlite(const char *p_name, int p_flags, char **r_error, void *p_user_data) {
	return p_name && std::strcmp(p_name, "e_sqlite3") == 0 ? &web_sqlite_handle : nullptr;
}

void *lookup_web_sqlite_symbol(void *p_handle, const char *p_name, char **r_error, void *p_user_data) {
	if (p_handle != &web_sqlite_handle) {
		return nullptr;
	}

	static const struct {
		const char *name;
		void *address;
	} symbols[] = {
#define SQLITE_SYMBOL(m_symbol) { #m_symbol, reinterpret_cast<void *>(m_symbol) }
		SQLITE_SYMBOL(sqlite3_open_v2),
		SQLITE_SYMBOL(sqlite3_close_v2),
		SQLITE_SYMBOL(sqlite3_errmsg),
		SQLITE_SYMBOL(sqlite3_extended_errcode),
		SQLITE_SYMBOL(sqlite3_changes),
		SQLITE_SYMBOL(sqlite3_get_autocommit),
		SQLITE_SYMBOL(sqlite3_exec),
		SQLITE_SYMBOL(sqlite3_prepare_v2),
		SQLITE_SYMBOL(sqlite3_step),
		SQLITE_SYMBOL(sqlite3_reset),
		SQLITE_SYMBOL(sqlite3_clear_bindings),
		SQLITE_SYMBOL(sqlite3_finalize),
		SQLITE_SYMBOL(sqlite3_bind_int64),
		SQLITE_SYMBOL(sqlite3_bind_double),
		SQLITE_SYMBOL(sqlite3_bind_text),
		SQLITE_SYMBOL(sqlite3_bind_blob),
		SQLITE_SYMBOL(sqlite3_bind_zeroblob),
		SQLITE_SYMBOL(sqlite3_bind_null),
		SQLITE_SYMBOL(sqlite3_column_type),
		SQLITE_SYMBOL(sqlite3_column_int64),
		SQLITE_SYMBOL(sqlite3_column_double),
		SQLITE_SYMBOL(sqlite3_column_bytes),
		SQLITE_SYMBOL(sqlite3_column_name),
		SQLITE_SYMBOL(sqlite3_column_text),
		SQLITE_SYMBOL(sqlite3_column_blob),
#undef SQLITE_SYMBOL
	};

	for (const auto &symbol : symbols) {
		if (std::strcmp(p_name, symbol.name) == 0) {
			return symbol.address;
		}
	}
	return nullptr;
}
} // namespace
