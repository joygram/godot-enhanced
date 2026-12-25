// .NET timers and thread pool work of a single-threaded web build.
//
// The runtime pack's dotnet.es6.lib.js only declares these two calls; .NET's own JavaScript runtime replaces them
// at startup. Godot does not ship that runtime, so without this file they do nothing and an awaited Task.Delay or
// Task.Run never returns. Linked after dotnet.es6.lib.js, whose definitions it overrides.
//
// The two callbacks come from the generated pinvoke-table.h. Listed in __deps, a table without them stops the link.
const DotnetSchedule = {
	$DotnetSchedule: {
		timer: 0,
		job: 0,
	},

	// Called with the time to the earliest timer whenever that changes: the last call wins.
	SystemJS_ScheduleTimerImpl__deps: ['$DotnetSchedule', '$callUserCallback', 'SystemJS_ExecuteTimerCallback'],
	SystemJS_ScheduleTimerImpl: function (p_delay_ms) {
		if (DotnetSchedule.timer) {
			clearTimeout(DotnetSchedule.timer);
		}
		DotnetSchedule.timer = setTimeout(function () {
			DotnetSchedule.timer = 0;
			callUserCallback(function () {
				_SystemJS_ExecuteTimerCallback();
			});
		}, p_delay_ms);
	},

	// One run empties the queue, so one pending run is enough.
	SystemJS_ScheduleBackgroundJobImpl__deps: ['$DotnetSchedule', '$callUserCallback', 'SystemJS_ExecuteBackgroundJobCallback'],
	SystemJS_ScheduleBackgroundJobImpl: function () {
		if (DotnetSchedule.job) {
			return;
		}
		DotnetSchedule.job = setTimeout(function () {
			DotnetSchedule.job = 0;
			callUserCallback(function () {
				_SystemJS_ExecuteBackgroundJobCallback();
			});
		}, 0);
	},
};

mergeInto(LibraryManager.library, DotnetSchedule);
