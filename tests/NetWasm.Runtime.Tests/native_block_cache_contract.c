// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

#include <assert.h>
#include <string.h>

#include "native_block_cache.h"

void runtime_initialize_libc(void)
{
}

static size_t steps(void *block)
{
    return netwasm_unmanaged_usable_size(block) / NATIVE_BLOCK_CACHE_STEP;
}

static void a_freed_block_serves_a_request_of_its_size(void)
{
    void *block = netwasm_unmanaged_allocate(40);
    size_t size = steps(block) * NATIVE_BLOCK_CACHE_STEP;
    assert(native_block_cache_take(size) == NULL);
    assert(native_block_cache_keep(block));
    assert(native_block_cache_take(size + 1) == NULL);
    assert(native_block_cache_take(size - NATIVE_BLOCK_CACHE_STEP) == NULL);
    assert(native_block_cache_take(size - NATIVE_BLOCK_CACHE_STEP + 1) == block);
    assert(native_block_cache_take(size) == NULL);
    memset(block, 1, size);
    netwasm_unmanaged_free(block);
}

static void large_blocks_are_not_kept(void)
{
    void *block = netwasm_unmanaged_allocate(NATIVE_BLOCK_CACHE_SIZES * NATIVE_BLOCK_CACHE_STEP);
    assert(!native_block_cache_keep(block));
    assert(native_block_cache_take(NATIVE_BLOCK_CACHE_SIZES * NATIVE_BLOCK_CACHE_STEP) == NULL);
    assert(native_block_cache_take((size_t)-1) == NULL);
    netwasm_unmanaged_free(block);
}

static void few_of_a_size_are_kept_and_each_is_given_once(void)
{
    void *blocks[NATIVE_BLOCK_CACHE_LIMIT + 1];
    size_t size = 0;
    int i;
    int j;
    for (i = 0; i <= NATIVE_BLOCK_CACHE_LIMIT; i++) {
        blocks[i] = netwasm_unmanaged_allocate(100);
        size = steps(blocks[i]) * NATIVE_BLOCK_CACHE_STEP;
    }
    for (i = 0; i <= NATIVE_BLOCK_CACHE_LIMIT; i++) {
        assert(native_block_cache_keep(blocks[i]) == (i < NATIVE_BLOCK_CACHE_LIMIT));
    }
    netwasm_unmanaged_free(blocks[NATIVE_BLOCK_CACHE_LIMIT]);
    for (i = 0; i < NATIVE_BLOCK_CACHE_LIMIT; i++) {
        blocks[i] = native_block_cache_take(size);
        assert(blocks[i] != NULL);
        for (j = 0; j < i; j++) {
            assert(blocks[i] != blocks[j]);
        }
    }
    assert(native_block_cache_take(size) == NULL);
    for (i = 0; i < NATIVE_BLOCK_CACHE_LIMIT; i++) {
        netwasm_unmanaged_free(blocks[i]);
    }
}

int main(void)
{
    a_freed_block_serves_a_request_of_its_size();
    large_blocks_are_not_kept();
    few_of_a_size_are_kept_and_each_is_given_once();
    return 0;
}
