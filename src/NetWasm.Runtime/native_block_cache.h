// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#ifndef NETWASM_NATIVE_BLOCK_CACHE_H
#define NETWASM_NATIVE_BLOCK_CACHE_H
#include <stddef.h>

#include "unmanaged_allocator.h"

/* Small blocks that were freed and wait for a request of their size. A program that takes and gives back a block for
 * every call, as an export with a buffer does, then needs a few instructions for each instead of a search in the
 * allocator. The blocks stay ordinary ones of libc, so either side can free what the other allocated. Few are kept, so
 * that memory still returns to the allocator: at most 16 of a size, about 64 KiB together. */
#define NATIVE_BLOCK_CACHE_STEP ((size_t)8)
#define NATIVE_BLOCK_CACHE_SIZES ((size_t)32)
#define NATIVE_BLOCK_CACHE_LIMIT 16

typedef struct native_cached_block {
    struct native_cached_block *next;
} native_cached_block;

/* Every block in the list at an index can hold at least that many steps. */
static native_cached_block *native_cached_blocks[NATIVE_BLOCK_CACHE_SIZES];
static unsigned char native_cached_block_counts[NATIVE_BLOCK_CACHE_SIZES];

/* A block for at least one byte, or null if none is there. */
static inline void *native_block_cache_take(size_t size)
{
    size_t index = (size - 1) / NATIVE_BLOCK_CACHE_STEP + 1;
    native_cached_block *block;
    if (index >= NATIVE_BLOCK_CACHE_SIZES) {
        return NULL;
    }
    block = native_cached_blocks[index];
    if (block != NULL) {
        native_cached_blocks[index] = block->next;
        native_cached_block_counts[index]--;
    }
    return block;
}

/* Whether the block was kept. If not, the caller frees it. */
static inline int native_block_cache_keep(void *address)
{
    size_t index = netwasm_unmanaged_usable_size(address) / NATIVE_BLOCK_CACHE_STEP;
    native_cached_block *block = address;
    if (index == 0 || index >= NATIVE_BLOCK_CACHE_SIZES ||
        native_cached_block_counts[index] == NATIVE_BLOCK_CACHE_LIMIT) {
        return 0;
    }
    block->next = native_cached_blocks[index];
    native_cached_blocks[index] = block;
    native_cached_block_counts[index]++;
    return 1;
}
#endif
