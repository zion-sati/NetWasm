// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ArrayStores;

// Adds what a program without a runtime needs to check its array stores itself.
internal sealed class ArrayStoreTestProgramBuilder(IReachableProgramBuilder inner, IArrayStoreTestPlanner tests) : IReachableProgramBuilder
{
    private readonly IReachableProgramBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IArrayStoreTestPlanner _tests = tests ?? throw new ArgumentNullException(nameof(tests));

    public ReachableProgram Build(
        MethodDefinitionModel? entryPoint,
        ImmutableArray<ProgramExport> exports,
        ReachabilityLedgerSnapshot state,
        IDelegateTypeRecognizer delegateTypes,
        ITypeTestPlanner typeTestPlanner)
    {
        ArgumentNullException.ThrowIfNull(state);
        return _inner.Build(entryPoint, exports, state, delegateTypes, typeTestPlanner) with
        {
            ArrayStoreTests = _tests.Plan(state.AllocatedTypes),
        };
    }
}
