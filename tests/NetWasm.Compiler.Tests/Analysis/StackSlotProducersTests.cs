// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class StackSlotProducersTests
{
    private static readonly AssemblyIdentity Assembly = new("ProducerTests");
    private static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "", "Owner", false);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);

    [Fact]
    public void FindsAProducerThatConsumesItsArguments()
    {
        var producers = Producers(
            [
                Constant(0), new(1, 2, CilOperation.NewObject, Call(Void, Int32)), Constant(2),
                Store(3, 1), Store(4, 0),
            ],
            [], [CliValueKind.I4], [CliValueKind.ValueType], [CliValueKind.ValueType, CliValueKind.I4], [CliValueKind.ValueType]);

        Assert.Equal(1, producers.FindTop(4));
        Assert.Equal(2, producers.FindTop(3));
    }

    // ldfld reads the object below it and pushes one value, so the search
    // stops at it although the stack there is deeper than the slot.
    [Fact]
    public void FindsAFieldLoadPastAnUnrelatedStore()
    {
        var producers = Producers(
            [
                new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(0)),
                new(1, 2, CilOperation.LoadField, new CilOperand.Entity(new(Assembly, 0x04000001))),
                Constant(2), Store(3, 0), new(4, 5, CilOperation.Pop, new CilOperand.None()),
            ],
            [], [CliValueKind.ManagedReference], [CliValueKind.ManagedReference],
            [CliValueKind.ManagedReference, CliValueKind.I4], [CliValueKind.ManagedReference]);

        Assert.Equal(1, producers.FindTop(4));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void ACallPushesItsResultOrNothing(bool result, int producer)
    {
        var producers = Producers(
            [Constant(0), new(1, 2, CilOperation.Call, Call(result ? Int32 : Void)), Store(2, 0)],
            [], [CliValueKind.I4], result ? [CliValueKind.I4, CliValueKind.I4] : [CliValueKind.I4]);

        Assert.Equal(producer, producers.FindTop(2));
    }

    [Fact]
    public void AnInstructionThatMayPushStopsTheSearchBelowIt()
    {
        var producers = Producers(
            [Constant(0), new(1, 2, CilOperation.Call, new CilOperand.None()), Store(2, 0)],
            [], [CliValueKind.I4], [CliValueKind.I4]);

        Assert.Null(producers.FindTop(2));
    }

    [Fact]
    public void ADuplicateProducesItsCopyAndReadsTheOriginal()
    {
        var producers = Producers(
            [Constant(0), new(1, 2, CilOperation.Duplicate, new CilOperand.None()), Store(2, 0)],
            [], [CliValueKind.I4], [CliValueKind.I4, CliValueKind.I4]);

        Assert.Equal(1, producers.FindTop(2));
        Assert.Null(producers.Find(2, 0));
        // Asked for, the dup also answers for the copy it leaves below.
        Assert.Equal(1, producers.Find(2, 0, duplicates: true));
        Assert.Equal(0, producers.Find(1, 0, duplicates: true));
    }

    [Fact]
    public void AnotherEntryOrAnUnknownStackStopsTheSearch()
    {
        var entered = Producers(
            [Constant(0), Store(1, 0), new(2, 3, CilOperation.Branch, new CilOperand.BranchTarget(1))],
            [], [CliValueKind.I4], []);
        var unknown = new StackSlotProducers(
            Body([Constant(0), Store(1, 0)]),
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty.Add(1, [CliValueKind.I4]));

        Assert.True(entered.Enters(1));
        Assert.Null(entered.FindTop(1));
        Assert.Null(unknown.FindTop(1));
        Assert.Null(unknown.FindTop(0));
    }

    // A switch may fall through as a conditional branch does: a walk that crosses no branch stops at it.
    [Fact]
    public void ASwitchStopsAWalkThatCrossesNoBranch()
    {
        ImmutableArray<CilInstruction> instructions =
        [
            Constant(0),
            new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(2, 3, CilOperation.Switch, new CilOperand.SwitchTargets([4])),
            Store(3, 0),
            new(4, 5, CilOperation.Return, new CilOperand.None()),
        ];
        var producers = new StackSlotProducers(Body(instructions), new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [CliValueKind.I4],
            [2] = [CliValueKind.I4, CliValueKind.I4],
            [3] = [CliValueKind.I4],
            [4] = [],
        }.ToImmutableDictionary());

        Assert.Null(producers.FindTop(3, acrossBranches: false));
    }

    // Past a bounds check's branch around its throw, the walk continues at the
    // branch: only it reaches the instruction after the throw. A second branch
    // or an exception region that starts there reaches it too, so the walk stops.
    [Theory]
    [InlineData("branch", 0)]
    [InlineData("second branch", null)]
    [InlineData("filter", null)]
    public void TheWalkCrossesOnlyABranchNothingElseEnters(string other, int? producer)
    {
        ImmutableArray<CilInstruction> instructions =
        [
            Constant(0),
            new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
            new(3, 4, CilOperation.LoadNull, new CilOperand.None()),
            new(4, 5, CilOperation.Throw, new CilOperand.None()),
            Store(5, 0),
            new(6, 7, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            new(7, 8, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(other == "second branch" ? 5 : 8)),
            new(8, 9, CilOperation.Return, new CilOperand.None()),
        ];
        var body = Body(instructions) with
        {
            ExceptionRegions = other switch
            {
                "filter" => [new(CilExceptionRegionKind.Filter, 0, 1, 6, 2, null, 5)],
                _ => [],
            },
        };
        var producers = new StackSlotProducers(body, new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [CliValueKind.I4],
            [2] = [CliValueKind.I4, CliValueKind.I4],
            [3] = [CliValueKind.I4],
            [4] = [CliValueKind.I4, CliValueKind.ManagedReference],
            [5] = [CliValueKind.I4],
            [6] = [],
            [7] = [CliValueKind.I4],
            [8] = [],
        }.ToImmutableDictionary());

        Assert.Equal(producer, producers.FindTop(5, acrossBranches: true));
    }

    // Across throw paths, the walk crosses a branch only when the path it skips throws using nothing already on the
    // stack, as an inlined bounds check's does; then the value it finds has no other use.
    [Theory]
    [InlineData("throws", 0)]
    [InlineData("consumes the value", null)]
    [InlineData("throws the value", null)]
    [InlineData("branches", null)]
    [InlineData("ends in a branch", null)]
    [InlineData("pushes an unknown count", null)]
    [InlineData("has no stack", null)]
    public void TheWalkCrossesOnlyAThrowPathThatLeavesTheStack(string path, int? producer)
    {
        // 0: the value, 1-2: the branch around the path, then the path, its target storing the value, and a return.
        CilInstruction[] skipped = path switch
        {
            "consumes the value" =>
            [
                new(3, 4, CilOperation.Pop, new CilOperand.None()),
                new(4, 5, CilOperation.LoadNull, new CilOperand.None()),
                new(5, 6, CilOperation.Throw, new CilOperand.None()),
            ],
            "throws the value" => [new(3, 4, CilOperation.Throw, new CilOperand.None())],
            "branches" =>
            [
                new(3, 4, CilOperation.LoadNull, new CilOperand.None()),
                new(4, 5, CilOperation.Branch, new CilOperand.BranchTarget(7)),
                new(5, 6, CilOperation.Throw, new CilOperand.None()),
            ],
            "ends in a branch" =>
            [
                new(3, 4, CilOperation.LoadNull, new CilOperand.None()),
                new(4, 5, CilOperation.Branch, new CilOperand.BranchTarget(6)),
            ],
            "pushes an unknown count" =>
            [
                new(3, 4, CilOperation.Call, new CilOperand.None()),
                new(4, 5, CilOperation.LoadNull, new CilOperand.None()),
                new(5, 6, CilOperation.Throw, new CilOperand.None()),
            ],
            _ =>
            [
                new(3, 4, CilOperation.LoadNull, new CilOperand.None()),
                new(4, 5, CilOperation.Throw, new CilOperand.None()),
            ],
        };
        var target = 3 + skipped.Length;
        ImmutableArray<CilInstruction> instructions =
        [
            Constant(0),
            new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            new(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(target)),
            .. skipped,
            Store(target, 0),
            new(target + 1, target + 2, CilOperation.Return, new CilOperand.None()),
        ];
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [CliValueKind.I4],
            [2] = [CliValueKind.I4, CliValueKind.I4],
            [target] = [CliValueKind.I4],
            [target + 1] = [],
        };
        // Each skipped instruction's entry stack, from the depth the branch leaves.
        ImmutableArray<CliValueKind> depth = [CliValueKind.I4];
        foreach (var instruction in skipped)
        {
            if (path != "has no stack" || instruction.Offset != 4) stacks[instruction.Offset] = depth;
            depth = instruction.Operation switch
            {
                CilOperation.Pop => depth.RemoveAt(depth.Length - 1),
                CilOperation.LoadNull or CilOperation.Call => depth.Add(CliValueKind.ManagedReference),
                _ => depth,
            };
        }
        var producers = new StackSlotProducers(Body(instructions), stacks.ToImmutableDictionary());

        Assert.Equal(producer, producers.FindTop(target, acrossThrowPaths: true));
        Assert.Equal(producer, producers.Find(target, 0, acrossThrowPaths: true));
        // Without a crossing the walk stops at the branch's target.
        Assert.Null(producers.FindTop(target));
    }

    // Across throw paths, the walk also crosses a conditional branch the consumer falls through from, when the branch's
    // target, which only it reaches, throws using nothing already on the stack: the value below the branch's operand
    // then reaches only the consumer. Any other target keeps the walk at the branch.
    [Theory]
    [InlineData("throws", 0)]
    [InlineData("a switch", null)]
    [InlineData("a target past the body", null)]
    [InlineData("a target also fallen into", null)]
    [InlineData("a target with no stack", null)]
    [InlineData("a throw with no stack", null)]
    [InlineData("entered on the way", null)]
    [InlineData("throws the value", null)]
    [InlineData("branches", null)]
    [InlineData("pushes an unknown count", null)]
    [InlineData("consumes the value", null)]
    [InlineData("runs off the end", null)]
    public void TheWalkCrossesABranchWhoseTargetThrowsLeavingTheStack(string target, int? producer)
    {
        // 0: the value, 1-2: the branch, 3: the consumer storing the value, 4: a return (or a fall into the target),
        // then the target's path from 5.
        var branch = target switch
        {
            "a switch" => new CilInstruction(2, 3, CilOperation.Switch, new CilOperand.SwitchTargets([5])),
            "a target past the body" => new CilInstruction(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(50)),
            _ => new CilInstruction(2, 3, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(5)),
        };
        CilInstruction[] path = target switch
        {
            "throws the value" => [new(5, 6, CilOperation.Throw, new CilOperand.None())],
            "branches" => [new(5, 6, CilOperation.LoadNull, new CilOperand.None()), new(6, 7, CilOperation.Branch, new CilOperand.BranchTarget(4))],
            "pushes an unknown count" => [new(5, 6, CilOperation.Call, new CilOperand.None()), new(6, 7, CilOperation.Throw, new CilOperand.None())],
            "consumes the value" => [new(5, 6, CilOperation.Pop, new CilOperand.None()), new(6, 7, CilOperation.LoadNull, new CilOperand.None()),
                new(7, 8, CilOperation.Throw, new CilOperand.None())],
            "runs off the end" => [new(5, 6, CilOperation.LoadNull, new CilOperand.None())],
            _ => [new(5, 6, CilOperation.LoadNull, new CilOperand.None()), new(6, 7, CilOperation.Throw, new CilOperand.None())],
        };
        ImmutableArray<CilInstruction> instructions =
        [
            Constant(0),
            new(1, 2, CilOperation.LoadArgument, new CilOperand.Index(0)),
            branch,
            Store(3, 0),
            target == "a target also fallen into"
                ? new(4, 5, CilOperation.LoadInt32, new CilOperand.ConstantI4(1))
                : new(4, 5, CilOperation.Return, new CilOperand.None()),
            .. path,
            // A branch into the path's throw: another way in.
            .. target == "entered on the way" ? [new CilInstruction(7, 8, CilOperation.Branch, new CilOperand.BranchTarget(6))] : Array.Empty<CilInstruction>(),
        ];
        var stacks = new Dictionary<int, ImmutableArray<CliValueKind>>
        {
            [0] = [],
            [1] = [CliValueKind.I4],
            [2] = [CliValueKind.I4, CliValueKind.I4],
            [3] = [CliValueKind.I4],
            [4] = [],
        };
        ImmutableArray<CliValueKind> depth = [CliValueKind.I4];
        foreach (var instruction in path)
        {
            if (target != "a target with no stack" && !(target == "a throw with no stack" && instruction.Operation == CilOperation.Throw))
                stacks[instruction.Offset] = depth;
            depth = instruction.Operation switch
            {
                CilOperation.Pop => depth.RemoveAt(depth.Length - 1),
                CilOperation.LoadNull or CilOperation.Call => depth.Add(CliValueKind.ManagedReference),
                _ => depth,
            };
        }
        var producers = new StackSlotProducers(Body(instructions), stacks.ToImmutableDictionary());

        Assert.Equal(producer, producers.FindTop(3, acrossThrowPaths: true));
        Assert.Null(producers.FindTop(3));
    }

    private static CilInstruction Constant(int offset) => new(offset, offset + 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(offset));

    private static CilInstruction Store(int offset, int local) => new(offset, offset + 1, CilOperation.StoreLocal, new CilOperand.Index(local));

    private static CilOperand.MethodInstance Call(CliTypeIdentity result, params CliTypeIdentity[] parameters)
    {
        var signature = MethodSignatureModel.Create(result, parameters);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Callee", true, signature, 1);
        return new CilOperand.MethodInstance(new(definition, Owner, [], signature));
    }

    private static CilMethodBody Body(ImmutableArray<CilInstruction> instructions) => new(
        new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000001), "Caller", true,
            MethodSignatureModel.Create(Void), 1),
        2,
        [CliValueKind.I4, CliValueKind.I4],
        instructions);

    private static StackSlotProducers Producers(
        ImmutableArray<CilInstruction> instructions,
        params ImmutableArray<CliValueKind>[] stacks) => new(
        Body(instructions),
        stacks.Select((stack, offset) => (stack, offset)).ToImmutableDictionary(pair => pair.offset, pair => pair.stack));
}
