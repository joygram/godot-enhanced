/**************************************************************************/
/*  frame_pacing.h                                                        */
/**************************************************************************/
/*                         This file is part of:                          */
/*                             GODOT ENGINE                               */
/*                        https://godotengine.org                         */
/**************************************************************************/
/* Copyright (c) 2014-present Godot Engine contributors (see AUTHORS.md). */
/* Copyright (c) 2007-2014 Juan Linietsky, Ariel Manzur.                  */
/*                                                                        */
/* Permission is hereby granted, free of charge, to any person obtaining  */
/* a copy of this software and associated documentation files (the        */
/* "Software"), to deal in the Software without restriction, including    */
/* without limitation the rights to use, copy, modify, merge, publish,    */
/* distribute, sublicense, and/or sell copies of the Software, and to     */
/* permit persons to whom the Software is furnished to do so, subject to  */
/* the following conditions:                                              */
/*                                                                        */
/* The above copyright notice and this permission notice shall be         */
/* included in all copies or substantial portions of the Software.        */
/*                                                                        */
/* THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,        */
/* EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF     */
/* MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. */
/* IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY   */
/* CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT,   */
/* TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE      */
/* SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.                 */
/**************************************************************************/

#pragma once

#include <stdint.h>

namespace FramePacing {
constexpr uint64_t fixed_usec(uint32_t p_msec) {
	return uint64_t(p_msec) * 1000;
}

constexpr uint64_t interval_usec(uint64_t p_idle_usec, int p_max_fps, bool p_editor) {
	const uint64_t cap = p_max_fps > 0 && !p_editor ? 1000000 / p_max_fps : 0;
	return cap > p_idle_usec ? cap : p_idle_usec;
}

// Preserve normal phase correction, but drop stale deadlines after a stall.
// Subtract only in chronological order, including during startup.
constexpr uint64_t resync(uint64_t p_target, uint64_t p_now, uint64_t p_period) {
	if (p_target < p_now) {
		return p_now - p_target >= p_period ? p_now : p_target;
	}
	return p_target - p_now > p_period ? p_now + p_period : p_target;
}

constexpr uint64_t next_margin(uint64_t p_previous, uint64_t p_error, uint64_t p_quantum) {
	const uint64_t decayed = p_previous * 3 / 4;
	const uint64_t extra = p_error > p_quantum ? p_error - p_quantum : 0;
	return extra > p_quantum ? p_quantum : (extra > decayed ? extra : decayed);
}
} // namespace FramePacing
