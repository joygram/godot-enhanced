// Run with a desktop Enhanced editor. Simulate the shortcut in a disposable game.
import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { setTimeout as delay } from "node:timers/promises";
import { activeSession, findEngine, list, request, sessionDir } from "../lib/session.mjs";

const base = fileURLToPath(new URL("./project/.godot/",import.meta.url));
mkdirSync(base,{recursive:true});
const project = mkdtempSync(join(base, "auto-"));
const cli = join(project, "test-cli.mjs");
const log = join(project,"opened.txt");
const mod = new URL("../lib/dashboard.mjs", import.meta.url).href;
const engine = findEngine();
const games = [];
function launch(extra = [], vars = {}) {
	const env = {...process.env, GDX_CLI:cli,GDX_AUTO:"1", ...vars};
	delete env.GDX_PORT_FILE;
	delete env.GDX_KEY;
	const child = spawn(engine,["--path",project,"--position","-4000,-4000","--audio-driver","Dummy",...extra],{env,stdio:"inherit"});
	games.push(child);
	return child;
}
async function waitFor(test, message) {
	for(let i=0;i<200;i++){
		if(await test()) return;
		await delay(100);
	}
	throw Error(message);
}
try {
	writeFileSync(join(project,"project.godot"),'config_version=5\n[application]\nrun/main_scene="res://scene.tscn"\n');
	writeFileSync(join(project,"scene.tscn"),'[gd_scene format=3]\n[ext_resource type="Script" path="res://main.gd" id="1"]\n[node name="Game" type="Node"]\nscript = ExtResource("1")\n[node name="Authored" type="Label" parent="."]\ntext = "Test"\n');
	writeFileSync(join(project,"main.gd"),`extends Node
func _ready():
	var target = Button.new()
	target.name = "Sample"
	target.text = "Sample"
	target.size = Vector2(240, 100)
	add_child(target)
	if Engine.has_singleton("Gdx"):
		Engine.get_singleton("Gdx").register_command("shortcut", _press)
		Engine.get_singleton("Gdx").register_command("click_pick", _click_pick)
		Engine.get_singleton("Gdx").register_command("pick", _press.bind(KEY_F11))
func _click_pick(_args):
	for down in [true,false]:
		var event = InputEventMouseButton.new()
		event.position = Vector2(40,40)
		event.button_index = MOUSE_BUTTON_LEFT
		event.pressed = down
		event.ctrl_pressed = true
		event.shift_pressed = true
		get_viewport().push_input(event,true)
	return true
func _press(_args, key=KEY_F12):
	if key == KEY_F11:
		var motion = InputEventMouseMotion.new()
		motion.position = Vector2(40, 40)
		get_viewport().push_input(motion, true)
		await get_tree().process_frame
	for down in [true, false]:
		for code in [KEY_CTRL, KEY_SHIFT, key]:
			var e = InputEventKey.new()
			e.keycode = code
			e.pressed = down
			Input.parse_input_event(e)
		await get_tree().process_frame
		await get_tree().process_frame
	return true
`);
	// Replace only the browser opener, never pop a real browser during CI.
	mkdirSync(join(project,"lib"));
	writeFileSync(join(project,"lib/dashboard.mjs"),"");
	writeFileSync(cli,`import {dashboard,followGame} from ${JSON.stringify(mod)};
import {appendFileSync} from "node:fs";
const flag = name => process.argv[process.argv.indexOf(name)+1];
const project = flag("--project"), session = flag("--session");
const board = await dashboard(project,session);
await followGame(board,project,session,Number(flag("--follow")),url=>appendFileSync(${JSON.stringify(log)},url+"\\n"));
`);
	const child = launch();
	await waitFor(async()=> (await list(project)).some(s=>s.pid===child.pid && s.ready),"automatic session missing");
	const name = await activeSession(project);
	assert.match(name,/^auto-/);
	assert.equal(existsSync(log),false);
	await request(project,name,"command",{name:"shortcut",args:{}});
	await waitFor(()=>existsSync(log),"first shortcut did not open dashboard");
	const url=readFileSync(log,"utf8").trim();
	assert.equal((await fetch(url)).status,200);
	const { origin, hash } = new URL(url);
	const post = (route, data) => fetch(origin + "/" + route, {
		method: "POST", headers: {origin, authorization: "Bearer " + hash.slice(1)}, body: JSON.stringify(data)
	});
	const tree = await (await post("components", {})).json();
	assert.equal(tree.image, null);
	const sample = tree.nodes.find(n => n.path.endsWith("/Sample"));
	assert.ok(sample.instance);
	const authored=tree.nodes.find(n=>n.path.endsWith("/Authored"));
	const edit=(n,op,extra={})=>post("edit",{id:tree.id,path:n.path,instance:n.instance,op,...extra});
	assert.equal((await edit(sample,"set",{field:"script",value:1})).status,400);
	assert.equal((await (await edit(sample,"set",{field:"width",value:123})).json()).saveable,false);
	assert.equal((await (await edit(sample,"undo")).json()).editable.width,0);
	assert.equal((await (await edit(authored,"set",{field:"font_size",value:25})).json()).editable.font_size,25);
	const review=await (await edit(authored,"review")).json();
	assert.ok(review.token,JSON.stringify(review));
	assert.equal((await edit(authored,"save",{token:review.token,confirm:true})).status,200);
	assert.match(readFileSync(join(project,"scene.tscn"),"utf8"),/theme_override_font_sizes\/font_size = 25/);
	await request(project,name,"command",{name:"pick",args:{}});
	const selection = await (await post("component",{id:tree.id,op:"selection"})).json();
	assert.equal(selection.path,sample.path);
	await request(project,name,"command",{name:"click_pick",args:{}});
	const click = await (await post("component",{id:tree.id,op:"selection"})).json();
	assert.equal(click.path,sample.path);
	assert.ok(click.serial>selection.serial);
	const component = (op, size) => post("component", {id:tree.id, path:sample.path, op, size});
	assert.equal((await component("font", 999)).status,400);
	assert.equal((await component("set")).status,400);
	assert.equal((await component("highlight")).status,400);
	assert.equal((await (await post("overlay",{enabled:true})).json()).overlay,true);
	assert.equal((await component("highlight")).status,200);
	assert.equal((await (await post("overlay",{enabled:false})).json()).overlay,false);
	assert.equal((await component("clear")).status,200);
	assert.equal((await (await component("font", 37)).json()).look.theme.font_size,37);
	await delay(3250);
	assert.equal((await (await component("read")).json()).look.theme.font_size,sample.look.theme.font_size);
	assert.equal((await component("fade")).status,200);
	await delay(850);
	assert.deepEqual((await (await component("read")).json()).look.props.modulate,sample.look.props.modulate);
	await assert.rejects(request(project,name,"component",{target:{path:sample.path},instance:"stale",op:"fade"}),/Component changed/);
	await request(project,name,"command",{name:"shortcut",args:{}});
	await waitFor(()=>readFileSync(log,"utf8").trim().split("\n").length===2,"second shortcut failed");
	assert.equal(readFileSync(log,"utf8").trim().split("\n")[1],url);
	const other=launch();
	await waitFor(async()=> (await list(project)).some(s=>s.pid===other.pid && s.ready),"second game missing");
	await assert.rejects(activeSession(project),/Choose --session/);
	for(const s of await list(project)) await request(project,s.name,"quit");
	await waitFor(()=>games.every(g=>g.exitCode!==null),"game did not quit");
	assert.equal(existsSync(join(sessionDir(project,name),"session.json")),false);
	await waitFor(async()=>fetch(url).then(()=>false,()=>true),"dashboard remained open");
	for (const [flags,env] of [[["--headless"],{}],[[],{GDX_AUTO:"0"}]]) {
		const excluded=launch([...flags,"--quit-after","10"],env);
		await waitFor(()=>excluded.exitCode!==null,"excluded session still running");
		assert.equal(excluded.exitCode,0);
		assert.deepEqual(await list(project),[]);
	}
	console.log("GDX_AUTO_SESSION_OK");
} finally {
	for (const child of games) if(child.exitCode===null) child.kill();
	rmSync(project,{recursive:true,force:true,maxRetries:5});
}
