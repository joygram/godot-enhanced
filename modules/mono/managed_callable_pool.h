/**************************************************************************/
/*  managed_callable_pool.h                                               */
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

#include "core/os/memory.h"
#include "core/os/spin_lock.h"

#include <utility>

// Raw slots only. Constructors, destructors, handle release and allocation can
// reenter the runtime and must never run under the pool lock.
template <typename T>
class ManagedCallablePool {
	static constexpr unsigned LIMIT = 256;
	static inline SpinLock lock;
	static inline void *spare[LIMIT] = {};
	static inline unsigned count = 0;
	static inline bool enabled = false;

public:
	static void start() {
		lock.lock();
		enabled = true;
		lock.unlock();
	}

	template <typename... Args>
	static T *create(Args &&...p_args) {
		lock.lock();
		void *slot = count ? spare[--count] : nullptr;
		lock.unlock();
		if (!slot) {
			slot = memalloc(sizeof(T));
		}
		return memnew_placement(slot, T(std::forward<Args>(p_args)...));
	}

	static void release(T *p_instance) {
		void *slot = p_instance;
		p_instance->~T();
		lock.lock();
		if (enabled && count < LIMIT) {
			spare[count++] = slot;
			slot = nullptr;
		}
		lock.unlock();
		if (slot) {
			memfree(slot);
		}
	}

	static void stop() {
		// Late releases after shutdown go straight to the engine allocator.
		void *pending[LIMIT];
		lock.lock();
		enabled = false;
		unsigned remaining = count;
		for (unsigned i = 0; i < remaining; i++) {
			pending[i] = spare[i];
		}
		count = 0;
		lock.unlock();
		while (remaining) {
			memfree(pending[--remaining]);
		}
	}
};
