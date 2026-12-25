extends SceneTree

const SIZE := 1024

func _initialize() -> void:
	var table: Dictionary[int, int] = {}
	var items: Array[int] = []
	for i in SIZE:
		table[i] = i + 1
		items.append(i)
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
	print("GD_BINDINGS_OK")
	quit()
