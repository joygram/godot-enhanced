// Component planning must use measured controls, never invented roles or filler text.
import { existsSync, readFileSync, realpathSync, writeFileSync } from "node:fs";
import { basename, relative, resolve } from "node:path";
import { GdxError, sessionDir } from "./session.mjs";
import { auditLayout } from "./audit.mjs";
import { designStudio } from "./design.mjs";

const read = file => JSON.parse(readFileSync(file,"utf8").replace(/^\uFEFF/,""));
function requireValue(condition, message) {
	if (!condition) throw new GdxError("failed", message);
}
const schema = "gdx.ui.components.v1";

export function summarize(samples, rules = {}) {
	const groups = new Map(), issues = [];
	const screens = [];
	for (const {screen, layout} of samples) {
		const report = auditLayout(layout, rules);
		const {locale,viewport,measured} = report;
		screens.push({screen,locale,viewport,measured});
		issues.push(...report.issues.map(issue => ({screen,locale,...issue})));
		for (const item of layout.items) {
			const {role,kind,state,source,art,style,slice,padding,tint,fill,ink,font,rect,visibleRect,layoutPath,path} = item;
			const spec = {role,kind,state:state ?? (item.disabled ? "disabled" : "default"),source,art,style,slice,padding,tint,fill,ink,font};
			const key = JSON.stringify(spec);
			if (!groups.has(key)) groups.set(key,{...spec,uses:[]});
			const use = {screen,locale,path:layoutPath || path,rect,visibleRect};
			if (item.text) {
				const {width,room,lines,visibleLines,wrap,lineHeight} = item;
				Object.assign(use,{text:item.text,width,room,lines,visibleLines,wrap,lineHeight});
				if (!wrap && Number.isFinite(width) && Number.isFinite(room))
					use.minWidth = Math.ceil(width + rect[2] - room);
				if (lineHeight) use.minHeight = Math.ceil(lineHeight * (lines || 1) + padding[1] + padding[3]);
			}
			groups.get(key).uses.push(use);
		}
	}
	requireValue(groups.size, "No measured controls");
	return {schema,screens,components:[...groups.values()],issues};
}

export function partsFrom(file, match = "") {
	const report = read(file);
	requireValue(report.schema === schema, "Expected a GDX components report");
	const parts = [];
	for (const c of report.components) {
		if (match && !c.role.toLowerCase().includes(match.toLowerCase())) continue;
		if (!c.art && !c.fill && !c.style && !/button|panel|slot|frame|bar|tab/i.test(c.role)) continue;
		if (c.style === "StyleBoxEmpty") continue;
		const sizes = [...new Set(c.uses.map(u => u.rect.slice(2).map(Math.ceil).join("x")))];
		const height = Math.max(...c.uses.map(u => u.minHeight || 0));
		const width = Math.max(...c.uses.map(u => u.minWidth || 0));
		parts.push([c.role,c.state,sizes.join("/"),"padding "+c.padding.join("/"),
			c.slice && "slice "+c.slice.join("/"),width && "min width "+width,height && "min height "+height].filter(Boolean).join(" "));
	}
	requireValue(parts.length,"No matching surfaces. Check the measured screen or --match.");
	return [...new Set(parts)].join("; ");
}

async function observe(ask, actions, rules) {
	const offers = await ask("offers");
	const has = name => offers.some(o=>o.kind==="probe" && o.name===name);
	const name = has("ui.components") ? "ui.components" : "ui.layout";
	requireValue(has(name),"Install a GDX layout probe");
	for (const action of actions) requireValue(action.startsWith("ui.preview.") &&
		offers.some(o=>o.kind==="state" && o.name===action && !Object.keys(o.args ?? {}).length),
		"Not a registered preview state: "+action);
	const samples = [], pid = (await ask("status")).pid;
	for (const action of actions.length ? actions : [null]) {
		if (action) await ask("state",{name:action,args:{}});
		const layout = await ask("probe",{name,args:{}});
		requireValue((await ask("status")).pid === pid,"Game changed during capture");
		samples.push({screen:action || "current",layout});
	}
	return summarize(samples,rules);
}

export function motionDelta(before, after, expected) {
	const keys = new Set([...Object.keys(after.roles ?? {}),...Object.keys(after.started ?? {}),...expected]);
	return [...keys].map(role=>{
		const delta = field => (after[field]?.[role] ?? 0) - (before[field]?.[role] ?? 0);
		const started = delta("started"), finished = delta("finished"), sampled = delta("sampled");
		const status = started > 0 && sampled > 0 ? "sampled" : started > 0 ? "started" : "unobserved";
		return {role,started,sampled,finished,status,required:expected.includes(role)};
	});
}

export async function verify(project,session,ask,draft,rules,expected,apply) {
	const offers = await ask("offers");
	requireValue(offers.some(o=>o.kind==="state" && o.name==="ui.design"),"Start an isolated ui.design fixture");
	const motion = offers.some(o=>o.kind==="probe" && o.name==="ui.motion");
	requireValue(motion || !expected.length,"No ui.motion probe");
	const probe = () => motion ? ask("probe",{name:"ui.motion",args:{}}) : {};
	const pid = (await ask("status")).pid;
	let layout;
	const rich = offers.some(o=>o.kind==="probe" && o.name==="ui.components");
	const exercise = offers.some(o=>o.kind==="state" && o.name==="ui.exercise");
	const request = (cmd,args) => ask(cmd, rich && cmd==="probe" && args.name==="ui.layout" ? {...args,name:"ui.components"} : args);
	const studio = designStudio(project,request,async()=>{
		const {file} = await ask("shot");
		requireValue(relative(realpathSync(sessionDir(project,session)),realpathSync(file))===basename(file) && file.endsWith(".png"),"Invalid screenshot");
		return readFileSync(file);
	},rules,(_, sample)=>{ layout=sample; });
	requireValue(studio,"Configure gdx.design.json first");
	const config = await studio("list"), samples = [], checks = [];
	const before = await probe();
	let chosen;
	for (const screen of Object.keys(config.screens)) for (const locale of Object.keys(config.locales)) {
		const result = await studio("preview",{...draft,screen,locale});

		requireValue(layout.locale===locale && (await ask("status")).pid===pid,"Unexpected locale or session");
		samples.push({screen,layout});
		if (exercise && expected.length) {
			const response = await ask("state",{name:"ui.exercise",args:{screen,locale}});
			requireValue(response?.ok===true,"Motion exercise failed for "+screen);
		}
		checks.push({screen,locale,measured:result.measured,issues:result.issues});
		chosen = {id:result.id,token:result.token};
	}
	const report = summarize(samples,rules);
	const after = await probe();
	requireValue((await ask("status")).pid===pid,"Session changed during verification");
	report.checks = checks;
	report.motion = motion ? motionDelta(before,after,expected) : null;
	report.missingBindings = after.buttons?.missing || [];
	report.passed = !report.issues.length && !report.missingBindings.length &&
		!report.motion?.some(m=>m.required && m.status!=="sampled");
	report.applied = false;
	if (apply && report.passed) {
		await studio("apply",{...chosen,confirm:true});
		report.applied = true;
	}
	return report;
}

export async function command(project,session,ask,args,options) {
	const [kind,...actions] = args;
	const rules = options.rules ? read(options.rules) : {};
	if (options.out) {
		requireValue(options.out.endsWith(".json"),"Expected JSON output");
		requireValue(!existsSync(options.out),"Use a new output path");
	}
	let report;
	if (kind === "verify") {
		requireValue(actions.length===1 && !options.from,"Use ui verify DRAFT.json");
		report = await verify(project,session,ask,read(actions[0]),rules,options["expect-motion"],options.apply);
	} else if (options.from) {
		requireValue(!actions.length,"Do not mix snapshots and live actions");
		const input = read(options.from);
		const samples = input.items ? [{screen:"snapshot",layout:input}] :
			Object.entries(input).filter(([,layout])=>layout?.items?.length).map(([screen,layout])=>({screen,layout}));
		report = summarize(samples,rules);
	} else report = await observe(ask,actions,rules);
	if (report.issues.length || report.passed===false) process.exitCode=1;
	if (!options.out) return report;
	requireValue(options.out.endsWith(".json"),"Output must be a new JSON file");
	writeFileSync(resolve(options.out),JSON.stringify(report,null,2)+"\n",{flag:"wx"});
	return {file:options.out,screens:report.screens.length,components:report.components.length,
		issues:report.issues.length,passed:report.passed,applied:report.applied,motion:report.motion};
}
