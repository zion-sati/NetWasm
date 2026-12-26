// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal interface IParameterTypeReadFinder
{
    // The GetType() calls on a parameter every caller passes an object of one class, given that class. `known` holds each
    // declared parameter's value, null where it is not known.
    ParameterTypeReads Find(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known);
}
