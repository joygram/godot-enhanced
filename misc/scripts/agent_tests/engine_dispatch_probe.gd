extends SceneTree

signal pulse
signal wide(a, b, c, d, e, f, g, h)
signal small(a, b)
var hits := []
var seen := []

class Receiver extends Node:
	var remove: Node
	var mark := 0
	var notifications := 0

	func visit(log):
		log.append(self)
		if remove:
			remove.free()

	func _notification(what):
		if what == 9001:
			notifications += 1

func _initialize():
	run.call_deferred()

func record(i):
	hits.append(i)

func recurse():
	hits.append(-1)
	pulse.emit()

func run():
	var a := Receiver.new()
	var b := Receiver.new()
	var c := Receiver.new()
	for node in [a, b, c]:
		root.add_child(node)
		node.add_to_group(&"audit")
	a.remove = b
	call_group(&"audit", &"visit", seen)
	assert(seen == [a, c])
	seen.clear()
	call_group_flags(GROUP_CALL_REVERSE, &"audit", &"visit", seen)
	assert(seen == [c, a])
	set_group(&"audit", &"mark", 17)
	notify_group(&"audit", 9001)
	assert(a.mark == 17 and c.mark == 17 and a.notifications == 1 and c.notifications == 1)
	assert(get_nodes_in_group(&"audit") == [a, c])
	pulse.connect(recurse, CONNECT_ONE_SHOT)
	for i in 6:
		pulse.connect(func(): record(i))
	pulse.emit()
	assert(hits == [-1, 0, 1, 2, 3, 4, 5, 0, 1, 2, 3, 4, 5])
	seen.clear()
	wide.connect(func(a1,b1,c1,d,e,f,g,h,src): seen.append([a1,b1,c1,d,e,f,g,h,src]), CONNECT_APPEND_SOURCE_OBJECT)
	wide.emit(1,2,3,4,5,6,7,8)
	assert(seen == [[1,2,3,4,5,6,7,8,self]])
	seen.clear()
	var short_call := func(x,src): seen.append([x,src])
	small.connect(short_call.unbind(1), CONNECT_APPEND_SOURCE_OBJECT)
	small.connect(func(x,y,src): seen.append([x,y,src]), CONNECT_APPEND_SOURCE_OBJECT)
	small.connect(func(x,y,src): seen.append([src,x,y]), CONNECT_APPEND_SOURCE_OBJECT | CONNECT_DEFERRED)
	small.emit(4,5)
	await process_frame
	assert(seen == [[4,self],[4,5,self],[self,4,5]])
	var empty: Dictionary = {}
	for key in empty:
		assert(false)
	var keys := []
	var mixed: Dictionary = {1: 0, "two": 1, Vector2.ONE: 2}
	for key in mixed:
		keys.append(key)
	assert(keys == mixed.keys())
	print("ENGINE_DISPATCH_OK")
	quit()
