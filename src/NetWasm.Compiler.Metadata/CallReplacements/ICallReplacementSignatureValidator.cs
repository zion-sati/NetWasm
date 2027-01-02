// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal interface ICallReplacementSignatureValidator
{
    // Fails unless the target takes what the replaced instruction takes from the stack and leaves what it leaves.
    void Validate(CallReplacement replacement, MethodInstanceModel called, bool constructs, MethodInstanceModel target);
}
