// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface ISpanLengthReadFinder
{
    // The instructions that answer the Length and IsEmpty of the parameters whose known value is a span's length, by the
    // position each replaces; receiver is the first parameter's argument.
    IReadOnlyDictionary<int, CilInstruction> Find(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known);
}
