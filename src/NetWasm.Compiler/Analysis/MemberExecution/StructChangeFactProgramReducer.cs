// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.MemberExecution;

// RuntimeMemberExecution.MembersMayChangeStructs answers whether a member an expression tree names may change the struct
// it runs on: true as written, false over the whole program once no such member belongs to a struct. Each call of it then
// loads false, and what stores a changed struct back into its field or array element goes. It needs the program to have
// stopped growing, as any fact about all of it does, and once folded it cannot be taken back, so a later round that finds
// such a member has that resolved (ContradictionResolvingReducer). An analysis held to a whole program's answers
// (IProgramFactRecorder.Held) folds only where that program did.
internal sealed class StructChangeFactProgramReducer(
    IProgramQueryCallFinder callers,
    IProgramQueryAnswerer answers,
    IStructChangeClassifier changes,
    IProgramFactRecorder facts,
    IProgramContradictionRecorder contradictions) : IReachableProgramReducer
{
    private readonly IProgramQueryCallFinder _callers = callers ?? throw new ArgumentNullException(nameof(callers));
    private readonly IProgramQueryAnswerer _answers = answers ?? throw new ArgumentNullException(nameof(answers));
    private readonly IStructChangeClassifier _changes = changes ?? throw new ArgumentNullException(nameof(changes));
    private readonly IProgramFactRecorder _facts = facts ?? throw new ArgumentNullException(nameof(facts));
    private readonly IProgramContradictionRecorder _contradictions =
        contradictions ?? throw new ArgumentNullException(nameof(contradictions));
    private bool _folded;

    public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(roots);
        if (_facts.Held?.MembersMayChangeStructs == true || _changes.MayChange(program.MemberExecution))
        {
            if (_folded)
            {
                _contradictions.Record(
                    "An expression tree's member belongs to a struct after the program stopped storing changed structs back.");
            }
            return ImmutableDictionary<string, CilMethodBody>.Empty;
        }
        var asking = _callers.Find(program);
        if (asking.IsEmpty) return ImmutableDictionary<string, CilMethodBody>.Empty;
        _folded = true;
        _facts.Record(new StructChangesFolded());
        return _answers.Answer(asking, answer: false);
    }
}
