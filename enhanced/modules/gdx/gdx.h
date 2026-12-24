#pragma once

#include "core/input/input_event.h"
#include "core/io/logger.h"
#include "core/io/stream_peer_tcp.h"
#include "core/io/tcp_server.h"
#include "core/object/object.h"
#include "core/os/mutex.h"
#include "core/templates/hash_map.h"
#include "core/templates/list.h"

class CanvasItem;
class Control;
class Node;

// Numbered record of what happened: game events and errors. Clients ask for "everything after N".
class GdxRecord {
	static constexpr int MAX_ENTRIES = 1000;

	Mutex mutex;
	List<Dictionary> entries;
	int64_t last_id = 0;

public:
	void add(Dictionary p_entry);
	int64_t get_last_id();
	Array since(int64_t p_id);
};

// Copies errors and warnings into the record. OS owns it, so it may outlive Gdx.
class GdxLogger : public Logger {
public:
	virtual void logv(const char *p_format, va_list p_list, bool p_err) override _PRINTF_FORMAT_ATTRIBUTE_2_0 {}
	virtual void log_error(const char *p_function, const char *p_file, int p_line, const char *p_code, const char *p_rationale, bool p_editor_notify, ErrorType p_type, const Vector<Ref<ScriptBacktrace>> &p_script_backtraces) override;
};

// Local channel into a desktop development game. Design: patches/gdx-cli.md.
class Gdx : public Object {
	GDCLASS(Gdx, Object);

	static constexpr int MAX_REQUEST_BYTES = 1 << 20;
	static constexpr int MAX_VALUE_DEPTH = 6;
	static constexpr int MAX_VALUE_ITEMS = 1000;

	static inline Gdx *singleton = nullptr;

	struct Client {
		uint64_t id = 0;
		Ref<StreamPeerTCP> peer;
		LocalVector<uint8_t> in;
		CharString out;
		int out_sent = 0;
		bool requested = false;
		bool replied = false;
	};

	struct QueuedInput {
		Ref<InputEvent> event; // Null = only waits.
		int wait_frames = 0;
		ObjectID target; // The control that must receive this event.
		uint64_t client = 0;
		bool last = false; // Answers the client.
	};

	struct Waiting {
		uint64_t client = 0;
		Dictionary target; // Empty = a scene is open.
		bool gone = false;
		uint64_t deadline_msec = 0;
	};

	// What the game offers: state, probe and command entries.
	struct Offer {
		Callable callable;
		Dictionary schema;
		String description;
	};

	Ref<TCPServer> server;
	String key;
	String session_dir;
	String auto_manifest;
	bool dashboard_pressed = false;
	bool pick_pressed = false;
	bool consume_pick_release = false;
	uint64_t fade_duration = 700;
	int fade_position = -1;
	String picked_path;
	int64_t pick_serial = 0;
	RID highlight;
	RID highlight_canvas;
	ObjectID highlighted;
	Rect2 highlight_rect;
	void _update_highlight();
	uint64_t highlight_until = 0;
	ObjectID preview_id;
	uint64_t preview_start = 0;
	int old_font = -1;
	int preview_font = 0;
	float old_alpha = 1;
	float preview_alpha = 1;
	void _clear_preview();
	void _component(uint64_t p_client, const Dictionary &p_args);
	int64_t dashboard_pid = 0;
	void _open_dashboard();

	uint64_t last_client_id = 0;
	int64_t shot_count = 0;
	List<Client> clients;
	List<QueuedInput> input_queue;
	List<Waiting> waiting;
	HashMap<uint64_t, Variant> running; // Client -> awaiting function. Nothing else keeps it alive.
	HashMap<String, HashMap<String, Offer>> offers; // kind -> name -> offer
	HashMap<String, String> events; // name -> description

	static void _idle();
	void _poll();
	void _poll_client(Client &p_client);
	void _pump_input();
	void _check_waiting();

	void _reply(uint64_t p_client, bool p_ok, const Variant &p_value);
	void _ok(uint64_t p_client, const Variant &p_result) { _reply(p_client, true, p_result); }
	void _fail(uint64_t p_client, const Variant &p_error) { _reply(p_client, false, p_error); }

	void _dispatch(uint64_t p_client, const String &p_cmd, const Dictionary &p_args);
	void _cmd_status(uint64_t p_client);
	void _cmd_tree(uint64_t p_client, const Dictionary &p_args);
	void _cmd_inspect(uint64_t p_client, const Dictionary &p_args);
	void _cmd_shot(uint64_t p_client, const Dictionary &p_args);
	void _cmd_open(uint64_t p_client, const Dictionary &p_args);
	void _cmd_input(uint64_t p_client, const Dictionary &p_args);
	void _cmd_wait(uint64_t p_client, const Dictionary &p_args);
	void _cmd_offers(uint64_t p_client);
	void _cmd_call(uint64_t p_client, const String &p_kind, const Dictionary &p_args);

	// Answers with the value. A function that awaits is answered when it ends.
	void _answer_value(uint64_t p_client, const Variant &p_value, int64_t p_record_before);
	void _coroutine_done(const Variant &p_value, uint64_t p_client, int64_t p_record_before);

	void _register(const String &p_kind, const String &p_name, const Callable &p_callable, const Dictionary &p_schema, const String &p_description);
	static String _check_args(const Dictionary &p_schema, Dictionary &r_args);

	// {id} or {path} or {text, class}. Exactly one node, or null and the reason.
	static Node *_locate(const Dictionary &p_target, Variant &r_error);
	static bool _is_shown(const Node *p_node);
	static String _text_of(const Node *p_node);
	static Dictionary _describe(Node *p_node, int p_depth);
	// Changed properties and the theme values in effect, wherever they come from: theme, override or script.
	static Dictionary _look(Control *p_control);
	static Dictionary _changed_properties(const Object *p_object);

	static Size2 _shot_size();
	static Vector2 _window_to_shot(const Vector2 &p_point);
	static Vector2 _shot_to_window(const Vector2 &p_point);
	static Rect2 _shot_rect(const Control *p_control);
	static Array _to_array(const Rect2 &p_rect);
	static Variant _plain(const Variant &p_value, int p_depth = 0);

protected:
	static void _bind_methods();

public:
	static bool pick_click(const Ref<InputEventMouse> &p_event, class Viewport *p_viewport);
	static void start_if_requested();
	static void stop();

	void register_state(const String &p_name, const Callable &p_callable, const Dictionary &p_schema = Dictionary(), const String &p_description = String());
	void register_probe(const String &p_name, const Callable &p_callable, const Dictionary &p_schema = Dictionary(), const String &p_description = String());
	void register_command(const String &p_name, const Callable &p_callable, const Dictionary &p_schema = Dictionary(), const String &p_description = String());
	void register_event(const String &p_name, const String &p_description = String());
	void emit_event(const String &p_name, const Variant &p_data = Variant());
};
