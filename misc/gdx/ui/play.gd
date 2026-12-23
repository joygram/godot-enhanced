# 수입한 화면을 직접 켜서 만져 보는 창. gdx ui play 가 실행한다.
extends SceneTree

const KO := {
	"replay": "등장 다시 보기", "design": "누르는 동안 시안 보기", "pressed": "누름: %s", "measured": "요소 %d개, 자리 결손 %d건",
	"hint": "화면 안의 버튼을 누르고, 목록을 밀어 보세요",
}
const EN := {
	"replay": "Replay entrance", "design": "Hold to see the design", "pressed": "Pressed: %s", "measured": "%d elements, %d defects",
	"hint": "Press the buttons and drag the lists on the screen",
}
const SIDE := 240

var _text := KO if OS.get_locale_language() == "ko" else EN
var _items: Array = []
var _item := 0
var _size := 0
var _view: SubViewport
var _stage: SubViewportContainer
var _design: TextureRect
var _status: Label
var _measured: Label
var _sizes: HBoxContainer


func _initialize() -> void:
	_items = JSON.parse_string(FileAccess.get_file_as_string(OS.get_cmdline_user_args()[0]))
	_build.call_deferred()


func _build() -> void:
	root.title = "gdx ui play"
	root.content_scale_mode = Window.CONTENT_SCALE_MODE_DISABLED
	root.min_size = Vector2i(720, 520)
	var back := ColorRect.new()
	back.color = Color("23262d")
	back.set_anchors_preset(Control.PRESET_FULL_RECT)
	root.add_child(back)
	current_scene = back # gdx run 이 기다리는 씬.
	Input.emulate_touch_from_mouse = true # 목록을 전화처럼 끌어서 민다.

	var side := VBoxContainer.new()
	side.position = Vector2(16, 16)
	side.custom_minimum_size.x = SIDE - 32
	side.add_theme_constant_override("separation", 8)
	back.add_child(side)
	var group := ButtonGroup.new()
	for i in _items.size():
		_button(side, _items[i].title, _open.bind(i), group).button_pressed = i == 0
	side.add_child(HSeparator.new())
	_sizes = HBoxContainer.new()
	side.add_child(_sizes)
	_button(side, _text.replay, _show_screen)
	var compare := _button(side, _text.design, Callable())
	compare.button_down.connect(func() -> void: _design.show())
	compare.button_up.connect(func() -> void: _design.hide())
	side.add_child(HSeparator.new())
	_measured = _label(side)
	_status = _label(side)

	_stage = SubViewportContainer.new()
	_stage.stretch = true
	back.add_child(_stage)
	_view = SubViewport.new()
	_view.size_2d_override_stretch = true
	_stage.add_child(_view)
	_design = TextureRect.new()
	_design.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	_design.mouse_filter = Control.MOUSE_FILTER_IGNORE
	_design.hide()
	back.add_child(_design)
	root.size_changed.connect(_fit)
	_open(0)


func _button(parent: Node, text: String, action: Callable, group: ButtonGroup = null) -> Button:
	var button := Button.new()
	button.text = text
	button.custom_minimum_size.y = 40
	button.toggle_mode = group != null
	button.button_group = group
	if action.is_valid():
		button.pressed.connect(action)
	parent.add_child(button)
	return button


func _label(parent: Node) -> Label:
	var label := Label.new()
	label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	label.custom_minimum_size.x = SIDE - 32
	parent.add_child(label)
	return label


func _open(index: int) -> void:
	_item = index
	_size = mini(_size, _items[index].pictures.size() - 1)
	for old in _sizes.get_children():
		old.queue_free()
	var group := ButtonGroup.new()
	for i: int in _items[index].pictures.size():
		var button := _button(_sizes, str(_items[index].pictures[i].size), func() -> void:
			_size = i
			_show_screen(), group)
		button.add_theme_font_size_override("font_size", 12)
		button.button_pressed = i == _size
	_measured.text = _text.measured % [_items[index].elements, _items[index].defects.size()]
	_show_screen()


func _show_screen() -> void:
	for old in _view.get_children():
		_view.remove_child(old)
		old.queue_free()
	var screen := (load(_items[_item].scene) as PackedScene).instantiate()
	for button: Button in screen.find_children("*", "Button", true, false):
		button.pressed.connect(func() -> void: _status.text = _text.pressed % button.get_meta("gdx_id", button.name))
	_status.text = _text.hint
	_design.texture = ImageTexture.create_from_image(Image.load_from_file(_items[_item].pictures[_size].design))
	_fit()
	_view.add_child(screen)


# 창에 맞춰 키우되 비율은 그대로. 글자와 도형은 그 배율로 다시 그려져 흐려지지 않는다.
func _fit() -> void:
	var part := str(_items[_item].pictures[_size].size).split("x")
	var screen := Vector2(int(part[0]), int(part[1]))
	var room := Vector2(root.size) - Vector2(SIDE + 32, 32)
	var zoom := minf(room.x / screen.x, room.y / screen.y)
	_stage.size = (screen * zoom).floor()
	_stage.position = (Vector2(SIDE + 16, 16) + (room - _stage.size) / 2.0).floor()
	_view.size_2d_override = Vector2i(screen)
	_design.position = _stage.position
	_design.size = _stage.size
