import assert from "node:assert/strict";
import test from "node:test";
import { summarize, motionDelta, partsFrom } from "../lib/components.mjs";
import { styles } from "../lib/styles.mjs";
import { mkdtempSync, rmSync, writeFileSync } from "node:fs";
import { join } from "node:path";

test("Only changed tracks from this capture count",()=>{
	const a={started:{press:1},sampled:{press:1}};
	assert.equal(motionDelta(a,a,["press"])[0].status,"unobserved");
	assert.equal(motionDelta({}, {started:{press:1}},["press"])[0].status,"started");
	assert.equal(motionDelta({},a,["press"])[0].status,"sampled");
});
test("Measured prompt constraints, clipping and CSS consumers",t=>{
	const dir=mkdtempSync("gdx-spec-");
	t.after(()=>rmSync(dir,{recursive:true,force:true}));
	const item={path:"/ok",role:"ConfirmButton",button:true,rect:[0,0,50,20],padding:[4,4,4,4],text:"Confirm",width:60,room:42,lineHeight:16};
	const layout={items:[item],viewport:[360,640],locale:"en",touchMin:0};
	const report=summarize([{screen:"menu",layout}]);
	assert.deepEqual(report.issues.map(i=>i.kind),["text width","text height"]);
	const path=join(dir,"report.json");
	writeFileSync(path,JSON.stringify(report));
	assert.match(partsFrom(path),/min width 68 min height 24/);
	assert.throws(()=>partsFrom(path,"unknown"));
	writeFileSync(join(dir,"skin.css"),".btn { --patch-rows: 2; --old: red; }");
	writeFileSync(join(dir,"ui.html"),'<link href="skin.css"><button class="btn">OK</button>');
	assert.deepEqual(styles(dir).sheets[0].unusedProperties,["--old"]);
});
