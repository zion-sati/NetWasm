// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal interface ICallReplacementMethodFinder
{
    // The method with a body the reference names; fails when its assembly is not in the compilation or is another build.
    CallReplacementMethodDefinition Find(CallReplacementMethod method);
}
