// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal interface ICallIndirectTargetMatcher
{
    // Whether a managed calli of the call site's signature may reach a method of the target's.
    bool Matches(MethodSignatureModel target, MethodSignatureModel callSite);
}
