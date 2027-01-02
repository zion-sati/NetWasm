// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal interface INativeDelegateFieldFinder
{
    // Whether the program declares a structure or a formatted class with a field of a delegate type native code can call.
    bool Finds(MetadataCompilationSnapshot snapshot);
}
