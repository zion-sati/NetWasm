// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IParameterSwitchPruner
{
    // The instructions that replace the tests no caller's value passes, by position.
    Dictionary<int, CilInstruction> Prune(ImmutableArray<CilInstruction> instructions, int receiver, HashSet<ScalarConstant>?[] values);
}
