// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>A body that a reduction changes with facts of the whole program, such as the types a program's Type objects are of.</summary>
internal sealed class ReducedBodyDetector(IReachableProgramReducer reducer) : IUndecidedBodyDetector
{
    private readonly IReachableProgramReducer _reducer = reducer ?? throw new ArgumentNullException(nameof(reducer));

    public bool Detect(ManagedMethodBody method, ReachableProgram alone, EditedProgram program) =>
        !_reducer.Reduce(alone, ReachabilityRoots.Empty).IsEmpty;
}
