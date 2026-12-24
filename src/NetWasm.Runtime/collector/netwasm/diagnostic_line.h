/* NetWasmGC for NetWasm (https://www.netwasm.com)
 * Copyright (c) 2026 Zion Sati
 * SPDX-License-Identifier: Apache-2.0
 */
#ifndef NETWASM_GC_DIAGNOSTIC_LINE_H
#define NETWASM_GC_DIAGNOSTIC_LINE_H

/* The lines a qualification build writes before it stops, put together without libc's formatting. */
#include <stddef.h>
#include <stdint.h>

static inline size_t append_text(char *line, size_t at, const char *text)
{
    while (*text != 0) line[at++] = *text++;
    return at;
}

static inline size_t append_number(char *line, size_t at, uint64_t value)
{
    char digits[20];
    size_t count = 0;
    do {
        digits[count++] = (char)('0' + value % 10);
        value /= 10;
    } while (value != 0);
    while (count != 0) line[at++] = digits[--count];
    return at;
}

#endif
