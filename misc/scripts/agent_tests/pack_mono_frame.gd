extends SceneTree

# Run from a scratch project containing FrameTest.cs and main.tscn.
func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 2:
		push_error("Expected publish directory and output PCK path")
		quit(1)
		return
	for required in ["FrameTest.dll", "godotEnhancedSharp.dll", ".dotnet-publish-manifest"]:
		if not FileAccess.file_exists(args[0].path_join(required)):
			push_error("Missing " + required)
			quit(1)
			return
	var pack := PCKPacker.new()
	var err := pack.pck_start(args[1])
	for file in ["project.godot", "main.tscn", "FrameTest.cs"]:
		if err == OK:
			err = pack.add_file("res://" + file, "res://" + file)
	if err == OK and FileAccess.file_exists("res://web_compare.gd"):
		err = pack.add_file("res://web_compare.gd", "res://web_compare.gd")
	for file in DirAccess.get_files_at(args[0]):
		if err == OK and (file.ends_with(".dll") or file == ".dotnet-publish-manifest"):
			err = pack.add_file("res://.godot/mono/publish/wasm32/" + file, args[0].path_join(file))
	if err == OK:
		err = pack.add_file_from_buffer("res://.godot/global_script_class_cache.cfg", "list=[]\n".to_utf8_buffer())
	if err == OK:
		err = pack.flush()
	if err != OK:
		push_error(error_string(err))
	quit(int(err != OK))
