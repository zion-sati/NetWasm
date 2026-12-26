// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis;

// What a whole-program analysis answered to the questions its reducers fold from every method it reaches:
// Monitor.OwnershipObserved (MonitorOwnershipFactProgramReducer), RuntimeAsync.ContextsMayChange
// (ContextChangeFactProgramReducer), RuntimeMemberExecution.MembersMayChangeStructs (StructChangeFactProgramReducer), and
// which methods keep a direct-call request before a virtual or interface call
// (VirtualDirectCallProgramReducer), by canonical name. Each answer that folds code away is false only where the program
// folded it so.
internal sealed record ProgramFactAnswers(
    bool OwnershipObserved,
    bool ContextsMayChange,
    bool MembersMayChangeStructs,
    ImmutableHashSet<string> DirectVirtualCallers);

// One answer a fact reducer decides.
internal abstract record ProgramFact;

// MonitorOwnershipFactProgramReducer folded Monitor.OwnershipObserved to false.
internal sealed record MonitorOwnershipFolded : ProgramFact;

// ContextChangeFactProgramReducer answered RuntimeAsync.ContextsMayChange.
internal sealed record ContextChangeAnswered(bool MayChange) : ProgramFact;

// StructChangeFactProgramReducer folded RuntimeMemberExecution.MembersMayChangeStructs to false.
internal sealed record StructChangesFolded : ProgramFact;

// VirtualDirectCallProgramReducer kept a method's direct-call request before a virtual or interface call.
internal sealed record DirectRequestKept(string Caller) : ProgramFact;

// The answers one analysis records as its reducers decide them, and the answers it is held to. An analysis of part of
// a program (code splitting's, without a piece) holds the whole program's: there a query answers as it did over
// the whole program, and a call keeps its request where the whole program's did, so the part reaches the code the
// shipped module runs whatever the part alone would answer. A held analysis may keep more than its own answers would;
// it never keeps less.
internal interface IProgramFactRecorder
{
    // The whole program's answers this analysis is held to, or null when it answers for itself.
    ProgramFactAnswers? Held { get; }

    // What the reducers have answered so far. A query the program never folded answers true; one answered both ways
    // (each in a different round) too.
    ProgramFactAnswers Answers { get; }

    void Record(ProgramFact fact);
}

internal sealed class ProgramFactRecorder(ProgramFactAnswers? held) : IProgramFactRecorder
{
    private readonly object _gate = new();
    private readonly HashSet<string> _directVirtualCallers = new(StringComparer.Ordinal);
    private bool _ownershipFolded;
    private bool _structChangesFolded;
    private bool _contextsFolded;
    private bool _contextsKept;

    public ProgramFactAnswers? Held { get; } = held;

    public ProgramFactAnswers Answers
    {
        get
        {
            lock (_gate)
            {
                return new(!_ownershipFolded, _contextsKept || !_contextsFolded, !_structChangesFolded, [.. _directVirtualCallers]);
            }
        }
    }

    public void Record(ProgramFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        lock (_gate)
        {
            switch (fact)
            {
                case MonitorOwnershipFolded:
                    _ownershipFolded = true;
                    break;
                case StructChangesFolded:
                    _structChangesFolded = true;
                    break;
                case ContextChangeAnswered { MayChange: true }:
                    _contextsKept = true;
                    break;
                case ContextChangeAnswered:
                    _contextsFolded = true;
                    break;
                case DirectRequestKept kept:
                    _directVirtualCallers.Add(kept.Caller);
                    break;
                default:
                    throw new ArgumentException($"Unknown program fact {fact.GetType().Name}.", nameof(fact));
            }
        }
    }
}

// The recorder of an analysis whose answers nobody reads: it holds no whole program's answers, records nothing, and
// answers as an unheld analysis that folded nothing would, every query true.
internal sealed class UnrecordedProgramFacts : IProgramFactRecorder
{
    private static readonly ProgramFactAnswers FoldedNothing = new(true, true, true, []);

    private UnrecordedProgramFacts()
    {
    }

    public static UnrecordedProgramFacts Instance { get; } = new();

    public ProgramFactAnswers? Held => null;

    public ProgramFactAnswers Answers => FoldedNothing;

    public void Record(ProgramFact fact) => ArgumentNullException.ThrowIfNull(fact);
}

internal interface IProgramFactRecorderFactory
{
    // The recorder of an analysis whose answers nobody reads.
    IProgramFactRecorder Unrecorded { get; }

    // A recorder for one analysis, held to the whole program's answers when it analyzes part of the program.
    IProgramFactRecorder Create(ProgramFactAnswers? held);
}

internal sealed class ProgramFactRecorderFactory : IProgramFactRecorderFactory
{
    public IProgramFactRecorder Unrecorded => UnrecordedProgramFacts.Instance;

    public IProgramFactRecorder Create(ProgramFactAnswers? held) => new ProgramFactRecorder(held);
}
