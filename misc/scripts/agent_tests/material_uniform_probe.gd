extends SceneTree

signal submitted_frame_drawn

func _initialize():
	run.call_deferred()

func texture(color: Color) -> ImageTexture:
	var image := Image.create(2, 2, false, Image.FORMAT_RGBA8)
	image.fill(color)
	return ImageTexture.create_from_image(image)

func run():
	assert(RenderingServer.get_rendering_device() != null)
	var rect := ColorRect.new()
	rect.size = root.size
	root.add_child(rect)
	var mat := ShaderMaterial.new()
	var shader := Shader.new()
	shader.code = """
		shader_type canvas_item;
		uniform sampler2D tex_a;
		uniform sampler2D tex_b;
		uniform float weight;
		void fragment() {
			COLOR = mix(texture(tex_a, UV), texture(tex_b, UV), weight);
		}
	"""
	mat.shader = shader
	rect.material = mat
	mat.set_shader_parameter("tex_a", texture(Color.RED))
	mat.set_shader_parameter("tex_b", texture(Color.GREEN))
	for expected in [Color.RED, Color.GREEN, Color.BLUE]:
		mat.set_shader_parameter("weight", 0.0 if expected == Color.RED else 1.0)
		if expected == Color.BLUE:
			mat.set_shader_parameter("tex_b", texture(Color.BLUE))
		RenderingServer.request_frame_drawn_callback(submitted_frame_drawn.emit)
		await submitted_frame_drawn
		var image := root.get_texture().get_image()
		var pixel := image.get_pixelv(image.get_size() / 2)
		if abs(pixel.r - expected.r) + abs(pixel.g - expected.g) + abs(pixel.b - expected.b) > 0.08:
			push_error("Expected %s, got %s" % [expected, pixel])
			quit(1)
			return
	rect.free()
	var doc := GLTFDocument.new()
	var source := MeshInstance3D.new()
	source.mesh = BoxMesh.new()
	var export_state := GLTFState.new()
	var err := doc.append_from_scene(source, export_state)
	assert(err == OK)
	var bytes := doc.generate_buffer(export_state)
	source.free()
	var imported := GLTFState.new()
	err = doc.append_from_buffer(bytes, "", imported)
	assert(err == OK)
	var scene := doc.generate_scene(imported)
	root.add_child(scene)
	var mesh := scene as MeshInstance3D
	if not mesh:
		mesh = scene.find_children("*", "MeshInstance3D", true, false)[0]
	assert(mesh.mesh.surface_get_array_index_len(0) == 36)
	var camera := Camera3D.new()
	camera.position.z = 2
	root.add_child(camera)
	var spatial := ShaderMaterial.new()
	var spatial_shader := Shader.new()
	spatial_shader.code = """
		shader_type spatial;
		render_mode unshaded;
		uniform sampler2D tex;
		void fragment() { ALBEDO = texture(tex, UV).rgb; }
	"""
	spatial.shader = spatial_shader
	mesh.material_override = spatial
	for expected in [Color.RED, Color.BLUE]:
		spatial.set_shader_parameter("tex", texture(expected))
		RenderingServer.request_frame_drawn_callback(submitted_frame_drawn.emit)
		await submitted_frame_drawn
		var image := root.get_texture().get_image()
		var pixel := image.get_pixelv(image.get_size() / 2)
		if abs(pixel.r - expected.r) + abs(pixel.g - expected.g) + abs(pixel.b - expected.b) > 0.08:
			push_error("Spatial expected %s, got %s" % [expected, pixel])
			quit(1)
			return
	print("MATERIAL_UNIFORMS_OK")
	quit()
