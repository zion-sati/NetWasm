// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal interface IReplacedCallReader
{
    // The call or newobj at the offset of the method's body, or null when no such instruction starts there.
    ReplacedCall? Read(CallReplacementMethodDefinition caller, int offset);
}
