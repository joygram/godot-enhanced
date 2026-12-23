// 시안 페이지 안에서 실행. 배치, 모양, 글자, 움직임을 계산된 값으로 읽는다. 번역은 lib/translate.mjs.
(() => {
	const LIVE = ["display", "position", "flexDirection", "flexWrap", "flexGrow", "justifyContent", "alignItems", "alignSelf", "alignContent", "order",
		"rowGap", "columnGap", "overflowX", "overflowY", "boxSizing", "zIndex", "visibility", "opacity",
		"paddingLeft", "paddingTop", "paddingRight", "paddingBottom",
		"color", "fontFamily", "fontSize", "lineHeight", "letterSpacing", "textAlign", "whiteSpaceCollapse", "textWrapMode", "wordBreak", "textOverflow",
		"textShadow", "webkitTextStrokeWidth", "webkitTextStrokeColor", "textTransform", "textDecorationLine", "writingMode",
		"objectFit", "imageRendering", "transform", "transformOrigin", "translate", "rotate", "scale",
		"filter", "backdropFilter", "clipPath", "maskImage", "mixBlendMode", "cssFloat", "aspectRatio", "gridColumnEnd", "gridRowEnd"];
	const SURFACE = ["backgroundColor", "backgroundImage", "backgroundClip", "backgroundOrigin", "backgroundSize", "boxShadow",
		"borderImageSource", "borderImageSlice", "borderImageWidth", "borderImageOutset", "borderImageRepeat",
		...["Left", "Top", "Right", "Bottom"].flatMap((side) => [`border${side}Width`, `border${side}Style`, `border${side}Color`]),
		"borderTopLeftRadius", "borderTopRightRadius", "borderBottomRightRadius", "borderBottomLeftRadius"];
	// 화면에 놓이지 않은 상태에서 읽으면 "auto", "50%" 처럼 배치 전의 값이 나온다.
	const PLAIN = ["width", "height", "minWidth", "minHeight", "maxWidth", "maxHeight", "flexBasis", "left", "top", "right", "bottom",
		"marginLeft", "marginTop", "marginRight", "marginBottom", "gridTemplateColumns", "gridTemplateRows"];
	const MOTION = ["transform", "opacity", "transitionProperty", "transitionDuration", "transitionDelay", "transitionTimingFunction"];
	const pick = (style, names) => Object.fromEntries(names.map((name) => [name, style[name]]));
	// ::before 와 ::after 는 상자에 얹는 장식 그림으로만 받는다. 번역 = translate.mjs 의 parsePictures.
	const PICTURE = ["content", "display", "position", "left", "top", "right", "bottom", "backgroundColor", "backgroundImage", "backgroundPosition", "backgroundSize", "backgroundRepeat",
		"borderImageSource", "boxShadow", "opacity", "transform", "filter", "zIndex", "borderTopWidth", "borderRightWidth", "borderBottomWidth", "borderLeftWidth"];
	const surfaceOf = (element) => {
		const live = getComputedStyle(element);
		const out = pick(live, SURFACE);
		const patch = Object.fromEntries(["columns", "rows", "density"].map((name) => [name, live.getPropertyValue(`--patch-${name}`).trim()]));
		out.patch = patch.density ? JSON.stringify(patch) : "";
		for (const name of ["::before", "::after"]) {
			const style = getComputedStyle(element, name);
			out[name] = ["none", "normal"].includes(style.content) ? "" : JSON.stringify(pick(style, PICTURE));
		}
		return out;
	};

	const inert = (element) => ["SCRIPT", "STYLE", "TEMPLATE", "LINK", "META"].includes(element.tagName) || element.classList.contains("gdx-patch");
	const elements = [];

	function mark() {
		const screens = [...document.body.children].filter((element) => !inert(element));
		if (screens.length !== 1) throw new Error(`body needs exactly one element, the screen. Found ${screens.length}`);
		elements.length = 0;
		const walk = (element) => {
			elements.push(element);
			element.dataset.gdxKey = elements.length - 1;
			if (element.tagName !== "svg") for (const child of element.children) if (!inert(child)) walk(child);
		};
		walk(screens[0]);
	}

	const still = document.createElement("style");
	still.textContent = "*,*::before,*::after{animation:none!important;transition:none!important}";
	const flat = document.createElement("style");
	flat.textContent = "*{transform:none!important}";

	window.gdxMotions = () => {
		mark();
		return document.getAnimations().filter((animation) => animation instanceof CSSAnimation).map((animation) => {
			const { target, pseudoElement } = animation.effect;
			const { delay, duration, iterations, direction } = animation.effect.getTiming();
			return {
				key: Number(target.dataset.gdxKey), pseudo: pseudoElement, name: animation.animationName, delay, duration, direction,
				iterations: Number.isFinite(iterations) ? iterations : "infinite",
				keyframes: animation.effect.getKeyframes().map(({ computedOffset, easing, composite, offset, ...props }) => ({ offset: computedOffset, easing, props })),
			};
		});
	};

	// 움직임이 끝난 뒤의 모습으로 고정. 그림과 자리는 이 상태를 기준으로 비교한다.
	window.gdxSettle = () => { document.head.append(still); };

	window.gdxRead = () => {
		mark();
		window.gdxPatch?.draw();
		const nodes =elements.map((element) => {
			const style = getComputedStyle(element);
			const flow = [...element.childNodes].filter((child) => child.nodeType === Node.TEXT_NODE && child.textContent.trim());
			const children = [...element.children].filter((child) => !inert(child));
			return {
				key: Number(element.dataset.gdxKey), tag: element.tagName.toLowerCase(), id: element.id, classes: element.className?.baseVal ?? element.className,
				data: { ...element.dataset }, children: children.map((child) => Number(child.dataset.gdxKey)),
				text: flow.length ? element.innerText.trim() : "", mixed: flow.length > 0 && children.length > 0,
				src: element.tagName === "IMG" ? element.src : "", disabled: !!element.disabled,
				live: pick(style, LIVE), surface: surfaceOf(element), motion: pick(style, MOTION),
			};
		});
		document.head.append(flat);
		elements.forEach((element, i) => {
			const { x, y, width, height } = element.getBoundingClientRect();
			nodes[i].rect = [x, y, width, height];
			if (nodes[i].text) {
				// 기본 줄 높이는 글꼴마다 다르다. 글자가 차지한 높이를 줄 수로 나눠 잰다.
				const range = document.createRange();
				range.selectNodeContents(element);
				const lines = [...range.getClientRects()].filter((rect) => rect.width);
				const tops = [...new Set(lines.map((rect) => Math.round(rect.top)))].sort((a, b) => a - b);
				nodes[i].line = tops.length > 1 ? (tops.at(-1) - tops[0]) / (tops.length - 1) : lines[0]?.height ?? 0;
			}
			if (nodes[i].tag === "button" || nodes[i].text) {
				// 양 끝과 가운데. 글자는 일부만 가려져도 못 읽는다.
				const over = [0.15, 0.5, 0.85].map((part) => document.elementFromPoint(x + width * part, y + height / 2));
				const top = over.find((found) => found && !element.contains(found) && !found.contains(element));
				nodes[i].covered = top ? top.id || top.className || top.tagName.toLowerCase() : "";
				let scroller = element.parentElement;
				while (scroller && !["auto", "scroll"].includes(getComputedStyle(scroller).overflowY)) scroller = scroller.parentElement;
				nodes[i].coveredInside = !!(top && scroller?.contains(top));
			}
		});
		flat.remove();
		const before = elements[0].style.display;
		elements[0].style.display = "none";
		elements.forEach((element, i) => { nodes[i].plain = pick(getComputedStyle(element), PLAIN); });
		elements[0].style.display = before;
		return nodes;
	};

	window.gdxState = (key) => {
		const style = getComputedStyle(elements[key]);
		return { surface: surfaceOf(elements[key]), color: style.color, motion: pick(style, MOTION) };
	};
	window.gdxDisable = (key, on) => { elements[key].disabled = on; };
	window.gdxFonts = () => Object.fromEntries([...document.querySelectorAll('meta[name="gdx-font"]')].map((meta) => {
		const [family, path] = meta.content.split("=");
		return [family.trim(), path?.trim()];
	}));
	return Promise.all([document.fonts.ready, window.gdxPatch?.ready]).then(() =>[...document.fonts].filter((font) => font.status === "error").map((font) => font.family));
})();
