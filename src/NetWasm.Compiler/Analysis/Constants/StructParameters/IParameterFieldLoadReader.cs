// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.StructParameters;

internal interface IParameterFieldLoadReader
{
    // The field loads that use up the address the ldarga at position pushes: one, or the ones scalar replacement writes
    // for an inlined callee's copy (ldarga; dup; ldfld; stloc; ...; ldfld). No loads for any other use.
    ParameterFieldLoads Read(ImmutableArray<CilInstruction> instructions, int position);
}
