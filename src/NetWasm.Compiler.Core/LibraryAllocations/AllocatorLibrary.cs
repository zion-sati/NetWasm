// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.LibraryAllocations;

// The native library a barebones program's own library calls for memory, and its two functions.
public static class AllocatorLibrary
{
    public const string Name = "NetWasm.Allocator";
    public const string Allocate = "malloc";
    public const string Free = "free";
}
