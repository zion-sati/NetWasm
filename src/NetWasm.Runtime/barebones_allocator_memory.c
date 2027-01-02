// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What Emscripten's emmalloc asks of a system, for the malloc and free of barebones programs, which have no C library.

#include <stddef.h>
#include <stdint.h>

#define PAGE_SIZE ((uintptr_t)65536)

extern unsigned char __heap_base;

// The end of what the allocator has, and of the pages it may take without growing the memory.
static uintptr_t used_end;
static uintptr_t pages_end;

static uintptr_t memory_end(void) {
  return __builtin_wasm_memory_size(0) * PAGE_SIZE;
}

// The program may grow the memory too: pages that appeared since are its own, and the allocator goes on after them.
void *_sbrk64(int64_t increment) {
  if (used_end == 0) {
    used_end = ((uintptr_t)&__heap_base + 15) & ~(uintptr_t)15;
    pages_end = memory_end();
  }
  uintptr_t start = used_end;
  uintptr_t size = (uintptr_t)increment;
  if (increment > 0 && size > pages_end - start) {
    uintptr_t end = memory_end();
    if (end != pages_end) start = end;
    uintptr_t missing = size - (end - start);
    if (__builtin_wasm_memory_grow(0, missing / PAGE_SIZE + (missing % PAGE_SIZE != 0)) == (size_t)-1) return (void *)-1;
    pages_end = memory_end();
  }
  used_end = start + size;
  return (void *)start;
}

size_t emscripten_get_heap_size(void) {
  return memory_end();
}
