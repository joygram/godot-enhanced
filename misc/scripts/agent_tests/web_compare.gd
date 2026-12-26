extends Node2D

var buffer := PackedInt32Array()

func measure(kind: int, n: int) -> Array:
	var data := PackedInt32Array()
	var total: int = 0
	var v := Vector2.ZERO
	if kind == 4 and buffer.size() != n:
		buffer.resize(n)
	var before := OS.get_static_memory_usage()
	var start := Time.get_ticks_usec()
	match kind:
		0:
			for i in n:
				total += i & 255
		1:
			for i in n:
				v += Vector2(1, 2)
			total = int(v.x + v.y)
		2:
			for i in n:
				position = Vector2(i, 1)
				total += int(position.x)
		3:
			data.resize(n)
			for i in n:
				data[i] = i
			for i in n:
				total += data[i]
		4:
			for i in n:
				buffer[i] = i
			for i in n:
				total += buffer[i]
	var elapsed := Time.get_ticks_usec() - start
	var delta := OS.get_static_memory_usage() - before
	return [elapsed, total, delta]
