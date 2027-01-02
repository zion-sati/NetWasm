// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

// The memory of a barebones module: the shadow stack first, growing down to address 0, and the static data after it. A stack
// that runs out leaves the memory's first address for the last ones of the address space, where an access traps.
public static class BarebonesMemory
{
    public const int StackSize = 1024 * 1024;
    public const int PageSize = 64 * 1024;
    public const int StackAlignment = 16;

    // The size a frame of so many bytes takes, which keeps every frame aligned.
    public static int FrameSize(int size) => checked(size + StackAlignment - 1) & -StackAlignment;

    public static int Pages(int end)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(end);
        return (int)((end + (long)PageSize - 1) / PageSize);
    }
}
