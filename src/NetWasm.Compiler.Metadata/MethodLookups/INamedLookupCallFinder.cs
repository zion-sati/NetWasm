// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.MethodLookups;

internal interface INamedLookupCallFinder
{
    // Whether a method of an assembly does the lookup and has one of the names as a string literal itself.
    bool Finds(ManagedAssembly assembly, MemberLookup lookup);
}
