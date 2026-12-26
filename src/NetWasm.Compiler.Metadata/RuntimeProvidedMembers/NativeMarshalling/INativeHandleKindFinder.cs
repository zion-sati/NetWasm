// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

internal interface INativeHandleKindFinder
{
    // The SafeHandle or CriticalHandle family a class belongs to, or null.
    HandleKind? Find(CliTypeIdentity type);
}
