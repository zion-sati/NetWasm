// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ExpressionTrees;

internal interface ITreeMethodReader
{
    // The method whose MethodInfo the instructions before the index put on the stack, as C# names a method in an
    // expression tree; null when they are something else.
    MethodInstanceModel? Read(ImmutableArray<CilInstruction> instructions, int index);
}
