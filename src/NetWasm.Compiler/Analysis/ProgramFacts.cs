// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis;

// What a whole-program analysis answered to the questions its reducers fold from every method it reaches:
// Monitor.OwnershipObserved (MonitorOwnershipFactProgramReducer), RuntimeAsync.ContextsMayChange
// (ContextChangeFactProgramReducer), and which methods keep a direct-call request before a virtual or interface call
// (VirtualDirectCallProgramReducer), by canonical name. Each answer that folds code away is false only where the program
// folded it so.
internal sealed record ProgramFactAnswers(
    bool OwnershipObserved,
    bool ContextsMayChange,
    ImmutableHashSet<string> DirectVirtualCallers);

// The answers one analysis records as its reducers decide them, and the answers it is held to. An analysis of part of
// a program (CodeSplittingPlanner's, without a piece) holds the whole program's: there a query answers as it did over
// the whole program, and a call keeps its request where the whole program's did, so the part reaches the code the
// shipped module runs whatever the part alone would answer. A held analysis may keep more than its own answers would;
// it never keeps less.
internal sealed class ProgramFacts(ProgramFactAnswers? held)
{
    private readonly object _gate = new();
    private readonly HashSet<string> _directVirtualCallers = new(StringComparer.Ordinal);
    private bool _ownershipFolded;
    private bool _contextsFolded;
    private bool _contextsKept;

    public ProgramFactAnswers? Held { get; } = held;

    public void FoldOwnership()
    {
        lock (_gate) _ownershipFolded = true;
    }

    public void AnswerContexts(bool mayChange)
    {
        lock (_gate)
        {
            if (mayChange) _contextsKept = true;
            else _contextsFolded = true;
        }
    }

    public void KeepDirectRequest(string caller)
    {
        lock (_gate) _directVirtualCallers.Add(caller);
    }

    // A query the program never folded answers true; one answered both ways (each in a different round) too.
    public ProgramFactAnswers Answers()
    {
        lock (_gate)
        {
            return new(!_ownershipFolded, _contextsKept || !_contextsFolded, [.. _directVirtualCallers]);
        }
    }
}
