// 시안을 브라우저에서 볼 때 늘어나는 부품을 그린다. 엔진의 SurfaceFrame 과 같은 규칙. 시안은 이 파일을 script 로 읽는다.
// 부품 = border-image-source: url(그림); --patch-columns, --patch-rows: 늘어나는 띠 "시작 끝 시작 끝" (그림 px);
//        --patch-density: 화면 1px 에 드는 그림 px. 이 값이 있는 요소가 부품이다.
(() => {
	for (const name of ["--patch-columns", "--patch-rows", "--patch-density"]) CSS.registerProperty({ name, syntax: "*", inherits: false });
	const sheet = document.createElement("style");
	sheet.textContent = `.gdx-patch { position: absolute; inset: 0; width: 100%; height: 100%; z-index: -1; pointer-events: none; }
:where(.gdx-patched) { position: relative; isolation: isolate; }`;
	document.head.append(sheet);

	const numbers = (text) => (text.match(/[\d.]+/g) ?? []).map(Number);
	// 고정 구간과 늘어나는 띠 → 그릴 조각 [화면 시작, 화면 끝, 그림 시작, 그림 끝].
	const spans = (bands, source, length, density) => {
		const pieces = [];
		let at = 0;
		for (let i = 0; i + 1 < bands.length; i += 2) {
			pieces.push([at, bands[i], false], [bands[i], bands[i + 1], true]);
			at = bands[i + 1];
		}
		pieces.push([at, source, false]);
		const sum = (kind) => pieces.filter((piece) => piece[2] === kind).reduce((total, [from, to]) => total + to - from, 0) / density;
		const fixed = sum(false), loose = sum(true);
		if (!loose) return [[0, length, 0, source]];
		const fit = Math.min(1, length / fixed), rest = Math.max(0, length - fixed * fit);
		let spot = 0;
		return pieces.flatMap(([from, to, band]) => {
			const size = (to - from) / density, wide = band ? rest * size / loose : size * fit;
			const copies = band ? Math.min(256, Math.max(1, Math.round(wide / size))) : 1;
			const start = spot;
			spot += wide;
			// 한 벌보다 짧은 자리는 누르지 않고 앞부분만 쓴다. 누르면 무늬가 빗살이 된다.
			if (band && wide < size) return wide > 0 ? [[start, start + wide, from, from + wide * density]] : [];
			return wide > 0 ? Array.from({ length: copies }, (_, i) => [start + wide * i / copies, start + wide * (i + 1) / copies, from, to]) : [];
		});
	};

	const images = new Map();
	const imageOf = (url) => {
		if (!images.has(url)) {
			const image = new Image();
			image.src = url;
			images.set(url, image);
		}
		return images.get(url);
	};
	const read = (element) => {
		const style = getComputedStyle(element);
		const [density] = numbers(style.getPropertyValue("--patch-density"));
		const url = /^url\("(.+)"\)$/.exec(style.borderImageSource)?.[1];
		return density && url ? { url, density, columns: numbers(style.getPropertyValue("--patch-columns")), rows: numbers(style.getPropertyValue("--patch-rows")) } : null;
	};

	const drawn = new WeakMap();
	const draw = (element) => {
		const part = read(element);
		let canvas = element.querySelector(":scope > .gdx-patch");
		if (!part) return canvas?.remove();
		const image = imageOf(part.url), size = [element.offsetWidth, element.offsetHeight];
		if (!image.complete || !image.naturalWidth || !size[0] || !size[1]) return;
		const key = JSON.stringify([part, size, devicePixelRatio]);
		if (canvas && drawn.get(canvas) === key) return;
		if (!canvas) {
			canvas = document.createElement("canvas");
			canvas.className = "gdx-patch";
			element.classList.add("gdx-patched");
			element.append(canvas);
		}
		drawn.set(canvas, key);
		[canvas.width, canvas.height] = size.map((value) => value * devicePixelRatio);
		const context = canvas.getContext("2d");
		context.imageSmoothingQuality = "high";
		const across = spans(part.columns, image.naturalWidth, canvas.width, part.density / devicePixelRatio);
		const down = spans(part.rows, image.naturalHeight, canvas.height, part.density / devicePixelRatio);
		// 조각의 경계를 화면 px 에 맞춰 이음매를 없앤다.
		for (const [top, bottom, v0, v1] of down) for (const [left, right, u0, u1] of across) {
			const [x, y] = [Math.round(left), Math.round(top)];
			context.drawImage(image, u0, v0, u1 - u0, v1 - v0, x, y, Math.round(right) - x, Math.round(bottom) - y);
		}
	};
	const drawAll = () => document.querySelectorAll("body, body *:not(.gdx-patch)").forEach(draw);

	// 누름과 크기 변화는 모양이 달라진 프레임에 바로 따라 그린다.
	const loop = () => { drawAll(); requestAnimationFrame(loop); };
	const loaded = new Promise((done) => (document.readyState === "complete" ? done() : addEventListener("load", done)));
	// draw() = 지금 모습으로 즉시. settle() = 쓰인 그림이 모두 읽힌 뒤에. ready = 처음 한 번이 끝난 때.
	const settle = async () => {
		drawAll();
		await Promise.all([...images.values()].map((image) => image.decode().catch(() => { throw new Error(`patch.js: picture not found: ${image.src}`); })));
		drawAll();
	};
	window.gdxPatch = { draw: drawAll, settle, ready: loaded.then(settle).then(() => { requestAnimationFrame(loop); }) };
})();
