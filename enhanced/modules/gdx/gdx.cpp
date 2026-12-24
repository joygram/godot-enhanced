#include "gdx.h"
#include "servers/rendering/rendering_server.h"

#include "core/config/engine.h"
#include "core/config/project_settings.h"
#include "core/crypto/crypto_core.h"
#include "core/io/dir_access.h"
#include "servers/display/display_server.h"
#include "core/input/input.h"
#include "core/input/input_map.h"
#include "core/io/file_access.h"
#include "core/io/image.h"
#include "core/io/json.h"
#include "core/io/resource_loader.h"
#include "core/object/callable_mp.h"
#include "core/object/class_db.h"
#include "core/object/script_backtrace.h"
#include "core/object/script_language.h"
#include "core/os/keyboard.h"
#include "core/os/os.h"
#include "scene/gui/base_button.h"
#include "scene/gui/control.h"
#include "scene/main/scene_tree.h"
#include "scene/main/viewport.h"
#include "scene/main/window.h"
#include "scene/resources/font.h"
#include "scene/resources/packed_scene.h"
#include "scene/resources/style_box.h"
#include "scene/theme/theme_db.h"

static GdxRecord record;

///////////////////////// Record

void GdxRecord::add(Dictionary p_entry) {
	p_entry["msec"] = OS::get_singleton()->get_ticks_msec();
	p_entry["frame"] = Engine::get_singleton()->get_process_frames();
	MutexLock lock(mutex);
	p_entry["id"] = ++last_id;
	entries.push_back(p_entry);
	if (entries.size() > MAX_ENTRIES) {
		entries.pop_front();
	}
}

int64_t GdxRecord::get_last_id() {
	MutexLock lock(mutex);
	return last_id;
}

Array GdxRecord::since(int64_t p_id) {
	MutexLock lock(mutex);
	Array out;
	for (const Dictionary &entry : entries) {
		if (int64_t(entry["id"]) > p_id) {
			out.push_back(entry.duplicate());
		}
	}
	return out;
}

void GdxLogger::log_error(const char *p_function, const char *p_file, int p_line, const char *p_code, const char *p_rationale, bool p_editor_notify, ErrorType p_type, const Vector<Ref<ScriptBacktrace>> &p_script_backtraces) {
	Array stack;
	for (const Ref<ScriptBacktrace> &trace : p_script_backtraces) {
		if (trace.is_valid()) {
			for (int i = 0; i < trace->get_frame_count(); i++) {
				stack.push_back(vformat("%s (%s:%d)", trace->get_frame_function(i), trace->get_frame_file(i), trace->get_frame_line(i)));
			}
		}
	}
	Dictionary entry;
	entry["kind"] = p_type == ERR_WARNING ? "warning" : "error";
	entry["type"] = error_type_string(p_type);
	entry["message"] = String::utf8(p_rationale && p_rationale[0] ? p_rationale : p_code);
	entry["at"] = vformat("%s (%s:%d)", String::utf8(p_function), String::utf8(p_file), p_line);
	entry["stack"] = stack;
	record.add(entry);
}

///////////////////////// Lifetime

void Gdx::start_if_requested() {
	OS *os = OS::get_singleton();
	if (Engine::get_singleton()->is_editor_hint()) {
		return;
	}
	const String port_file = os->get_environment("GDX_PORT_FILE");
	String session_key = os->get_environment("GDX_KEY");
	const bool automatic = port_file.is_empty() && session_key.is_empty();
	String dir = port_file.get_base_dir();
	if (automatic) {
#ifdef TOOLS_ENABLED
		ProjectSettings *settings = ProjectSettings::get_singleton();
		if (!settings || settings->is_using_datapack() || !DisplayServer::get_singleton() ||
				DisplayServer::get_singleton()->get_name() == "headless" || os->get_environment("GDX_AUTO") == "0" ||
				!FileAccess::exists("res://project.godot") || !bool(settings->get_setting("debug/gdx/auto_session", true))) {
			return;
		}
		for (const String &arg : os->get_cmdline_args()) {
			if (arg == "--script" || arg == "-s" || arg == "--editor" || arg == "-e" || arg == "--project-manager" || arg == "--import") {
				return;
			}
		}
		uint8_t secret[32];
		ERR_FAIL_COND(CryptoCore::generate_random(secret, sizeof(secret)) != OK);
		session_key = String::hex_encode_buffer(secret, 24);
		const String name = "auto-" + itos(os->get_process_id()) + "-" + String::hex_encode_buffer(secret + 24, 8);
		dir = settings->globalize_path("res://.godot/gdx").path_join(name);
		if (DirAccess::make_dir_recursive_absolute(dir) != OK) {
			return;
		}
#ifdef UNIX_ENABLED
		if (FileAccess::set_unix_permissions(dir, FileAccess::UNIX_READ_OWNER | FileAccess::UNIX_WRITE_OWNER | FileAccess::UNIX_EXECUTE_OWNER) != OK) {
			return;
		}
#endif
#else
		return;
#endif
	} else if (port_file.is_empty() || session_key.is_empty()) {
		return;
	}
	os->unset_environment("GDX_PORT_FILE");
	os->unset_environment("GDX_KEY");

	Ref<TCPServer> tcp;
	tcp.instantiate();
	const Error err = tcp->listen(0, IPAddress("127.0.0.1"));
	ERR_FAIL_COND_MSG(err != OK, vformat("gdx: cannot listen on 127.0.0.1 (error %d).", err));
	const String manifest = dir.path_join("session.json");
	const String output = automatic ? manifest + ".tmp" : port_file;
	Ref<FileAccess> file = FileAccess::open(output, FileAccess::WRITE);
	ERR_FAIL_COND_MSG(file.is_null(), vformat("gdx: cannot write %s.", output));
	if (automatic) {
		Dictionary info;
		info["name"] = dir.get_file();
		info["pid"] = os->get_process_id();
		info["port"] = tcp->get_local_port();
		info["key"] = session_key;
		info["automatic"] = true;
		file->store_string(JSON::stringify(info));
		file.unref();
		ERR_FAIL_COND(DirAccess::rename_absolute(output, manifest) != OK);
	}

	singleton = memnew(Gdx);
	singleton->server = tcp;
	singleton->key = session_key;
	singleton->session_dir = dir;
	if (automatic) {
		singleton->auto_manifest = manifest;
	}
	os->add_logger(memnew(GdxLogger));
	Engine::get_singleton()->add_singleton(Engine::Singleton("Gdx", singleton));
	SceneTree::add_idle_callback(&Gdx::_idle);

	if (!automatic) {
		file->store_string(itos(tcp->get_local_port()));
	}
}

void Gdx::stop() {
	if (singleton) {
		singleton->_clear_preview();
		if (singleton->highlight.is_valid()) {
			RS::get_singleton()->free_rid(singleton->highlight);
			RS::get_singleton()->free_rid(singleton->highlight_canvas);
		}
		if (!singleton->auto_manifest.is_empty()) {
			DirAccess::remove_absolute(singleton->auto_manifest);
			// Preserve any screenshots captured during the session.
			if (singleton->shot_count == 0) {
				DirAccess::remove_absolute(singleton->session_dir);
			}
		}
		Engine::get_singleton()->remove_singleton("Gdx");
		memdelete(singleton);
		singleton = nullptr;
	}
}

void Gdx::_idle() {
	// Called after physics steps too. One poll per frame is enough.
	if (singleton && !Engine::get_singleton()->is_in_physics_frame()) {
		singleton->_poll();
	}
}

///////////////////////// Channel

void Gdx::_open_dashboard() {
	OS *os = OS::get_singleton();
	if (dashboard_pid && os->is_process_running(dashboard_pid)) {
		FileAccess::open(session_dir.path_join("dashboard.open"), FileAccess::WRITE);
		return;
	}
	const String bin = os->get_executable_path().get_base_dir();
	String cli = os->get_environment("GDX_CLI");
	if (cli.is_empty()) {
		cli = bin.path_join("gdx/gdx.mjs");
		if (!FileAccess::exists(cli) && bin.get_file() == "bin") {
			cli = bin.get_base_dir().path_join("misc/gdx/gdx.mjs");
		}
	}
	ERR_FAIL_COND_MSG(!cli.is_absolute_path() || !FileAccess::exists(cli.get_base_dir().path_join("lib/dashboard.mjs")), "GDX: install the dashboard beside the editor or set GDX_CLI to its absolute path.");
#ifdef WINDOWS_ENABLED
	const String node = "node.exe";
	const String separator = ";";
#else
	const String node = "node";
	const String separator = ":";
#endif
	for (const String &folder : os->get_environment("PATH").split(separator, false)) {
		const String exe = folder.path_join(node);
		if (!folder.is_absolute_path() || !FileAccess::exists(exe)) {
			continue;
		}
		List<String> args;
		args.push_back(cli);
		args.push_back("dashboard");
		args.push_back("--project");
		args.push_back(ProjectSettings::get_singleton()->get_resource_path());
		args.push_back("--session");
		args.push_back(session_dir.get_file());
		args.push_back("--follow");
		args.push_back(itos(os->get_process_id()));
		ProcessID pid = 0;
		ERR_FAIL_COND(os->create_process(exe, args, &pid) != OK);
		dashboard_pid = pid;
		return;
	}
	ERR_PRINT("GDX dashboard needs Node.js on PATH.");
}

void Gdx::_clear_preview() {
	Control *c = ObjectDB::get_instance<Control>(preview_id);
	if (c && preview_font && c->has_theme_font_size_override("font_size") && c->get_theme_font_size("font_size") == preview_font) {
		if (old_font < 0) {
			c->remove_theme_font_size_override("font_size");
		} else {
			c->add_theme_font_size_override("font_size", old_font);
		}
	}
	if (c && !preview_font && c->get_modulate().a == preview_alpha) {
		Color color = c->get_modulate();
		color.a = old_alpha;
		c->set_modulate(color);
	}
	preview_id = ObjectID();
}

// Only expose scalar UI properties. Never forward arbitrary property names to Object::set.
static Dictionary gdx_edit_fields(Control *p_control) {
	Dictionary out;
	const Vector2 minimum = p_control->get_custom_minimum_size();
	out["width"] = minimum.x;
	out["height"] = minimum.y;
	if (p_control->has_theme_font_size("font_size")) {
		out["font_size"] = p_control->get_theme_font_size("font_size");
		out["font_size_local"] = p_control->has_theme_font_size_override("font_size");
	}
	for (const char *key : { "margin_left", "margin_top", "margin_right", "margin_bottom", "separation", "h_separation", "v_separation" }) {
		if (p_control->has_theme_constant(key)) {
			out[key] = p_control->get_theme_constant(key);
			out[String(key) + "_local"] = p_control->has_theme_constant_override(key);
		}
	}
	for (const char *key : { "horizontal_alignment", "vertical_alignment", "alignment" }) {
		bool valid = false;
		const Variant value = p_control->get(key, &valid);
		if (valid && value.get_type() == Variant::INT) {
			out[key] = value;
		}
	}
	return out;
}

static bool gdx_edit_control(Control *p_control, const Dictionary &p_args) {
	const Dictionary fields = gdx_edit_fields(p_control);
	const String key = p_args.get("field", "");
	const double value = p_args.get("value", -1.0);
	if (!fields.has(key) || key.ends_with("_local") || !Math::is_finite(value) || value < 0 || value > 8192) {
		return false;
	}
	if (key == "width" || key == "height") {
		Vector2 size = p_control->get_custom_minimum_size();
		size[key == "width" ? 0 : 1] = value;
		p_control->set_custom_minimum_size(size);
		return true;
	}
	if (Math::floor(value) != value) {
		return false;
	}
	const bool inherit = p_args.get("inherit", false);
	if (key == "font_size") {
		if (inherit) {
			p_control->remove_theme_font_size_override(key);
		} else if (value >= 1 && value <= 512) {
			p_control->add_theme_font_size_override(key, int(value));
		} else {
			return false;
		}
	} else if (fields.has(key + "_local")) {
		if (inherit) {
			p_control->remove_theme_constant_override(key);
		} else {
			p_control->add_theme_constant_override(key, int(value));
		}
	} else if (value <= 2 || (value == 3 && key != "alignment")) {
		p_control->set(key, int(value));
	} else {
		return false;
	}
	return true;
}

void Gdx::_component(uint64_t p_client, const Dictionary &p_args) {
	const String op = p_args.get("op", "read");
	if (op == "selection") {
		Dictionary result;
		result["path"] = picked_path;
		result["serial"] = pick_serial;
		_ok(p_client, result);
		return;
	}
	Variant error;
	Control *c = Object::cast_to<Control>(_locate(p_args.get("target", Dictionary()), error));
	if (!c || String(p_args.get("instance", "")) != itos(int64_t(c->get_instance_id()))) {
		_fail(p_client, "Component changed. Refresh the tree.");
		return;
	}
	if (op == "edit") {
		_clear_preview();
		if (!gdx_edit_control(c, p_args)) {
			_fail(p_client, "Unsupported UI field or value");
			return;
		}
	} else if (op == "highlight") {
		highlighted = c->get_instance_id();
		highlight_until = OS::get_singleton()->get_ticks_msec() + 1400;
		_update_highlight();
	} else if (op == "clear") {
		highlighted = ObjectID();
		_update_highlight();
	} else if (op == "font" || op == "fade") {
		const int size = p_args.get("size", 0);
		if (op == "font" && (size < 6 || size > 128 || !c->has_theme_font_size("font_size"))) {
			_fail(p_client, "Unsupported font size");
			return;
		}
		_clear_preview();
		preview_id = c->get_instance_id();
		preview_start = OS::get_singleton()->get_ticks_msec();
		preview_font = op == "font" ? size : 0;
		if (preview_font) {
			old_font = c->has_theme_font_size_override("font_size") ? c->get_theme_font_size("font_size") : -1;
			c->add_theme_font_size_override("font_size", preview_font);
		} else {
			fade_duration = CLAMP(int(p_args.get("duration", 700)), 100, 5000);
			fade_position = CLAMP(int(p_args.get("position", -1)), -1, 100);
			old_alpha = preview_alpha = c->get_modulate().a;
		}
	}
	Dictionary row = _describe(c, 0);
	row["look"] = _look(c);
	_ok(p_client, row);
}

// Draw above all scene layers, including opaque descendants of a selected container.
void Gdx::_update_highlight() {
	RenderingServer *rs = RS::get_singleton();
	Control *target = ObjectDB::get_instance<Control>(highlighted);
	if (!target || !target->is_visible_in_tree() || OS::get_singleton()->get_ticks_msec() >= highlight_until) {
		if (highlight.is_valid()) {
			rs->free_rid(highlight);
			rs->free_rid(highlight_canvas);
			highlight = RID();
			highlight_canvas = RID();
		}
		highlighted = ObjectID();
		return;
	}
	Window *root = SceneTree::get_singleton()->get_root();
	const Rect2 rect = root->get_final_transform().affine_inverse().xform(target->get_viewport()->get_screen_transform().xform(
			target->get_global_transform_with_canvas().xform(Rect2(Point2(), target->get_size()))));
	if (highlight.is_valid() && rect == highlight_rect) {
		return;
	}
	if (!highlight.is_valid()) {
		highlight_canvas = rs->canvas_create();
		rs->viewport_attach_canvas(root->get_viewport_rid(), highlight_canvas);
		rs->viewport_set_canvas_stacking(root->get_viewport_rid(), highlight_canvas, 1025, 0);
		highlight = rs->canvas_item_create();
		rs->canvas_item_set_parent(highlight, highlight_canvas);
	}
	highlight_rect = rect;
	rs->canvas_item_clear(highlight);
	rs->canvas_item_add_rect(highlight, rect, Color(0.08, 0.52, 1, 0.24));
	const Point2 corners[] = { rect.position, Point2(rect.get_end().x, rect.position.y), rect.get_end(), Point2(rect.position.x, rect.get_end().y) };
	for (int i = 0; i < 4; i++) {
		const Point2 from = corners[i];
		const Point2 to = corners[(i + 1) % 4];
		rs->canvas_item_add_line(highlight, from, to, Color(0, 0.12, 0.27), 4);
		rs->canvas_item_add_line(highlight, from, to, Color(0, 1, 0.94), 2);
	}
}

bool Gdx::pick_click(const Ref<InputEventMouse> &p_event, Viewport *p_viewport) {
	if (!singleton || p_event.is_null()) {
		return false;
	}
	const Ref<InputEventMouseButton> button = p_event;
	if (button.is_null() || button->get_button_index() != MouseButton::LEFT) {
		return false;
	}
	if (!button->is_pressed()) {
		const bool consumed = singleton->consume_pick_release;
		singleton->consume_pick_release = false;
		return consumed;
	}
	singleton->consume_pick_release = false;
	if (!button->is_ctrl_pressed() || !button->is_shift_pressed()) {
		return false;
	}
	Control *target = p_viewport->gui_find_control(button->get_position());
	if (!target) {
		return false;
	}
	singleton->picked_path = String(target->get_path());
	singleton->pick_serial++;
	singleton->consume_pick_release = true;
	return true;
}

void Gdx::_poll() {
	const uint64_t now = OS::get_singleton()->get_ticks_msec();
	if (highlighted.is_valid()) {
		_update_highlight();
	}
	if (preview_id.is_valid()) {
		Control *c = ObjectDB::get_instance<Control>(preview_id);
		if (!c || now - preview_start >= (preview_font ? 3000U : (fade_position >= 0 ? 3000U : fade_duration))) {
			_clear_preview();
		} else if (!preview_font) {
			Color color = c->get_modulate();
			if (color.a != preview_alpha) {
				_clear_preview();
			} else {
				preview_alpha = old_alpha * (1.0 - 0.65 * Math::sin(Math::PI * (fade_position >= 0 ? fade_position / 100.0 : double(now - preview_start) / fade_duration)));
				color.a = preview_alpha;
				c->set_modulate(color);
			}
		}
	}
	Input *input = Input::get_singleton();
	const bool pressed = input->is_key_pressed(Key::F12) && input->is_key_pressed(Key::CTRL) && input->is_key_pressed(Key::SHIFT);
	if (pressed && !dashboard_pressed) {
		_open_dashboard();
	}
	dashboard_pressed = pressed;
	const bool pick = input->is_key_pressed(Key::F11) && input->is_key_pressed(Key::CTRL) && input->is_key_pressed(Key::SHIFT);
	if (pick && !pick_pressed) {
		if (Control *hovered = SceneTree::get_singleton()->get_root()->gui_get_hovered_control()) {
			picked_path = String(hovered->get_path());
			pick_serial++;
		}
	}
	pick_pressed = pick;
	while (server->is_connection_available()) {
		Client client;
		client.id = ++last_client_id;
		client.peer = server->take_connection();
		if (client.peer.is_valid()) {
			clients.push_back(client);
		}
	}
	for (List<Client>::Element *E = clients.front(); E;) {
		List<Client>::Element *next = E->next();
		_poll_client(E->get());
		const Client &client = E->get();
		if (client.peer->get_status() != StreamPeerTCP::STATUS_CONNECTED || (client.replied && client.out_sent >= client.out.length())) {
			client.peer->disconnect_from_host();
			clients.erase(E);
		}
		E = next;
	}
	_check_waiting();
	_pump_input();
}

void Gdx::_poll_client(Client &p_client) {
	p_client.peer->poll();
	if (p_client.peer->get_status() != StreamPeerTCP::STATUS_CONNECTED) {
		return;
	}

	if (!p_client.requested) {
		const int available = p_client.peer->get_available_bytes();
		if (available > 0) {
			const uint32_t old_size = p_client.in.size();
			if (old_size + available > MAX_REQUEST_BYTES) {
				p_client.peer->disconnect_from_host();
				return;
			}
			p_client.in.resize(old_size + available);
			int received = 0;
			p_client.peer->get_partial_data(p_client.in.ptr() + old_size, available, received);
			p_client.in.resize(old_size + received);
		}
		if (!p_client.in.is_empty() && p_client.in[p_client.in.size() - 1] == '\n') {
			p_client.requested = true;
			const Variant parsed = JSON::parse_string(String::utf8((const char *)p_client.in.ptr(), p_client.in.size()));
			const Dictionary request = parsed.get_type() == Variant::DICTIONARY ? Dictionary(parsed) : Dictionary();
			// No answer without the key: other local programs learn nothing.
			if (!request.get("key", Variant()).is_string() || String(request["key"]) != key) {
				p_client.peer->disconnect_from_host();
				return;
			}
			const Variant args = request.get("args", Variant());
			_dispatch(p_client.id, request.get("cmd", ""), args.get_type() == Variant::DICTIONARY ? Dictionary(args) : Dictionary());
		}
	}

	if (p_client.replied && p_client.out_sent < p_client.out.length()) {
		int sent = 0;
		if (p_client.peer->put_partial_data((const uint8_t *)p_client.out.get_data() + p_client.out_sent, p_client.out.length() - p_client.out_sent, sent) != OK) {
			p_client.peer->disconnect_from_host();
			return;
		}
		p_client.out_sent += sent;
	}
}

void Gdx::_reply(uint64_t p_client, bool p_ok, const Variant &p_value) {
	for (Client &client : clients) {
		if (client.id == p_client && !client.replied) {
			Dictionary response;
			response["ok"] = p_ok;
			response[p_ok ? "result" : "error"] = p_value;
			client.out = (JSON::stringify(response, "", false) + "\n").utf8();
			client.replied = true;
			return;
		}
	}
}

void Gdx::_dispatch(uint64_t p_client, const String &p_cmd, const Dictionary &p_args) {
	if (p_cmd == "status") {
		_cmd_status(p_client);
	} else if (p_cmd == "tree") {
		_cmd_tree(p_client, p_args);
	} else if (p_cmd == "component") {
		_component(p_client, p_args);
	} else if (p_cmd == "inspect") {
		_cmd_inspect(p_client, p_args);
	} else if (p_cmd == "shot") {
		_cmd_shot(p_client, p_args);
	} else if (p_cmd == "events") {
		Dictionary result;
		result["last"] = record.get_last_id();
		result["events"] = record.since(p_args.get("since", 0));
		_ok(p_client, result);
	} else if (p_cmd == "wait") {
		_cmd_wait(p_client, p_args);
	} else if (p_cmd == "offers") {
		_cmd_offers(p_client);
	} else if (p_cmd == "open") {
		_cmd_open(p_client, p_args);
	} else if (p_cmd == "input") {
		_cmd_input(p_client, p_args);
	} else if (p_cmd == "state" || p_cmd == "probe" || p_cmd == "command") {
		_cmd_call(p_client, p_cmd, p_args);
	} else if (p_cmd == "quit") {
		// Same path as the window close button, so the game can save.
		SceneTree *tree = SceneTree::get_singleton();
		_ok(p_client, true);
		tree->get_root()->propagate_notification(Node::NOTIFICATION_WM_CLOSE_REQUEST);
		tree->quit();
	} else {
		_fail(p_client, vformat("unknown command: %s", p_cmd));
	}
}

///////////////////////// Finding nodes

bool Gdx::_is_shown(const Node *p_node) {
	if (const CanvasItem *item = Object::cast_to<CanvasItem>(p_node)) {
		return item->is_visible_in_tree();
	}
	const Window *window = Object::cast_to<Window>(p_node);
	return !window || window->is_visible();
}

String Gdx::_text_of(const Node *p_node) {
	bool valid = false;
	const Variant text = p_node->get(SNAME("text"), &valid);
	return valid && text.is_string() ? String(text) : String();
}

Node *Gdx::_locate(const Dictionary &p_target, Variant &r_error) {
	SceneTree *tree = SceneTree::get_singleton();
	const String path = p_target.get("path", "");
	if (!path.is_empty()) {
		// Relative paths start at the open scene.
		Node *from = path.begins_with("/") ? (Node *)tree->get_root() : tree->get_current_scene();
		Node *node = from ? from->get_node_or_null(NodePath(path)) : nullptr;
		if (!node) {
			r_error = vformat("node not found: %s", path);
		}
		return node;
	}

	const String id = p_target.get("id", "");
	const String text = p_target.get("text", "");
	const StringName class_name = p_target.get("class", "");
	if (id.is_empty() && text.is_empty()) {
		r_error = "the target needs id, path or text";
		return nullptr;
	}
	LocalVector<Node *> found;
	List<Node *> stack;
	stack.push_back(tree->get_root());
	while (!stack.is_empty()) {
		Node *node = stack.back()->get();
		stack.pop_back();
		if (!_is_shown(node)) {
			continue;
		}
		const bool match = id.is_empty()
				? _text_of(node).strip_edges() == text && (class_name.is_empty() || node->is_class(class_name))
				: String(node->get_meta(SNAME("gdx_id"), "")) == id;
		if (match) {
			found.push_back(node);
		}
		for (int i = node->get_child_count() - 1; i >= 0; i--) {
			stack.push_back(node->get_child(i));
		}
	}
	if (found.size() == 1) {
		return found[0];
	}
	const String name = id.is_empty() ? text : id;
	if (found.is_empty()) {
		r_error = vformat("nothing visible matches: %s", name);
		return nullptr;
	}
	Array candidates;
	for (Node *node : found) {
		candidates.push_back(String(node->get_path()));
	}
	Dictionary error;
	error["message"] = vformat("%d nodes match: %s", found.size(), name);
	error["candidates"] = candidates;
	r_error = error;
	return nullptr;
}

///////////////////////// Coordinates: pixels of the picture taken by `shot`

Size2 Gdx::_shot_size() {
	const Window *root = SceneTree::get_singleton()->get_root();
	// Not ViewportTexture::get_size(): for a window it applies the stretch twice.
	return (root->get_visible_rect().size * root->get_stretch_transform().get_scale()).round();
}

Vector2 Gdx::_window_to_shot(const Vector2 &p_point) {
	const Window *root = SceneTree::get_singleton()->get_root();
	const Rect2 visible = root->get_visible_rect();
	return (root->get_final_transform().affine_inverse().xform(p_point) - visible.position) * _shot_size() / visible.size;
}

Vector2 Gdx::_shot_to_window(const Vector2 &p_point) {
	const Window *root = SceneTree::get_singleton()->get_root();
	const Rect2 visible = root->get_visible_rect();
	return root->get_final_transform().xform(p_point * visible.size / _shot_size() + visible.position);
}

Rect2 Gdx::_shot_rect(const Control *p_control) {
	// CanvasItem::get_screen_transform() leaves out the window scale when popups are drawn in the same window.
	const Transform2D to_window = p_control->get_viewport()->get_screen_transform() * p_control->get_global_transform_with_canvas();
	const Rect2 in_window = to_window.xform(Rect2(Point2(), p_control->get_size()));
	const Vector2 begin = _window_to_shot(in_window.position);
	return Rect2(begin, _window_to_shot(in_window.get_end()) - begin);
}

Array Gdx::_to_array(const Rect2 &p_rect) {
	return Array({ p_rect.position.x, p_rect.position.y, p_rect.size.x, p_rect.size.y });
}

///////////////////////// Reading

void Gdx::_cmd_status(uint64_t p_client) {
	SceneTree *tree = SceneTree::get_singleton();
	const Node *scene = tree->get_current_scene();
	const Size2 size = _shot_size();
	Dictionary result;
	result["pid"] = OS::get_singleton()->get_process_id();
	result["ready"] = scene != nullptr;
	result["scene"] = scene ? scene->get_scene_file_path() : String();
	result["user_dir"] = OS::get_singleton()->get_user_data_dir();
	result["fps"] = Engine::get_singleton()->get_frames_per_second();
	result["frame"] = Engine::get_singleton()->get_process_frames();
	result["nodes"] = tree->get_node_count();
	result["size"] = Array({ size.x, size.y });
	result["last_event"] = record.get_last_id();
	_ok(p_client, result);
}

Dictionary Gdx::_describe(Node *p_node, int p_depth) {
	Dictionary row;
	row["path"] = String(p_node->get_path());
	row["depth"] = p_depth;
	row["class"] = p_node->get_class();
	const String id = p_node->get_meta(SNAME("gdx_id"), "");
	if (!id.is_empty()) {
		row["id"] = id;
	}
	const Ref<Script> script = p_node->get_script();
	if (script.is_valid() && !script->get_path().is_empty()) {
		row["script"] = script->get_path();
	}
	const String text = _text_of(p_node);
	if (!text.is_empty()) {
		row["text"] = text.substr(0, 80);
	}
	const CanvasItem *item = Object::cast_to<CanvasItem>(p_node);
	const bool shown = _is_shown(p_node);
	if (item && !shown) {
		row["hidden"] = item->is_visible() ? "parent" : "self";
	}
	if (Control *control = Object::cast_to<Control>(p_node)) {
		const Rect2 rect = _shot_rect(control);
		row["rect"] = _to_array(rect);
		row["instance"] = itos(int64_t(control->get_instance_id()));
		row["editable"] = gdx_edit_fields(control);
		for (Node *owner = control; owner; owner = owner->get_parent()) {
			if (!owner->get_scene_file_path().is_empty()) {
				row["scene"] = owner->get_scene_file_path();
				if (owner == control || control->get_owner() == owner) {
					row["sourceNode"] = String(owner->get_path_to(control));
				}
				break;
			}
		}
		if (shown && (rect.size.x < 1.0 || rect.size.y < 1.0)) {
			row["hidden"] = "zero";
		}
		const Size2 minimum = control->get_combined_minimum_size();
		row["min"] = Array({ minimum.x, minimum.y });
		if (control->is_clipping_contents()) {
			row["clip"] = true;
		}
		const BaseButton *button = Object::cast_to<BaseButton>(p_node);
		if (button && button->is_disabled()) {
			row["disabled"] = true;
		}
	}
	return row;
}

Dictionary Gdx::_changed_properties(const Object *p_object) {
	Dictionary out;
	List<PropertyInfo> list;
	p_object->get_property_list(&list);
	for (const PropertyInfo &info : list) {
		if (!(info.usage & PROPERTY_USAGE_STORAGE) || info.name == "script" || info.name.begins_with("theme_override_")) {
			continue;
		}
		const Variant value = p_object->get(info.name);
		bool known = false;
		const Variant original = ClassDB::class_get_default_property_value(p_object->get_class_name(), info.name, &known);
		if (!known || value != original) {
			out[info.name] = _plain(value);
		}
	}
	return out;
}

Dictionary Gdx::_look(Control *p_control) {
	Dictionary theme;
	List<ThemeDB::ThemeItemBind> items;
	ThemeDB::get_singleton()->get_class_items(p_control->get_class_name(), &items, true);
	for (const ThemeDB::ThemeItemBind &item : items) {
		if (item.external) {
			continue; // Belongs to another type.
		}
		const StringName &name = item.item_name;
		switch (item.data_type) {
			case Theme::DATA_TYPE_STYLEBOX: {
				const Ref<StyleBox> box = p_control->get_theme_stylebox(name);
				if (box.is_valid()) {
					Dictionary value;
					value["class"] = box->get_class();
					value["margin"] = Array({ box->get_margin(SIDE_LEFT), box->get_margin(SIDE_TOP), box->get_margin(SIDE_RIGHT), box->get_margin(SIDE_BOTTOM) });
					value["props"] = _changed_properties(box.ptr());
					theme[name] = value;
				}
			} break;
			case Theme::DATA_TYPE_FONT: {
				Ref<Font> font = p_control->get_theme_font(name);
				for (Ref<FontVariation> variation = font; variation.is_valid() && variation->get_base_font().is_valid(); variation = font) {
					font = variation->get_base_font();
				}
				theme[name] = font.is_valid() ? font->get_path() : String();
			} break;
			case Theme::DATA_TYPE_FONT_SIZE:
				theme[name] = p_control->get_theme_font_size(name);
				break;
			case Theme::DATA_TYPE_COLOR:
				theme[name] = _plain(p_control->get_theme_color(name));
				break;
			case Theme::DATA_TYPE_CONSTANT:
				theme[name] = p_control->get_theme_constant(name);
				break;
			default:
				break;
		}
	}
	Dictionary look;
	look["props"] = _changed_properties(p_control);
	look["theme"] = theme;
	look["rect"] = _to_array(p_control->get_global_rect());
	return look;
}

void Gdx::_cmd_tree(uint64_t p_client, const Dictionary &p_args) {
	Node *root = SceneTree::get_singleton()->get_root();
	if (p_args.has("target")) {
		Variant error;
		root = _locate(p_args["target"], error);
		if (!root) {
			_fail(p_client, error);
			return;
		}
	}
	const int max_depth = p_args.get("depth", -1);
	const int limit = p_args.get("limit", 500);
	const bool only_controls = p_args.get("controls", false);
	const bool only_visible = p_args.get("visible", false);
	const String match = String(p_args.get("match", "")).to_lower();

	Array rows;
	int total = 0;
	List<Pair<Node *, int>> stack;
	stack.push_back({ root, 0 });
	while (!stack.is_empty()) {
		const Pair<Node *, int> current = stack.back()->get();
		stack.pop_back();
		Node *node = current.first;
		if (only_visible && !_is_shown(node)) {
			continue; // Children of a hidden item are hidden too.
		}
		if (max_depth < 0 || current.second < max_depth) {
			for (int i = node->get_child_count() - 1; i >= 0; i--) {
				stack.push_back({ node->get_child(i), current.second + 1 });
			}
		}
		if (only_controls && !Object::cast_to<Control>(node)) {
			continue;
		}
		if (!match.is_empty() && !String(node->get_path()).to_lower().contains(match) && !_text_of(node).to_lower().contains(match) && !node->get_class().to_lower().contains(match)) {
			continue;
		}
		total++;
		if (rows.size() < limit) {
			Dictionary row = _describe(node, current.second);
			if (Control *control = p_args.get("look", false) ? Object::cast_to<Control>(node) : nullptr) {
				row["look"] = _look(control);
			}
			rows.push_back(row);
		}
	}
	Dictionary result;
	result["total"] = total;
	result["nodes"] = rows;
	_ok(p_client, result);
}

void Gdx::_cmd_inspect(uint64_t p_client, const Dictionary &p_args) {
	Variant error;
	Node *node = _locate(p_args.get("target", Dictionary()), error);
	if (!node) {
		_fail(p_client, error);
		return;
	}
	const Array wanted = p_args.get("props", Array());
	Dictionary props;
	if (wanted.is_empty()) {
		List<PropertyInfo> list;
		node->get_property_list(&list);
		for (const PropertyInfo &info : list) {
			if (info.usage & (PROPERTY_USAGE_STORAGE | PROPERTY_USAGE_EDITOR)) {
				props[info.name] = _plain(node->get(info.name));
			}
		}
	}
	for (const Variant &name : wanted) {
		bool valid = false;
		const Variant value = node->get(StringName(String(name)), &valid);
		if (!valid) {
			_fail(p_client, vformat("property not found: %s", String(name)));
			return;
		}
		props[name] = _plain(value);
	}
	Dictionary result = _describe(node, 0);
	result["props"] = props;
	_ok(p_client, result);
}

void Gdx::_cmd_shot(uint64_t p_client, const Dictionary &p_args) {
	const Ref<ViewportTexture> texture = SceneTree::get_singleton()->get_root()->get_texture();
	Ref<Image> image = texture.is_valid() && texture->get_width() > 0 ? texture->get_image() : Ref<Image>();
	if (image.is_null() || image->is_empty()) {
		_fail(p_client, "no picture: the game runs without rendering (headless)");
		return;
	}
	image->clear_mipmaps();
	image->convert(Image::FORMAT_RGBA8);

	Rect2i region(Point2i(), image->get_size());
	if (p_args.has("target")) {
		Variant error;
		const Control *control = Object::cast_to<Control>(_locate(p_args["target"], error));
		if (!control) {
			_fail(p_client, error.get_type() == Variant::NIL ? Variant("the target is not a control") : error);
			return;
		}
		region = region.intersection(Rect2i(_shot_rect(control)));
		if (!region.has_area()) {
			_fail(p_client, vformat("control is outside the screen: %s", String(control->get_path())));
			return;
		}
		image = image->get_region(region);
	}

	const String file = session_dir.path_join(vformat("shot-%d.png", ++shot_count));
	const Error err = image->save_png(file);
	if (err != OK) {
		_fail(p_client, vformat("cannot save the picture: %s (error %d)", file, err));
		return;
	}
	Dictionary result;
	result["file"] = file;
	result["rect"] = _to_array(region);
	_ok(p_client, result);
}

void Gdx::_cmd_wait(uint64_t p_client, const Dictionary &p_args) {
	Waiting entry;
	entry.client = p_client;
	entry.target = p_args.get("target", Dictionary());
	entry.gone = p_args.get("gone", false);
	entry.deadline_msec = OS::get_singleton()->get_ticks_msec() + uint64_t(MAX(0.0, double(p_args.get("timeout", 30.0))) * 1000.0);
	waiting.push_back(entry);
}

void Gdx::_check_waiting() {
	const uint64_t now = OS::get_singleton()->get_ticks_msec();
	for (List<Waiting>::Element *E = waiting.front(); E;) {
		List<Waiting>::Element *next = E->next();
		const Waiting &entry = E->get();
		Variant last = "no scene is open";
		bool shown = false;
		if (entry.target.is_empty()) {
			shown = SceneTree::get_singleton()->get_current_scene() != nullptr;
		} else if (const Node *node = _locate(entry.target, last)) {
			shown = _is_shown(node);
			last = shown ? "visible" : "hidden";
		}
		if (shown != entry.gone) {
			_ok(entry.client, true);
			waiting.erase(E);
		} else if (now >= entry.deadline_msec) {
			Dictionary error;
			error["message"] = "timeout";
			error["last"] = last;
			_fail(entry.client, error);
			waiting.erase(E);
		}
		E = next;
	}
}

///////////////////////// Acting

void Gdx::_cmd_open(uint64_t p_client, const Dictionary &p_args) {
	const String path = p_args.get("scene", "");
	if (!ResourceLoader::exists(path, "PackedScene")) {
		_fail(p_client, vformat("scene not found: %s", path));
		return;
	}
	const Error err = SceneTree::get_singleton()->change_scene_to_file(path);
	if (err != OK) {
		_fail(p_client, vformat("cannot open the scene: %s (error %d)", path, err));
		return;
	}
	Waiting entry; // The new scene is set at the end of the next frame.
	entry.client = p_client;
	entry.deadline_msec = OS::get_singleton()->get_ticks_msec() + 30000;
	waiting.push_back(entry);
}

void Gdx::_cmd_input(uint64_t p_client, const Dictionary &p_args) {
	const String kind = p_args.get("kind", "");
	const int frames = MAX(1, int(p_args.get("frames", 2)));
	List<QueuedInput> added;
	auto add = [&](const Ref<InputEvent> &p_event, int p_wait, ObjectID p_target = ObjectID()) {
		QueuedInput entry;
		entry.event = p_event;
		entry.wait_frames = p_wait;
		entry.target = p_target;
		entry.client = p_client;
		added.push_back(entry);
	};
	auto motion = [](const Vector2 &p_at, const Vector2 &p_from, bool p_held) {
		Ref<InputEventMouseMotion> event;
		event.instantiate();
		event->set_position(p_at);
		event->set_global_position(p_at);
		event->set_relative(p_at - p_from);
		if (p_held) {
			event->set_button_mask(MouseButtonMask::LEFT);
		}
		return event;
	};
	auto button = [](const Vector2 &p_at, bool p_pressed) {
		Ref<InputEventMouseButton> event;
		event.instantiate();
		event->set_position(p_at);
		event->set_global_position(p_at);
		event->set_button_index(MouseButton::LEFT);
		event->set_pressed(p_pressed);
		if (p_pressed) {
			event->set_button_mask(MouseButtonMask::LEFT);
		}
		return event;
	};

	if (kind == "tap" || kind == "drag") {
		Vector2 from(p_args.get("x", 0), p_args.get("y", 0));
		ObjectID target;
		if (p_args.has("target")) {
			Variant error;
			const Control *control = Object::cast_to<Control>(_locate(p_args["target"], error));
			if (!control) {
				_fail(p_client, error.get_type() == Variant::NIL ? Variant("the target is not a control") : error);
				return;
			}
			const BaseButton *base_button = Object::cast_to<BaseButton>(control);
			if (!control->is_visible_in_tree() || (base_button && base_button->is_disabled())) {
				_fail(p_client, vformat("%s: %s", control->is_visible_in_tree() ? "button is disabled" : "control is hidden", String(control->get_path())));
				return;
			}
			from = _shot_rect(control).get_center();
			target = control->get_instance_id();
		}
		if (!Rect2(Point2(), _shot_size()).has_point(from)) {
			_fail(p_client, vformat("point is outside the screen: %s", from));
			return;
		}
		const Vector2 start = _shot_to_window(from);
		add(motion(start, start, false), 0);
		add(button(start, true), 0, target); // Checked after the motion moved the hover.
		if (kind == "drag") {
			const Vector2 end = _shot_to_window(Vector2(p_args.get("to_x", 0), p_args.get("to_y", 0)));
			Vector2 last = start;
			for (int i = 1; i <= frames; i++) {
				const Vector2 at = start.lerp(end, real_t(i) / frames);
				add(motion(at, last, true), 1);
				last = at;
			}
			add(button(end, false), 1);
		} else {
			add(button(start, false), frames);
		}
	} else if (kind == "key") {
		const String name = p_args.get("name", "");
		const Key code = find_keycode(name);
		if (code == Key::NONE) {
			_fail(p_client, vformat("unknown key: %s", name));
			return;
		}
		for (const bool pressed : { true, false }) {
			Ref<InputEventKey> event = InputEventKey::create_reference(code);
			event->set_pressed(pressed);
			add(event, pressed ? 0 : frames);
		}
	} else if (kind == "action") {
		const StringName name = p_args.get("name", "");
		if (!InputMap::get_singleton()->has_action(name)) {
			_fail(p_client, vformat("unknown action: %s", name));
			return;
		}
		for (const bool pressed : { true, false }) {
			Ref<InputEventAction> event;
			event.instantiate();
			event->set_action(name);
			event->set_pressed(pressed);
			event->set_strength(pressed ? 1.0 : 0.0);
			add(event, pressed ? 0 : frames);
		}
	} else if (kind == "text") {
		const String text = p_args.get("text", "");
		for (int i = 0; i < text.length(); i++) {
			for (const bool pressed : { true, false }) {
				Ref<InputEventKey> event;
				event.instantiate();
				event->set_unicode(pressed ? text[i] : 0);
				event->set_pressed(pressed);
				add(event, 0);
			}
		}
	} else {
		_fail(p_client, vformat("unknown input: %s", kind));
		return;
	}
	add(Ref<InputEvent>(), 1); // Answer after the game had one frame to react.
	added.back()->get().last = true;
	for (const QueuedInput &entry : added) {
		input_queue.push_back(entry);
	}
}

void Gdx::_pump_input() {
	while (!input_queue.is_empty()) {
		QueuedInput &front = input_queue.front()->get();
		if (front.wait_frames > 0) {
			front.wait_frames--;
			return;
		}
		const QueuedInput entry = front;
		input_queue.pop_front();

		if (entry.target.is_valid()) {
			// The hovered control is the one the engine would click. Labels inside a button hover the button.
			const Control *target = ObjectDB::get_instance<Control>(entry.target);
			const Control *hovered = target && target->is_inside_tree() ? target->get_viewport()->gui_get_hovered_control() : nullptr;
			const bool reached = hovered && (hovered == target || target->is_ancestor_of(hovered) || (hovered->is_ancestor_of(target) && target->get_mouse_filter() != Control::MOUSE_FILTER_STOP));
			if (!reached) {
				Dictionary error;
				error["message"] = "the control does not receive the tap";
				error["covered_by"] = hovered ? Variant(String(hovered->get_path())) : Variant();
				_fail(entry.client, error);
				while (!input_queue.is_empty() && input_queue.front()->get().client == entry.client) {
					input_queue.pop_front();
				}
				continue;
			}
		}
		if (entry.event.is_valid()) {
			Input::get_singleton()->parse_input_event(entry.event);
			Input::get_singleton()->flush_buffered_events();
		}
		if (entry.last) {
			_ok(entry.client, true);
		}
	}
}

///////////////////////// Game contract

void Gdx::_register(const String &p_kind, const String &p_name, const Callable &p_callable, const Dictionary &p_schema, const String &p_description) {
	ERR_FAIL_COND_MSG(p_name.is_empty(), "The entry needs a name.");
	ERR_FAIL_COND_MSG(!p_callable.is_valid(), vformat("The callable is not valid: %s.", p_name));
	for (const KeyValue<Variant, Variant> &E : p_schema) {
		ERR_FAIL_COND_MSG(E.value.get_type() != Variant::INT || int(E.value) < 0 || int(E.value) >= Variant::VARIANT_MAX, vformat("The schema of %s needs a TYPE_* value for: %s.", p_name, E.key));
	}
	offers[p_kind][p_name] = { p_callable, p_schema, p_description };
}

void Gdx::register_state(const String &p_name, const Callable &p_callable, const Dictionary &p_schema, const String &p_description) {
	_register("state", p_name, p_callable, p_schema, p_description);
}

void Gdx::register_probe(const String &p_name, const Callable &p_callable, const Dictionary &p_schema, const String &p_description) {
	_register("probe", p_name, p_callable, p_schema, p_description);
}

void Gdx::register_command(const String &p_name, const Callable &p_callable, const Dictionary &p_schema, const String &p_description) {
	_register("command", p_name, p_callable, p_schema, p_description);
}

void Gdx::register_event(const String &p_name, const String &p_description) {
	events[p_name] = p_description;
}

void Gdx::emit_event(const String &p_name, const Variant &p_data) {
	ERR_FAIL_COND_MSG(!events.has(p_name), vformat("The event is not registered: %s.", p_name));
	Dictionary entry;
	entry["kind"] = "event";
	entry["name"] = p_name;
	entry["data"] = _plain(p_data);
	record.add(entry);
}

void Gdx::_cmd_offers(uint64_t p_client) {
	Array rows;
	for (const KeyValue<String, HashMap<String, Offer>> &kind : offers) {
		for (const KeyValue<String, Offer> &E : kind.value) {
			Dictionary args;
			for (const KeyValue<Variant, Variant> &arg : E.value.schema) {
				args[arg.key] = Variant::get_type_name(Variant::Type(int(arg.value)));
			}
			Dictionary row;
			row["kind"] = kind.key;
			row["name"] = E.key;
			row["args"] = args;
			row["description"] = E.value.description;
			rows.push_back(row);
		}
	}
	for (const KeyValue<String, String> &E : events) {
		Dictionary row;
		row["kind"] = "event";
		row["name"] = E.key;
		row["description"] = E.value;
		rows.push_back(row);
	}
	_ok(p_client, rows);
}

// A name ending with "?" in the schema is optional.
String Gdx::_check_args(const Dictionary &p_schema, Dictionary &r_args) {
	HashMap<String, Variant::Type> known;
	for (const KeyValue<Variant, Variant> &E : p_schema) {
		const String name = E.key;
		const bool optional = name.ends_with("?");
		known[name.trim_suffix("?")] = Variant::Type(int(E.value));
		if (!optional && !r_args.has(name)) {
			return vformat("missing argument: %s", name);
		}
	}
	Dictionary converted;
	for (const KeyValue<Variant, Variant> &E : r_args) {
		const Variant::Type *type = known.getptr(E.key);
		if (!type) {
			return vformat("unknown argument: %s", E.key);
		}
		Variant value = E.value;
		if (*type == Variant::INT && value.get_type() == Variant::FLOAT && double(value) == Math::floor(double(value))) {
			value = int64_t(double(value)); // JSON has one number type.
		} else if (*type == Variant::FLOAT && value.get_type() == Variant::INT) {
			value = double(value);
		}
		if (*type != Variant::NIL && value.get_type() != *type) {
			return vformat("argument %s needs %s, got %s", E.key, Variant::get_type_name(*type), Variant::get_type_name(value.get_type()));
		}
		converted[E.key] = value;
	}
	r_args = converted;
	return String();
}

void Gdx::_cmd_call(uint64_t p_client, const String &p_kind, const Dictionary &p_args) {
	const String name = p_args.get("name", "");
	const Offer *found = offers[p_kind].getptr(name);
	if (!found) {
		_fail(p_client, vformat("%s not registered: %s", p_kind, name));
		return;
	}
	const Offer offer = *found; // The call may register again.
	if (!offer.callable.is_valid()) {
		_fail(p_client, vformat("the object behind the %s is gone: %s", p_kind, name));
		return;
	}
	Dictionary args = p_args.get("args", Dictionary());
	const String wrong = _check_args(offer.schema, args);
	if (!wrong.is_empty()) {
		_fail(p_client, wrong);
		return;
	}
	const int64_t before = record.get_last_id();
	const Variant argument = args;
	const Variant *argptr = &argument;
	Variant value;
	Callable::CallError error;
	offer.callable.callp(&argptr, 1, value, error);
	if (error.error != Callable::CallError::CALL_OK) {
		_fail(p_client, Variant::get_callable_error_text(offer.callable, &argptr, 1, error));
		return;
	}
	_answer_value(p_client, value, before);
}

void Gdx::_answer_value(uint64_t p_client, const Variant &p_value, int64_t p_record_before) {
	Object *object = p_value.get_type() == Variant::OBJECT ? p_value.get_validated_object() : nullptr;
	if (object && object->is_class("GDScriptFunctionState")) {
		running[p_client] = p_value;
		object->connect(SNAME("completed"), callable_mp(this, &Gdx::_coroutine_done).bind(p_client, p_record_before), CONNECT_ONE_SHOT);
		return;
	}
	for (const Variant &value : record.since(p_record_before)) {
		const Dictionary entry = value;
		if (entry.get("type", Variant()) == Variant(Logger::error_type_string(Logger::ERR_SCRIPT))) {
			_fail(p_client, entry); // A script error ends the function early, so its value means nothing.
			return;
		}
	}
	_ok(p_client, _plain(p_value));
}

void Gdx::_coroutine_done(const Variant &p_value, uint64_t p_client, int64_t p_record_before) {
	running.erase(p_client);
	_answer_value(p_client, p_value, p_record_before);
}

///////////////////////// Values as JSON

Variant Gdx::_plain(const Variant &p_value, int p_depth) {
	switch (p_value.get_type()) {
		case Variant::NIL:
		case Variant::BOOL:
		case Variant::INT:
		case Variant::STRING:
			return p_value;
		case Variant::FLOAT:
			return Math::is_finite(double(p_value)) ? p_value : Variant(p_value.stringify());
		case Variant::OBJECT: {
			const Object *object = p_value.get_validated_object();
			if (!object) {
				return Variant();
			}
			if (const Node *node = Object::cast_to<Node>(object)) {
				return node->is_inside_tree() ? String(node->get_path()) : String(node->get_name());
			}
			const Resource *resource = Object::cast_to<Resource>(object);
			return resource && !resource->get_path().is_empty() ? resource->get_path() : vformat("<%s>", object->get_class());
		}
		case Variant::DICTIONARY: {
			const Dictionary source = p_value;
			if (p_depth >= MAX_VALUE_DEPTH) {
				return vformat("{... %d}", source.size());
			}
			Dictionary out;
			for (const KeyValue<Variant, Variant> &E : source) {
				if (out.size() >= MAX_VALUE_ITEMS) {
					out["..."] = source.size();
					break;
				}
				out[E.key.stringify()] = _plain(E.value, p_depth + 1);
			}
			return out;
		}
		default: {
			if (!p_value.is_array()) {
				return p_value.stringify();
			}
			const Array source = p_value;
			if (p_depth >= MAX_VALUE_DEPTH) {
				return vformat("[... %d]", source.size());
			}
			Array out;
			for (const Variant &item : source) {
				if (out.size() >= MAX_VALUE_ITEMS) {
					out.push_back(vformat("... %d", source.size()));
					break;
				}
				out.push_back(_plain(item, p_depth + 1));
			}
			return out;
		}
	}
}

void Gdx::_bind_methods() {
	ClassDB::bind_method(D_METHOD("register_state", "name", "callable", "schema", "description"), &Gdx::register_state, DEFVAL(Dictionary()), DEFVAL(String()));
	ClassDB::bind_method(D_METHOD("register_probe", "name", "callable", "schema", "description"), &Gdx::register_probe, DEFVAL(Dictionary()), DEFVAL(String()));
	ClassDB::bind_method(D_METHOD("register_command", "name", "callable", "schema", "description"), &Gdx::register_command, DEFVAL(Dictionary()), DEFVAL(String()));
	ClassDB::bind_method(D_METHOD("register_event", "name", "description"), &Gdx::register_event, DEFVAL(String()));
	ClassDB::bind_method(D_METHOD("emit_event", "name", "data"), &Gdx::emit_event, DEFVAL(Variant()));
}
