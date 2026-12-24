// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IConstructorEscapeRecorder
{
    // Records that something else may see the object, or that other code runs before the statics are set: every field not
    // set yet fails.
    void Record(ConstructorBlockState state);
}
