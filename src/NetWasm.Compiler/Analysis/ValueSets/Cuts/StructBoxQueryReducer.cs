// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// RuntimeMemberExecution.IsChangeableStruct asks whether an object is a box of a struct that may change: true as written.
// Each call of it loads whether the values that reach its parameter have such a box among them, and what the answer decides
// folds. The program must have stopped growing: no later reduction makes an object it did not have.
internal sealed class StructBoxQueryReducer(
    IValueFlowRunner runner,
    IProgramQueryCallFinder callers,
    IProgramQueryCallClassifier calls,
    IProgramQueryAnswerer answers) : IReachableProgramReducer
{
    private readonly IValueFlowRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly IProgramQueryCallFinder _callers = callers ?? throw new ArgumentNullException(nameof(callers));
    private readonly IProgramQueryCallClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IProgramQueryAnswerer _answers = answers ?? throw new ArgumentNullException(nameof(answers));

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        var asking = _callers.Find(program);
        if (asking.IsEmpty) return ImmutableDictionary<string, CilMethodBody>.Empty;
        var query = (CilOperand.MethodInstance)asking[0].Body.Instructions.First(_calls.Calls).Operand;
        var asked = _runner.Run(program, roots, [ValueFlowScope.EnumsBooleansAndNull]).Results[0].Graph
            .Values(ValueNodeKey.Parameter(query.Value, 0));
        return _answers.Answer(asking, asked.Meets(ValueSet.StructBox));
    }
}
