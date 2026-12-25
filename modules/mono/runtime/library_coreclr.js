// Godot owns main and the browser event loop. No managed Main promise or diagnostics server.
addToLibrary({
	SystemJS_ConsoleClear: function () { console.clear(); },
	SystemJS_ResolveAsyncMainPromise: function () {},
	SystemJS_RandomBytes: function (p, n) {
		while (n > 0) {
			const count = Math.min(n, 65536);
			HEAPU8.set(globalThis.crypto.getRandomValues(new Uint8Array(count)), p);
			p += count;
			n -= count;
		}
		return 0;
	},
	$GECore: { timer: 0, job: 0 },
	SystemJS_ScheduleTimer__deps: ['$GECore', '$callUserCallback', 'SystemJS_ExecuteTimerCallback'],
	SystemJS_ScheduleTimer: function (delay) {
		clearTimeout(GECore.timer);
		GECore.timer = setTimeout(function () { callUserCallback(_SystemJS_ExecuteTimerCallback); }, delay);
	},
	SystemJS_ScheduleBackgroundJob__deps: ['$GECore', '$callUserCallback', 'SystemJS_ExecuteBackgroundJobCallback'],
	SystemJS_ScheduleBackgroundJob: function () {
		if (!GECore.job) {
			GECore.job = setTimeout(function () {
				GECore.job = 0;
				callUserCallback(_SystemJS_ExecuteBackgroundJobCallback);
			}, 0);
		}
	},
	SystemJS_ScheduleFinalization__deps: ['SystemJS_ExecuteFinalizationCallback', '$callUserCallback'],
	SystemJS_ScheduleFinalization: function () {
		setTimeout(function () { callUserCallback(_SystemJS_ExecuteFinalizationCallback); }, 0);
	},
	SystemJS_GetLocaleInfo: function () { return 0; },
	SystemJS_ScheduleDiagnosticServer: function () {},
	SystemJS_MarkAsyncMain: function () {},
	SystemJS_RejectMainPromise: function () {},
	SystemJS_ResolveMainPromise: function () {},
	ds_rt_browser_performance_measure: function () {},
	ds_rt_websocket_close: function () {},
	ds_rt_websocket_poll: function () { return -1; },
	ds_rt_websocket_create: function () { return -1; },
	ds_rt_websocket_recv: function () { return -1; },
	ds_rt_websocket_send: function () { return -1; },
});
