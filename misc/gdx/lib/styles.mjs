// Read-only review for static GDX imports. Dynamic classes need human review.
import { readdirSync, readFileSync } from "node:fs";
import { dirname, join, relative, resolve } from "node:path";
const matches = (s, re) => [...s.matchAll(re)].map(m=>m[1]);
export function styles(directory) {
	const files = [];
	function walk(dir) {
		for (const entry of readdirSync(dir,{withFileTypes:true})) {
			if (entry.name.startsWith(".") || entry.name==="node_modules") continue;
			const file = join(dir,entry.name);
			if (entry.isDirectory()) walk(file);
			else if (entry.isFile() && /\.(html?|css)$/i.test(file)) files.push(file);
		}
	}
	const root = resolve(directory);
	walk(root);
	const local = f => relative(root,f).replaceAll("\\","/");
	const read = file => readFileSync(file,"utf8").replace(/\/\*[\s\S]*?\*\//g,"");
	const pages = files.filter(f=>/\.html?$/i.test(f)).map(file=>{
		const text = read(file);
		const links = matches(text,/<link\b[^>]*\bhref\s*=\s*["']([^"'?#]+\.css)(?:[?#][^"']*)?["']/gi)
			.filter(href=>!/^([a-z]+:|\/\/)/i.test(href)).map(href=>resolve(dirname(file),href));
		return {file,text,links};
	});
	const missing = pages.flatMap(p=>p.links.filter(f=>!files.includes(f)).map(f=>({page:local(p.file),file:local(f)})));
	const sheets = files.filter(f=>/\.css$/i.test(f)).map(file=>{
		const css = read(file);
		const users = pages.filter(p=>p.links.includes(file));
		const html = users.map(p=>p.text).join("\n");
		const classes = new Set(matches(html,/\bclass\s*=\s*["']([^"']+)["']/gi).flatMap(s=>s.split(/\s+/)));
		const selectors = css.replace(/\{[^{}]*\}/g,"\n");
		const vars = new Set(matches(css+"\n"+html,/var\(\s*(--[\w-]+)/g));
		return {file:local(file),pages:users.map(p=>local(p.file)),
			unmatchedClasses:[...new Set(matches(selectors,/\.([a-zA-Z_][\w-]*)/g))].filter(c=>!classes.has(c)),
			unusedProperties:[...new Set(matches(css,/(--[\w-]+)\s*:/g))].filter(v=>!vars.has(v) && !["--patch-columns","--patch-rows","--patch-density"].includes(v))};
	});
	return {scope:"static HTML links only, review imports and dynamic references before removing",sheets,missing};
}
