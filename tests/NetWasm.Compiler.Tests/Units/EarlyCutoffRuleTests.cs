// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata.RemainingTypes;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Units;

// Every analyzed instance of an edited body must add what it added last time: the record of
// a compile, its account and the early cutoff all compare them alike.
public sealed class EditedContributionsTests
{
    private static MethodContributionRecord Record(int token, ulong fingerprint) => new("App", token, new(fingerprint, fingerprint));

    [Fact]
    public void TheEditedBodiesAreEachAssemblysChangedBodies()
    {
        static CompilationInputs Inputs(ulong first, ulong second) => new([
            new("App", new(first, second), new(new(1, 1), new Dictionary<int, InputFingerprint>
            {
                [1] = new(first, first),
                [2] = new(second, second),
            }.ToFrozenDictionary())),
        ]);

        Assert.Equal([("App", 2)], EditedContributions.Bodies(new CompilationInputComparer(new AssemblyInputComparer()).Compare(Inputs(1, 1), Inputs(1, 2))));
    }

    [Fact]
    public void EachInstanceIsKeptChangedOrGone()
    {
        HashSet<(string, int)> edited = [("App", 1), ("App", 2)];
        var previous = new Dictionary<string, MethodContributionRecord>
        {
            ["Kept"] = Record(1, 5),
            ["Changed"] = Record(1, 6),
            ["Gone"] = Record(2, 7),
            ["Untouched"] = Record(3, 8),
        };
        var current = new Dictionary<string, MethodContributionRecord>
        {
            ["Kept"] = Record(1, 5),
            ["Changed"] = Record(1, 9),
            ["New"] = Record(2, 7),
            ["Untouched"] = Record(3, 0),
        };

        var compared = EditedContributions.Compare(edited, previous, current);

        Assert.Equal(1, compared.Kept);
        Assert.Equal(["Changed", "New"], compared.Changed.Order(StringComparer.Ordinal));
        Assert.Equal(["Gone"], compared.Gone);
    }

    [Fact]
    public void AChangedInstanceIsTheObstacleBeforeOneThatWentAway()
    {
        Assert.Null(new EditedContributions(2, [], []).Obstacle);
        Assert.Equal("M changed what it adds to the program", new EditedContributions(0, ["M"], ["N"]).Obstacle);
        Assert.Equal("N is no longer analyzed", new EditedContributions(0, [], ["N"]).Obstacle);
    }
}

// A by-ref analysis that reads the edited method's own effects back through calls cannot be
// replayed alone.
public sealed class ByRefCallGraphTests
{
    private static readonly Dictionary<string, ImmutableArray<string>> Callees = new()
    {
        ["A"] = ["B"],
        ["B"] = ["C", "A"],
        ["C"] = ["M"],
        ["D"] = ["D"],
    };

    [Theory]
    [InlineData("", false)]
    [InlineData("M", true)]
    [InlineData("A", true)]
    [InlineData("D", false)]
    [InlineData("E", false)]
    public void ACallReachesTheMethodThroughAnyNumberOfCalls(string from, bool reaches) =>
        Assert.Equal(reaches, ByRefCallGraph.Reaches(from.Length == 0 ? [] : [from], "M", Callees));
}

// A last compile that cannot answer, or whose kept data is damaged, declines the cutoff; any
// other failure is the compile's.
public sealed class DecliningEarlyCutoffEmitterTests
{
    private static readonly EarlyCutoffRequest Request = new(null!, null!, null!, null!);

    [Fact]
    public void TheCutoffsEmissionIsPassedOn()
    {
        var emission = new EarlyCutoffEmission([1], 1, "early cutoff: patched 1 of the last compile's functions\n");
        var inner = new Throwing(null, emission);

        Assert.Same(emission, new DecliningEarlyCutoffEmitter(inner).Emit(Request));
        Assert.Same(Request, inner.Asked);
    }

    [Fact]
    public void AnAnswerTheLastCompileLacksDeclines() =>
        Assert.Equal("early cutoff: declined (the last compile does not answer: no layout)\n",
            new DecliningEarlyCutoffEmitter(new Throwing(new UnitReplayMissException("no layout"), null)).Emit(Request).Account);

    [Fact]
    public void WhatItDeclinesIsToldWithoutTheCompilersWords() => Assert.Equal(
        ["it needs something that the last build did not keep", "the files of the last build are damaged", "Plain.Later was removed, and the app still has it",
            "Circle::Twice was removed, and the edit needs its code"],
        new Exception[] { new UnitReplayMissException("no layout"), new InvalidDataException("A unit record is corrupt."), new RemovedDefinitionException(new(0x06000004, "Later", 0x02000002, "Plain")),
            new RemainingMethodCodeException("Circle::Twice") }
            .Select(static exception => new DecliningEarlyCutoffEmitter(new Throwing(exception, null)).Emit(Request).WholeCompileReason));

    [Fact]
    public void ARemovedDefinitionThatTheLastCompileNamesDeclines() =>
        Assert.Equal("early cutoff: declined (Plain.Later was removed, and the app still has it)\n",
            new DecliningEarlyCutoffEmitter(new Throwing(new RemovedDefinitionException(new(0x06000004, "Later", 0x02000002, "Plain")), null)).Emit(Request).Account);

    [Fact]
    public void DamagedKeptDataDeclines()
    {
        var declined = new DecliningEarlyCutoffEmitter(new Throwing(new InvalidDataException("A unit record is corrupt."), null))
            .Emit(Request);

        Assert.Null(declined.Module);
        // With the whole stack trace: only it says which kept value is damaged.
        Assert.StartsWith("early cutoff: declined (the kept compile is damaged: System.IO.InvalidDataException: A unit record is corrupt.", declined.Account);
    }

    [Fact]
    public void AnyOtherFailureIsTheCompiles()
    {
        var failure = new InvalidOperationException("broken");

        Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
            new DecliningEarlyCutoffEmitter(new Throwing(failure, null)).Emit(Request)));
        Assert.Throws<ArgumentNullException>(() => new DecliningEarlyCutoffEmitter(null!));
    }

    private sealed class Throwing(Exception? failure, EarlyCutoffEmission? emission) : IEarlyCutoffEmitter
    {
        public EarlyCutoffRequest? Asked { get; private set; }

        public EarlyCutoffEmission Emit(EarlyCutoffRequest request)
        {
            Asked = request;
            return failure is null ? emission! : throw failure;
        }
    }
}
