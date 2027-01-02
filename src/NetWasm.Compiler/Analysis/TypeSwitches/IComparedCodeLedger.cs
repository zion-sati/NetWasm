// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

/// <summary>The methods that still compare a Type with typeof in the program of the last closure build, with the bodies it gave them.</summary>
internal interface IComparedCodeLedger
{
    ImmutableArray<ManagedMethodBody> Bodies { get; }
}
