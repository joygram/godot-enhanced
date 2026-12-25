extends SceneTree

var pre := 0
var post := 0

func _initialize():
    await process_frame
    var viewport := root.get_viewport_rid()
    RenderingServer.viewport_set_measure_render_time(viewport, true)
    RenderingServer.frame_pre_draw.connect(func(): pre = Time.get_ticks_usec())
    RenderingServer.frame_post_draw.connect(func(): post = Time.get_ticks_usec())
    print("DRIVER ", RenderingServer.get_current_rendering_driver_name(), " ", DisplayServer.window_get_vsync_mode(), " ", DisplayServer.screen_get_refresh_rate(), " ", Engine.max_fps, " ", RenderingServer.get_video_adapter_name())
    for key in OS.get_cmdline_user_args():
        var world = load("res://" + key + ".tscn").instantiate()
        root.add_child(world)
        var canvas := world as Node2D
        var spatial := world as Node3D
        var samples := PackedFloat64Array()
        samples.resize(360)
        await process_frame
        for i in range(-20, 60):
            var start := Time.get_ticks_usec()
            if canvas:
                canvas.rotation = i * 0.001
            else:
                spatial.rotation = Vector3(0, i * 0.001, 0)
            await process_frame
            var next := Time.get_ticks_usec()
            if start > pre or pre > post or post > next:
                quit(1)
                return
            if i >= 0:
                samples[i*6] = pre - start
                samples[i*6+1] = post - pre
                samples[i*6+2] = next - post
                samples[i*6+3] = RenderingServer.viewport_get_measured_render_time_cpu(viewport)
                samples[i*6+4] = RenderingServer.viewport_get_measured_render_time_gpu(viewport)
                samples[i*6+5] = RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME)
        var image := root.get_texture().get_image()
        var center := image.get_pixel(image.get_width() / 2, image.get_height() / 2)
        if absf(center.r - center.b) < 0.05:
            push_error("Missing " + key + " center " + str(center))
            quit(1)
            return
        for i in 60:
            print("SAMPLE ", key, " ", samples[i*6], " ", samples[i*6+1], " ", samples[i*6+2], " ", samples[i*6+3], " ", samples[i*6+4], " ", samples[i*6+5])
        world.free()
    print("MATRIX_RENDER_OK")
    quit()
