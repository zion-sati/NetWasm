// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.NativeMarshalling;

// Finds the CoreLib members a stub with SetLastError calls.
internal interface INativeLastErrorMemberFinder
{
    NativeLastErrorMembers Find();
}
