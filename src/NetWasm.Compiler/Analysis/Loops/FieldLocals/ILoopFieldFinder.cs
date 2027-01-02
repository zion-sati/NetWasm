// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface ILoopFieldFinder
{
    // The fields of struct locals and of the method's own objects the loop gains by reading from locals.
    ImmutableArray<LoopField> Find(LoopFieldMethod method, RoslynLoop loop);
}
