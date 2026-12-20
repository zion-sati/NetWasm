// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IStandaloneExpressionClassifier
{
    // Whether the instructions compute one value from nothing on the stack below them, so a copy pushes that value
    // wherever it is placed.
    bool IsStandalone(ImmutableArray<CilInstruction> expression);
}
