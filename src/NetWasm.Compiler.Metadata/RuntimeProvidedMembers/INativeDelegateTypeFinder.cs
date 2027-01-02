// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal interface INativeDelegateTypeFinder
{
    // Invoke of a delegate type native code can stand behind (DelegateStubLayer), or null for a generic one or any other type.
    MethodDefinitionModel? Find(CliTypeIdentity type);
}
