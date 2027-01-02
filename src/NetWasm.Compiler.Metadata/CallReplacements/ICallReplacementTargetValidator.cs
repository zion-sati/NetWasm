// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Metadata.CallReplacements;

internal interface ICallReplacementTargetValidator
{
    // Fails unless any assembly may call the method with no receiver and no type arguments.
    void Validate(CallReplacementMethod name, CallReplacementMethodDefinition target);
}
