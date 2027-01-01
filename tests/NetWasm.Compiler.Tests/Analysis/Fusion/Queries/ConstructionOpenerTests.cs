// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static ObjectReplacementFixtures;
using static QueryBodies;

// A null stands for an object whose constructor works, a nop for a call that brings one.
public sealed class ConstructionOpenerTests
{
    private static readonly CilMethodBody Body = Lined(
        new CilBuilder().Op(CilOperation.LoadNull).Op(CilOperation.Pop).Op(CilOperation.LoadNull).Op(CilOperation.Pop).Op(CilOperation.Nop).Return(), 40, 41, 50, 51, 60);

    [Fact]
    public void EachObjectThatStaysAndWhoseConstructorWorksIsAQueryOfItsOwn()
    {
        var read = new WorkingConstructionReader(new Parts(), new Parts { Leaving = 0 }).Read(Body);

        Assert.Equal([(2, 50)], read.Select(static query => (Assert.Single(query.Calls), Assert.Single(query.Lines))));
    }

    [Fact]
    public void OnlyTheConstructionsAskedForAreOpened()
    {
        var parts = new Parts();

        Assert.NotNull(new ConstructionOpener(parts, parts).Open(Root, Body, [2, 4]));
        Assert.Equal([new ObjectCall(2, Constructor(1), 0) { Constructs = true }], parts.Written);
        Assert.Null(new ConstructionOpener(parts, parts).Open(Root, Body, [1, 4]));
    }

    [Fact]
    public void WhatAnOpenedCallBringsIsOpenedToo()
    {
        var parts = new Parts();
        var opened = new ConstructingCallOpener(parts, new WorkingConstructionReader(parts, parts), new ConstructionOpener(parts, parts));

        // The nop at 4 leaves a null in its line; the others' lines are not its own.
        Assert.Equal(1, opened.Open(Root, Body, [4])!.MaxStack - Body.MaxStack);
        Assert.Equal([4], parts.Written.Select(static call => call.Call));
        // A call that brings none is open all the same, and one that stays closed is not.
        Assert.Equal(CilOperation.Nop, opened.Open(Root, Body, [1])!.Instructions[1].Operation);
        Assert.Null(opened.Open(Root, Body, []));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var parts = new Parts();
        var reader = new WorkingConstructionReader(parts, parts);
        var opener = new ConstructionOpener(parts, parts);

        Assert.Throws<ArgumentNullException>("constructors", () => new WorkingConstructionReader(null!, parts));
        Assert.Throws<ArgumentNullException>("staying", () => new WorkingConstructionReader(parts, null!));
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!));
        Assert.Throws<ArgumentNullException>("constructors", () => new ConstructionOpener(null!, parts));
        Assert.Throws<ArgumentNullException>("constructions", () => new ConstructionOpener(parts, null!));
        Assert.Throws<ArgumentNullException>("body", () => opener.Open(Root, null!, []));
        Assert.Throws<ArgumentNullException>("calls", () => opener.Open(Root, Body, null!));
        Assert.Throws<ArgumentNullException>("opener", () => new ConstructingCallOpener(null!, reader, opener));
        Assert.Throws<ArgumentNullException>("made", () => new ConstructingCallOpener(parts, null!, opener));
        Assert.Throws<ArgumentNullException>("constructions", () => new ConstructingCallOpener(parts, reader, null!));
        Assert.Throws<ArgumentNullException>("body", () => new ConstructingCallOpener(parts, reader, opener).Open(Root, null!, []));
        Assert.Throws<ArgumentNullException>("calls", () => new ConstructingCallOpener(parts, reader, opener).Open(Root, Body, null!));
    }

    private sealed class Parts : IWorkingConstructorReader, IStayingObjectReader, IPlannedCallWriter, ICallOpener
    {
        public int? Leaving { get; init; }

        public IReadOnlyList<int> Read(CilMethodBody body, IReadOnlyList<int> constructions) => [.. constructions.Where(made => made != Leaving)];

        public ImmutableArray<ObjectCall> Written { get; private set; } = [];

        public MethodInstanceModel? Read(CilInstruction instruction) => instruction.Operation == CilOperation.LoadNull ? Constructor(1) : null;

        public DirectCalls Write(CilMethodBody body, ImmutableArray<ObjectCall> calls)
        {
            Written = calls;
            return new(body with { MaxStack = body.MaxStack + 1 }, []);
        }

        public CilMethodBody? Open(MethodInstanceModel method, CilMethodBody body, ImmutableHashSet<int> calls) => calls.IsEmpty
            ? null
            : body with
            {
                Instructions = [.. body.Instructions.Select(instruction => !calls.Contains(instruction.Offset) ? instruction
                    : instruction with { Operation = instruction.Operation == CilOperation.Nop ? CilOperation.LoadNull : CilOperation.Nop })],
            };
    }
}
