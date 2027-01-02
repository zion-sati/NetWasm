// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal interface INativeDelegateUseFinder
{
    // Whether an assembly the program compiles, the core library aside, can use one of Marshal's two delegate conversions.
    bool Finds(MetadataCompilationSnapshot snapshot, string conversion);
}
