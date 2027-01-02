// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StateThreading.Counters;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.LocalValues;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Counters;

public sealed class CounterReaderTests
{
    // Local 0 of the code, with what else control can reach each label from.
    private static string Read(IntegerCode code, params string[] entered)
    {
        var body = LocalValueFixtures.Ints(code);
        var uses = new LocalUseReader().Read(body)[0];
        return string.Join(" ", new CounterReader().Read(body, entered.Select(label => code[label]).ToHashSet(), uses)
            .Select(static number => $"{number.Index}:{number.Value}"));
    }

    // Set to 1, moved on by 1, and read less 3.
    private static IntegerCode Counted() => new IntegerCode().Ld(1).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(0)
        .Load(0).Ld(3).Op(CilOperation.Subtract).Op(CilOperation.StoreArgument, 0);

    [Fact]
    public void ACounterReadLessANumberCountsFromThere() => Assert.Equal("0:-2 7:0", Read(Counted()));

    [Fact]
    public void EveryOtherNumberAroundItMovesToo()
    {
        Assert.Equal("0:-2 7:0 11:-1 14:9 18:4 21:-3", Read(Counted()
            .Load(0).Ld(2).Op(CilOperation.CompareEqual).Load(0).Ld(6).Op(CilOperation.Add).Op(CilOperation.Add)
            .Load(0).Ld(7).Go(CilOperation.BranchIfNotEqual, "end").Load(0).Ld(0).Go(CilOperation.BranchIfEqual, "end").Label("end")));
        // Down as well as up, and with what a rewrite left between.
        Assert.Equal("1:-5 11:0", Read(new IntegerCode().Op(CilOperation.Nop).Ld(0).Op(CilOperation.Nop).Store(0)
            .Load(0).Op(CilOperation.Nop).Ld(2).Op(CilOperation.Subtract).Op(CilOperation.Nop).Store(0)
            .Load(0).Ld(5).Op(CilOperation.Nop).Op(CilOperation.Subtract).Op(CilOperation.StoreArgument, 0)));
    }

    // The numbers wrap round as the local does.
    [Fact]
    public void ANumberPastTheEndGoesRound() => Assert.Equal("0:2147483645 7:0 10:-2147483646",
        Read(new IntegerCode().Ld(int.MinValue).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Load(0).Ld(3).Op(CilOperation.Subtract).Load(0).Ld(int.MaxValue).Op(CilOperation.Add).Op(CilOperation.Add)
            .Op(CilOperation.StoreArgument, 0)));

    // The first number subtracted is the start; once it is none, nothing is left to do.
    [Fact]
    public void AStartIsTheFirstNumberSubtracted()
    {
        Assert.Equal("0:-2 7:0 11:2", Read(Counted().Load(0).Ld(5).Op(CilOperation.Subtract).Op(CilOperation.StoreArgument, 0)));
        Assert.Equal("", Read(new IntegerCode().Ld(-2).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Load(0).Ld(0).Op(CilOperation.Subtract).Load(0).Ld(2).Op(CilOperation.Subtract).Op(CilOperation.Add).Op(CilOperation.StoreArgument, 0)));
        Assert.Equal("", Read(new IntegerCode().Ld(1).Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Load(0).Ld(3).Op(CilOperation.Add).Op(CilOperation.StoreArgument, 0)));
    }

    [Fact]
    public void AnyOtherStoreIsNoCounters()
    {
        IntegerCode Less3(IntegerCode code) => code.Load(0).Ld(3).Op(CilOperation.Subtract).Op(CilOperation.StoreArgument, 0);
        Assert.Equal("", Read(Less3(new IntegerCode().Ld(1).Store(0))));
        Assert.Equal("", Read(Less3(Counted().Arg(1).Store(0))));
        Assert.Equal("", Read(Less3(Counted().Load(0).Ld(2).Op(CilOperation.Multiply).Store(0))));
        Assert.Equal("", Read(Less3(Counted().Load(1).Ld(2).Op(CilOperation.Add).Store(0))));
        Assert.Equal("", Read(Less3(Counted().Load(0).Arg(1).Op(CilOperation.Add).Store(0))));
        Assert.Equal("", Read(Less3(Counted().Ld(4).Op(CilOperation.Duplicate).Store(0).Store(1))));
    }

    // An order of two numbers changes where one of them goes round, and a number no other code reads may be anything.
    [Fact]
    public void AnyOtherLoadIsNoCounters()
    {
        Assert.Equal("", Read(Counted().Load(0).Ld(2).Go(CilOperation.BranchIfLessThanSigned, "end").Label("end")));
        Assert.Equal("", Read(Counted().Load(0).Ld(2).Op(CilOperation.CompareGreaterThanSigned).Op(CilOperation.StoreArgument, 0)));
        Assert.Equal("", Read(Counted().Load(0).Op(CilOperation.StoreArgument, 0)));
        Assert.Equal("", Read(Counted().Load(0).Arg(1).Op(CilOperation.Subtract).Op(CilOperation.StoreArgument, 0)));
        Assert.Equal("", Read(Counted().Load(0).Ld(2)));
        Assert.Equal("", Read(Counted().Load(0)));
    }

    // Another path may bring another number, or another value under it.
    [Fact]
    public void CodeReachedAnotherWayIsNoCounters()
    {
        Assert.Equal("", Read(new IntegerCode().Ld(1).Label("in").Store(0).Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Load(0).Ld(3).Op(CilOperation.Subtract), "in"));
        foreach (var at in Enumerable.Range(3, 3)) Assert.Equal("", Read(Labeled(at), "in"));
        foreach (var at in Enumerable.Range(7, 2)) Assert.Equal("", Read(Labeled(at), "in"));
        // Where a pattern begins is no matter.
        foreach (var at in new[] { 0, 2, 6 }) Assert.Equal("0:-2 7:0", Read(Labeled(at), "in"));

        static IntegerCode Labeled(int at)
        {
            var code = new IntegerCode();
            Action[] steps =
            [
                () => code.Ld(1), () => code.Store(0), () => code.Load(0), () => code.Ld(1), () => code.Op(CilOperation.Add), () => code.Store(0),
                () => code.Load(0), () => code.Ld(3), () => code.Op(CilOperation.Subtract),
            ];
            for (var step = 0; step < steps.Length; step++)
            {
                if (step == at) code.Label("in");
                steps[step]();
            }
            return code;
        }
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var uses = new LocalUses([], [], []);
        Assert.Throws<ArgumentNullException>("body", () => new CounterReader().Read(null!, new HashSet<int>(), uses));
        Assert.Throws<ArgumentNullException>("entries", () => new CounterReader().Read(LocalValueFixtures.Ints(Counted()), null!, uses));
        Assert.Throws<ArgumentNullException>("uses", () => new CounterReader().Read(LocalValueFixtures.Ints(Counted()), new HashSet<int>(), null!));
    }
}
