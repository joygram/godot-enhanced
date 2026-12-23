// 브라우저 안에서 실행. 그림에서 늘어나는 부품을 만들고, 그림 부품을 화면 크기로 굽는다. 부르는 쪽 = lib/art.mjs.
// 부품의 모양은 가정하지 않는다. 되풀이되는 구간만 띠로 삼아 늘리고, 기운 끝, 계단, 장식은 띠 밖에 그대로 둔다.
(() => {
	const KEY = [28, 48]; // 배경색과의 거리: 앞은 완전히 투명, 뒤부터 불투명.
	const FAINT = 24; // 이보다 옅은 것은 번진 자국이라 지운다.
	const STEP = 6; // 한 자리의 앞뒤로 이만큼 떨어진 두 줄을 견준다.
	const SHIFT = 1.5; // 윤곽이 이만큼 움직이면 곧은 변이 아니다.
	const ROUGH = 30; // 질감만으로 생기는 가장 큰 차이.
	const SCAR = 40; // 이보다 짧은 금과 흠집은 띠를 끊지 않는다.
	const LEAST = 24;// 띠의 가장 짧은 길이.
	const LONG = 240; // 띠의 가장 긴 길이. 더 긴 것은 잘라도 되풀이된다.
	const FADE = 8; // 이음매를 녹이는 길이.

	const load = async (url) => {
		const image = new Image();
		image.src = url;
		await image.decode();
		return image;
	};
	const median = (list) => list.sort((a, b) => a - b)[list.length >> 1];
	const middle = (colors) => [0, 1, 2, 3].map((i) => median(colors.map((color) => color[i])));
	// 투명할수록 색 차이는 보이지 않는다.
	const gap = (a, b) => Math.hypot(...[0, 1, 2].map((i) => (a[i] * a[3] - b[i] * b[3]) / 255)) + Math.abs(a[3] - b[3]) / 4;
	const mix = (a, b, part) => {
		const alpha = a[3] + (b[3] - a[3]) * part;
		if (alpha <= 0) return [0, 0, 0, 0];
		return [...[0, 1, 2].map((i) => (a[i] * a[3] * (1 - part) + b[i] * b[3] * part) / alpha), alpha];
	};

	class Pixels {
		constructor(width, height, data = new Uint8ClampedArray(width * height * 4)) { Object.assign(this, { width, height, data }); }
		static async open(url) {
			const image = await load(url);
			const canvas = new OffscreenCanvas(image.naturalWidth, image.naturalHeight);
			const context = canvas.getContext("2d");
			context.drawImage(image, 0, 0);
			return Pixels.of(context);
		}
		static of(context) {
			const { width, height } = context.canvas;
			return new Pixels(width, height, context.getImageData(0, 0, width, height).data);
		}
		has(x, y) { return x >= 0 && y >= 0 && x < this.width && y < this.height; }
		get(x, y) { const at = (y * this.width + x) * 4; return [this.data[at], this.data[at + 1], this.data[at + 2], this.data[at + 3]]; }
		set(x, y, color) { this.data.set(color.map(Math.round), (y * this.width + x) * 4); }
		turned() {
			const out = new Pixels(this.height, this.width);
			for (let y = 0; y < this.height; y++) for (let x = 0; x < this.width; x++) out.set(y, x, this.get(x, y));
			return out;
		}
		async png() {
			const canvas = new OffscreenCanvas(this.width, this.height);
			canvas.getContext("2d").putImageData(new ImageData(this.data, this.width, this.height), 0, 0);
			const bytes = new Uint8Array(await (await canvas.convertToBlob({ type: "image/png" })).arrayBuffer());
			let text = "";
			for (const byte of bytes) text += String.fromCharCode(byte);
			return btoa(text);
		}
	}

	// 가장자리에서 이어진 배경색만 투명하게. 부품 안쪽에 있는 같은 색은 이어지지 않으므로 남는다.
	function clear(image, color) {
		const [none, solid] = KEY, { width, height } = image;
		const seen = new Uint8Array(width * height), rest = [];
		for (let x = 0; x < width; x++) rest.push([x, 0], [x, height - 1]);
		for (let y = 0; y < height; y++) rest.push([0, y], [width - 1, y]);
		while (rest.length) {
			const [x, y] = rest.pop();
			if (!image.has(x, y) || seen[y * width + x]) continue;
			const found = image.get(x, y), distance = gap(found, color);
			if (distance >= solid) continue;
			seen[y * width + x] = 1;
			const alpha = Math.max(0, (distance - none) / (solid - none));
			image.set(x, y, alpha ? [...[0, 1, 2].map((i) => (found[i] - (1 - alpha) * color[i]) / alpha), alpha * found[3]] : [0, 0, 0, 0]);
			rest.push([x + 1, y], [x - 1, y], [x, y + 1], [x, y - 1]);
		}
	}

	// 세로줄마다 앞뒤로 떨어진 두 줄의 차이(list)와 윤곽의 움직임(shift).
	function changes(image) {
		const { width, height } = image;
		// 질감의 잔무늬는 녹이고 모양의 차이만 남긴다.
		const soft = new Float32Array(width * height * 4);
		for (let x = 0; x < width; x++) for (let y = 0; y < height; y++) {
			let count = 0;
			const at = (y * width + x) * 4;
			for (let dx = -3; dx <= 3; dx++) for (let dy = -1; dy <= 1; dy++) {
				if (!image.has(x + dx, y + dy)) continue;
				const from = ((y + dy) * width + x + dx) * 4, alpha = image.data[from + 3] / 255;
				for (let i = 0; i < 3; i++) soft[at + i] += image.data[from + i] * alpha;
				soft[at + 3] += alpha * 255;
				count++;
			}
			for (let i = 0; i < 4; i++) soft[at + i] /= count;
		}
		// 윤곽 = 투명과 불투명이 바뀌는 첫 자리와 끝 자리. 소수점까지 잰다.
		const outline = Array.from({ length: width }, (_, x) => {
			const alpha = (y) => (y < 0 || y >= height ? 0 : image.data[(y * width + x) * 4 + 3] / 255);
			let top = 0, bottom = height - 1;
			while (top < height && alpha(top) < 0.5) top++;
			while (bottom >= 0 && alpha(bottom) < 0.5) bottom--;
			return top > bottom ? null : [top - alpha(top - 1), bottom + alpha(bottom + 1)];
		});
		const most = Math.max(6, Math.round(height * 0.05));
		const list = Array.from({ length: width }, (_, x) => {
			const [a, b] = [x - STEP, x + STEP];
			if (a < 0 || b >= width || !outline[a] || !outline[b]) return Infinity;
			const rows = Array.from({ length: height }, (_, y) => {
				const [p, q] = [(y * width + a) * 4, (y * width + b) * 4];
				return Math.hypot(soft[p] - soft[q], soft[p + 1] - soft[q + 1], soft[p + 2] - soft[q + 2]) + Math.abs(soft[p + 3] - soft[q + 3]) / 4;
			}).sort((m, n) => n - m).slice(0, most);
			return rows.reduce((sum, value) => sum + value, 0) / most;
		});
		const shift = outline.map((_, x) => { const [a, b] = [outline[x - STEP], outline[x + STEP]]; return a && b ? Math.max(...[0, 1].map((i) => Math.abs(a[i] - b[i]))) : Infinity; });
		return { list, shift, outline };
	}

	// 되풀이되는 구간. 좌우가 같은 윤곽이면 구간도 같게 잡아, 늘어나도 장식이 제자리에 있게 한다.
	function bandsOf(image) {
		const { width } = image, { list, shift, outline } = changes(image);
		const known = list.filter(Number.isFinite).sort((a, b) => a - b);
		if (known.length < LEAST) return [];
		// 낮은 부품은 잔잔한 줄이 적어 보통 값이 테두리 선만큼 커진다. 질감은 이 한도를 넘지 않는다.
		const usual = known[Math.floor(known.length * 0.3)], limit = Math.min(Math.max(usual * 1.6, usual + 8), ROUGH);
		const runsOf = (mask) => {
			const runs = [];
			for (let x = 0, from = -1; x <= width; x++) {
				if (mask[x]) { if (from < 0) from = x; continue; }
				if (from >= 0) runs.push([from, x]);
				from = -1;
			}
			return runs;
		};
		// 줄마다 거칠어도 평균이 곧으면 곧은 변. 굽거나 기운 변은 되풀이하면 톱니가 된다.
		const straight = ([from, to]) => [0, 1].every((side) => {
			const third = Math.floor((to - from) / 3), mean = (start) => { let sum = 0; for (let x = start; x < start + third; x++) sum += outline[x][side]; return sum / third; };
			const [a, b, c] = [mean(from), mean(from + third), mean(to - third)];
			return Math.abs(a - c) <= SHIFT && Math.abs(b - (a + c) / 2) <= 1;
		});
		const even = outline.filter((line, x) => { const other = outline[width - 1 - x]; return !!line === !!other && (!line || [0, 1].every((side) => Math.abs(line[side] - other[side]) < 5)); }).length > width * 0.85;
		const mirrored = (mask) => mask.map((value, x) => value && mask[width - 1 - x]);
		// 금 간 돌처럼 조용한 구간이 없는 그림은 기준을 조금씩 풀어 가장 나은 구간을 찾는다.
		for (const [loose, sway] of [[1, 1], [1.5, 1], [2.2, 2], [3, 2]]) {
			let mask = list.map((value, x) => value <= limit * loose && shift[x] <= SHIFT * sway);
			// 같은 윤곽 안의 금이나 흠집은 질감이다.
			const runs = runsOf(mask);
			for (let i = 1; i < runs.length; i++) {
				const [from, to] = [runs[i - 1][1], runs[i][0]];
				if (to - from <= SCAR && Math.max(...list.slice(from, to)) < limit * loose * 2.5 && Math.max(...shift.slice(from, to)) <= SHIFT * 2 && straight([runs[i - 1][0], runs[i][1]])) mask.fill(true, from, to);
			}
			if (even && runsOf(mirrored(mask)).some(([from, to]) => to - from >= LEAST)) mask = mirrored(mask);
			const found = runsOf(mask).filter((run) => run[1] - run[0] >= LEAST && straight(run));
			// 한가운데의 짧은 구간은 변이 아니라 장식의 몸통이다.
			const kept = even ? found.filter(([from, to]) => found.some(([a, b]) => a === width - to && b === width - from) && !(from === width - to && to - from < width * 0.3)) : found;
			// 짧은 띠는 여러 번 되풀이되어 빗살로 보인다. 긴 띠가 있으면 그쪽만 늘린다.
			const longest = Math.max(0, ...kept.map(([from, to]) => to - from));
			const bands = kept.filter(([from, to]) => to - from >= longest * 0.4);
			if (bands.length && bands.reduce((sum, [from, to]) => sum + to - from, 0) >= width * 0.15) return bands;
		}
		return [];
	}

	// 띠마다 끝이 처음으로, 또 띠 뒤의 고정 구간으로 자연스럽게 이어지게 줄인다. 돌려준 띠 = 새 그림에서의 자리.
	function loop(image, bands) {
		const columns = [], places = [];
		let at = 0;
		const copy = (from, to) => { for (let x = from; x < to; x++) columns.push([x, x, 0]); };
		for (const [from, to] of bands) {
			const fade = Math.min(FADE, Math.floor((to - from) / 4));
			const start = from + fade, length = Math.min(LONG, to - fade - start);
			copy(at, start);
			places.push(columns.length);
			for (let t = 0; t < length; t++) {
				const last = t - (length - fade); // 띠의 끝은 띠의 바로 앞 모양으로 녹는다.
				columns.push(last < 0 ? [start + t, start + t, 0] : [start + t, start - fade + last, (last + 1) / (fade + 1)]);
			}
			places.push(columns.length);
			for (let t = 0; t < fade; t++) columns.push([start + t, to - fade + t, (t + 1) / (fade + 1)]);
			at = to;
		}
		copy(at, image.width);
		const out = new Pixels(columns.length, image.height);
		columns.forEach(([a, b, part], x) => { for (let y = 0; y < image.height; y++) out.set(x, y, part ? mix(image.get(a, y), image.get(b, y), part) : image.get(a, y)); });
		return [out, places];
	}

	// 글자와 아이콘을 놓을 안쪽 네모. 테두리의 두께가 아니라 바탕이 실제로 이어지는 자리로 잰다.
	function insideOf(image, columns) {
		const { width, height } = image;
		const spots = columns.length ? columns.flatMap(([from, to]) => Array.from({ length: to - from }, (_, i) => from + i)) : Array.from({ length: Math.round(width * 0.4) }, (_, i) => Math.round(width * 0.3) + i);
		const core = [];
		for (let y = Math.round(height * 0.4); y < height * 0.65; y++) for (const x of spots) if ((x + y) % 3 === 0) core.push(image.get(x, y));
		const color = middle(core);
		const calm = (x, y) => gap(image.get(x, y), color) < 60;
		const share = (list, test) => list.filter(test).length / list.length;
		const rows = Array.from({ length: height }, (_, y) => share(spots, (x) => calm(x, y)) > 0.7);
		const first = (list, from, step) => { let at = from; while (list[at]) at += step; return at; };
		const center = Math.round(height / 2);
		const [top, bottom] = rows[center] ? [first(rows, center, -1) + 1, first(rows, center, 1) - 1] : [0, height - 1];
		// 글자는 가운데 줄에 놓인다. 그 줄들에서 바탕이 이어지는 폭.
		const lines = Array.from({ length: height }, (_, y) => y).filter((y) => y >= top + (bottom - top) * 0.2 && y <= bottom - (bottom - top) * 0.2);
		const across = Array.from({ length: width }, (_, x) => share(lines, (y) => calm(x, y)) > 0.7);
		const middleOf = Math.round(width / 2);
		const [left, right] = across[middleOf] ? [first(across, middleOf, -1) + 1, first(across, middleOf, 1) - 1] : [0, width - 1];
		// 안쪽이라 부를 바탕이 없는 부품 (구분선, 고리 모양의 줄).
		const none = right - left < width * 0.3 || bottom - top < height * 0.3;
		return { color: color.slice(0, 3), inset: none ? [0, 0, 0, 0] : [left, top, width - 1 - right, height - 1 - bottom] };
	}

	// 그림의 한 자리 → 늘어나는 부품. cut, holes = 배경과 재질이 같아 색으로 가를 수 없을 때 짚어 주는 윤곽과 구멍.
	window.gdxPart = async (url, { at: [x0, y0, wide, tall], cut, holes = [], fill = "", whole = false }) => {
		const source = await load(url);
		if (x0 < 0 || y0 < 0 || x0 + wide > source.naturalWidth || y0 + tall > source.naturalHeight) throw new Error(`the place is outside of the picture, ${source.naturalWidth}x${source.naturalHeight}`);
		// 둘레에 1px 를 비워 두어 가장자리가 부드럽게 끝난다.
		const context = new OffscreenCanvas(wide + 2, tall + 2).getContext("2d");
		context.drawImage(source, x0, y0, wide, tall, 1, 1, wide, tall);
		const trace = (points, mode) => {
			context.globalCompositeOperation = mode;
			context.beginPath();
			points.forEach(([x, y]) => context.lineTo(x - x0 + 1, y - y0 + 1));
			context.closePath();
			context.fill();
		};
		if (cut) trace(cut, "destination-in");
		context.fillStyle = fill || "#000";
		holes.forEach((hole) => trace(hole, fill ? "source-atop" : "destination-out"));
		const image = Pixels.of(context);
		const ground = cut ? [0, 0, 0, 0] : (await Pixels.open(url)).get(0, 0);
		if (ground[3] >= 32) {
			for (let y = 0; y < tall + 2; y++) for (let x = 0; x < wide + 2; x++) if (!x || !y || x > wide || y > tall) image.set(x, y, ground);
			clear(image, ground);
		}
		for (let i = 3; i < image.data.length; i += 4) if (image.data[i] < FAINT) image.data[i] = 0;

		const turned = image.turned();
		const bands = whole ? [[], []] : [bandsOf(image), bandsOf(turned)];
		const inside = insideOf(image, bands[0]);
		const [step, columns] = loop(image, bands[0]);
		const [last, rows] = loop(step.turned(), bands[1]);
		const part = last.turned();
		return { size: [part.width, part.height], natural: [image.width, image.height], columns, rows, inside: inside.color, inset: inside.inset, png: await part.png() };
	};

	// 부품판 한 장 → 부품마다의 자리. 바탕은 투명하거나 한 색이다. 순서 = 위에서 아래, 왼쪽에서 오른쪽.
	window.gdxSplit = async (url) => {
		const picture = await Pixels.open(url);
		const { width, height } = picture;
		const rim = [];
		for (let x = 0; x < width; x++) rim.push(picture.get(x, 0), picture.get(x, height - 1));
		for (let y = 0; y < height; y++) rim.push(picture.get(0, y), picture.get(width - 1, y));
		const ground = middle(rim);
		if (rim.filter((color) => gap(color, ground) < KEY[1]).length < rim.length * 0.95) throw new Error("the background is not one plain color. This is for sheets of parts (gdx ui prompt parts). For other pictures use gdx ui zoom and gdx ui part");
		const empty = ground[3] < 32;
		const solid = new Uint8Array(width * height);
		for (let y = 0; y < height; y++) for (let x = 0; x < width; x++) {
			const color = picture.get(x, y);
			solid[y * width + x] = empty ? color[3] > 100 : gap(color, ground) > KEY[1];
		}
		const seen = new Uint8Array(width * height), spots = [];
		for (let start = 0; start < solid.length; start++) {
			if (!solid[start] || seen[start]) continue;
			const rest = [start];
			let [left, top, right, bottom, count] = [width, height, 0, 0, 0];
			seen[start] = 1;
			while (rest.length) {
				const at = rest.pop(), x = at % width, y = (at - x) / width;
				[left, top, right, bottom, count] = [Math.min(left, x), Math.min(top, y), Math.max(right, x), Math.max(bottom, y), count + 1];
				for (let dy = -2; dy <= 2; dy++) for (let dx = -2; dx <= 2; dx++) {
					const [nx, ny] = [x + dx, y + dy], next = ny * width + nx;
					if (nx < 0 || ny < 0 || nx >= width || ny >= height || !solid[next] || seen[next]) continue;
					seen[next] = 1;
					rest.push(next);
				}
			}
			if (count >= 200 && right - left >= 16) spots.push([left, top, right - left + 1, bottom - top + 1]);
		}
		// 빈 테두리 안에 떨어져 있는 조각은 그 테두리의 것이다.
		const own = spots.filter((spot) => !spots.some((other) => other !== spot && other[0] <= spot[0] && other[1] <= spot[1] && other[0] + other[2] >= spot[0] + spot[2] && other[1] + other[3] >= spot[1] + spot[3]));
		const rows = [];
		for (const spot of own.sort((a, b) => a[1] + a[3] / 2 - b[1] - b[3] / 2)) {
			const row = rows.at(-1), center = spot[1] + spot[3] / 2;
			if (row && center < row.end) { row.items.push(spot); } else rows.push({ items: [spot], end: spot[1] + spot[3] });
		}
		return rows.flatMap((row) => row.items.sort((a, b) => a[0] - b[0]));
	};

	// 눈금자를 붙여 확대한 그림. 에이전트가 자리를 숫자로 읽는다.
	window.gdxZoom = async (url, [x, y, width, height], zoom) => {
		const image = await load(url);
		const pad = 26, step = zoom >= 6 ? 5 : zoom >= 3 ? 10 : 20;
		const canvas = document.createElement("canvas");
		Object.assign(canvas, { width: width * zoom + pad, height: height * zoom + pad });
		const context = canvas.getContext("2d");
		context.fillStyle = "#000";
		context.fillRect(0, 0, canvas.width, canvas.height);
		context.imageSmoothingEnabled = false;
		context.drawImage(image, x, y, width, height, pad, pad, width * zoom, height * zoom);
		context.font = "10px sans-serif";
		for (const [from, size, line] of [[x, width, 0], [y, height, 1]]) for (let at = Math.ceil(from / step) * step; at < from + size; at += step) {
			const spot = pad + (at - from) * zoom, big = at % (step * 2) === 0;
			context.fillStyle = big ? "rgba(255,0,255,0.45)" : "rgba(255,0,255,0.2)";
			if (line) context.fillRect(pad, spot, width * zoom, 1); else context.fillRect(spot, pad, 1, height * zoom);
			context.fillStyle = "#fff";
			if (big) context.fillText(at, line ? 1 : spot - 8, line ? spot + 4 : 16);
		}
		document.body.replaceChildren(canvas);
		canvas.style.display = "block";
		return [canvas.width, canvas.height];
	};

	// 그림 부품 하나를 화면에 놓일 크기로 그린다. 돌려준 크기만큼 찍는다.
	window.gdxBake = async (item) => {
		const image = await load(item.url);
		const natural = [image.naturalWidth, image.naturalHeight];
		document.body.replaceChildren();
		const element = document.createElement("div");
		let size = item.size;
		if (item.kind === "frame") {
			const [left, top, right, bottom] = item.width;
			const words = item.slice.split(" ").filter((word) => word !== "fill");
			const [t, r = t, b = t, l = r] = words;
			const slice = [l, t, r, b].map((word, i) => (word.endsWith("%") ? parseFloat(word) / 100 * natural[i % 2] : Number(word)));
			const zoom = (pairs) => { const [width, cut] = pairs.find(([, cut]) => cut > 0) ?? [1, 1]; return width / cut; };
			const span = [zoom([[top, slice[1]], [bottom, slice[3]]]) * (natural[0] - slice[0] - slice[2]), zoom([[left, slice[0]], [right, slice[2]]]) * (natural[1] - slice[1] - slice[3])];
			if (Math.min(...span) <= 0) throw new Error(`${item.url}: border-image-slice leaves nothing between the corners`);
			size = [left + right + Math.max(1, Math.round(span[0])), top + bottom + Math.max(1, Math.round(span[1]))];
			element.style.cssText = `box-sizing:border-box;border:solid transparent;border-width:${top}px ${right}px ${bottom}px ${left}px;border-image:url("${item.url}") ${item.slice} / ${top}px ${right}px ${bottom}px ${left}px stretch`;
		} else {
			element.style.cssText = `background:url("${item.url}") center / ${!item.fit || item.fit === "fill" ? "100% 100%" : item.fit} no-repeat`;
		}
		Object.assign(element.style, { position: "absolute", left: 0, top: 0, width: `${size[0]}px`, height: `${size[1]}px` });
		document.body.append(element);
		return size;
	};

	window.gdxWidth = async (url) => (await load(url)).naturalWidth;
	window.gdxShow = async (html) => {
		document.body.innerHTML = html;
		// 테두리와 배경 그림까지 읽힌 뒤에 찍는다.
		await Promise.all([...document.querySelectorAll("[data-art]")].flatMap((element) => element.dataset.art.split(" ").map(load)));
		await window.gdxPatch.settle();
		const { width, height } = document.body.firstElementChild.getBoundingClientRect();
		return [Math.ceil(width), Math.ceil(height)];
	};
})();
