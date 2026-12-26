extends Node2D

var spatial_node := Node3D.new()
var buffer := PackedInt32Array()

func _notification(what: int) -> void:
	if what == NOTIFICATION_PREDELETE:
		spatial_node.free()

func measure(kind: int, n: int) -> Array:
	var data := PackedInt32Array()
	var total: int = 0
	var v := Vector2.ZERO
	var v3 := Vector3.ZERO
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
		5:
			for i in n:
				v3 += Vector3(1, 2, 3)
			total = int(v3.x + v3.y + v3.z)
		6:
			for i in n:
				spatial_node.position = Vector3(i, 1, 2)
				total += int(spatial_node.position.x)
	var elapsed := Time.get_ticks_usec() - start
	var delta := OS.get_static_memory_usage() - before
	return [elapsed, total, delta]

func measure_nodes(spatial: bool, count: int, passes: int) -> int:
	var two: Array[Node2D] = []
	var three: Array[Node3D] = []
	var src2 := PackedVector2Array()
	var src3 := PackedVector3Array()
	var dst2 := PackedVector2Array()
	var dst3 := PackedVector3Array()
	dst2.resize(count)
	dst3.resize(count)
	for i in count:
		if spatial:
			three.push_back(Node3D.new())
			src3.push_back(Vector3(i, -i, i + 1))
		else:
			two.push_back(Node2D.new())
			src2.push_back(Vector2(i, -i))
	var start := Time.get_ticks_usec()
	for iteration in passes:
		if spatial:
			for i in count:
				three[i].position = src3[i]
			for i in count:
				dst3[i] = three[i].position
		else:
			for i in count:
				two[i].position = src2[i]
			for i in count:
				dst2[i] = two[i].position
	var elapsed := Time.get_ticks_usec() - start
	for node in two:
		node.free()
	for node in three:
		node.free()
	if (spatial and dst3 != src3) or (not spatial and dst2 != src2):
		return -1
	return elapsed
