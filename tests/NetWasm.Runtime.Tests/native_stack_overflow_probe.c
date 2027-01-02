// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

/*
 * Uses the native stack in 1 KiB frames, each written in full, beside data the program owns:
 * native_stack_overflow_contract.mjs calls it with less and more than the stack holds, and reads the data itself. A trap
 * leaves the stack pointer where it was, so no function that needs the stack can run after one.
 */
enum { FRAME_SIZE = 1024, DATA_SIZE = 65536, DATA_VALUE = 0xA5 };

static volatile unsigned char program_data[DATA_SIZE] = { 1 };

__attribute__((export_name("native_stack_probe_fill")))
volatile unsigned char *native_stack_probe_fill(void)
{
    for (int i = 0; i < DATA_SIZE; i++) program_data[i] = DATA_VALUE;
    return program_data;
}

__attribute__((noinline, export_name("native_stack_probe_use")))
int native_stack_probe_use(int frames)
{
    volatile unsigned char frame[FRAME_SIZE];
    for (int i = 0; i < FRAME_SIZE; i++) frame[i] = 0x5A;
    const int below = frames > 1 ? native_stack_probe_use(frames - 1) : 0;
    return below + frame[frames % FRAME_SIZE];
}
