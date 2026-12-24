// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IParameterNullTestDecider
{
    // The instructions that replace the null tests of parameters no caller passes null, by position.
    Dictionary<int, CilInstruction> Decide(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known);
}
