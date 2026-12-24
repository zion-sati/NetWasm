// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IUnsetFieldFailer
{
    // Every field not set yet fails, as at a ret, where the walk marks failures.
    void Fail(ConstructorBlockState state);
}
