extends SceneTree

const SIZE := 1024

func _initialize() -> void:
	var table: Dictionary[int, int] = {}
	var items: Array[int] = []
	for i in SIZE:
		table[i] = i + 1
		items.append(i)
	var actor := Node2D.new()
	var callback := Callable(actor, "get_position")
	var small: Dictionary[int, int] = {}
	for i in 32:
		small[i] = i
	for trial in 4:
		var start := Time.get_ticks_usec()
		var checksum := 0
		for repeat in 50:
			for key: int in table:
				checksum += table[key] - key
		if checksum != 50 * SIZE:
			quit(1)
			return
		if trial:
			print("GD_BIND dict 50 ", (Time.get_ticks_usec() - start) / 1000.0)
		start = Time.get_ticks_usec()
		checksum = 0
		for repeat in 500:
			var result := items + items
			checksum += result.size() + result[SIZE]
		if checksum != 500 * 2 * SIZE:
			quit(1)
			return
		if trial:
			print("GD_BIND concat 500 ", (Time.get_ticks_usec() - start) / 1000.0)
		start = Time.get_ticks_usec()
		checksum = 0
		for repeat in 50:
			for item: int in items:
				checksum += item
		if checksum != 50 * SIZE * (SIZE - 1) / 2:
			quit(1)
			return
		if trial:
			print("GD_BIND array 50 ", (Time.get_ticks_usec() - start) / 1000.0)

		start = Time.get_ticks_usec()
		checksum = 0
		for repeat in 100:
			for step in 300:
				actor.position = Vector2(step, repeat)
				var pos: Vector2 = callback.call()
				checksum += int(pos.x)
				if (step & 15) == 0:
					for key: int in small:
						checksum += small[key]
		if checksum != 100 * (44850 + 19 * 496):
			quit(1)
			return
		if trial:
			print("GD_BIND mixed 100 ", (Time.get_ticks_usec() - start) / 1000.0)
	actor.free()
	print("GD_BINDINGS_OK")
	quit()
