// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Plans what a marshalling stub adds around its native call for the import's SetLastError.
internal interface INativeLastErrorPlanner
{
    NativeLastErrorStreams Plan(NativeImportDeclaration import);
}
