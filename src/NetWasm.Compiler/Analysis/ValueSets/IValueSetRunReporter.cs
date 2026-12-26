// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets;

internal interface IValueSetRunReporter
{
    // What one run of the flow found, of all the program's bodies.
    ValueSetRun Report(string follows, ValueFlowResult found, ImmutableArray<ManagedMethodBody> bodies);
}
