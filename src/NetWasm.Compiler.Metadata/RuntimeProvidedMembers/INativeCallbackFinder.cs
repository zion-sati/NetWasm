// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

internal interface INativeCallbackFinder
{
    // The native callback of a delegate type whose arguments and result it can convert, or null for any other type.
    MethodDefinitionModel? Find(CliTypeIdentity type);
}
