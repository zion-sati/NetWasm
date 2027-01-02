// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.LibraryAllocations;

// The methods of a barebones program's own library that allocate its objects and arrays.
public static class LibraryAllocationMethods
{
    public const string TypeName = "NetWasm.ObjectAllocator";
    public const string ObjectMethodName = "AllocateObject";
    public const string ArrayMethodName = "AllocateArray";
}
