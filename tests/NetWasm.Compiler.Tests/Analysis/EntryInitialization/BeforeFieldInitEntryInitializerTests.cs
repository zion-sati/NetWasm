// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EntryInitialization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using static NetWasm.Compiler.Tests.Analysis.EntryInitialization.EntryInitializationFixture;

namespace NetWasm.Compiler.Tests.Analysis.EntryInitialization;

public sealed class BeforeFieldInitEntryInitializerTests
{
    private static readonly CilMethodBody Method = Body(Op(CilOperation.Nop), Access(A), Access(B), Access(A), Op(CilOperation.Return));
    private readonly Actors _actors = new();

    // The method's own type first, once, then the planned checks; a loop's replace its branch.
    [Fact]
    public void ThePlannedChecksGoAtTheEntryAndBeforeTheLoops()
    {
        _actors.Triggered = B;
        _actors.Entry = [Method.Instructions[1]];
        _actors.Loops[0] = [Access(Plain), Op(CilOperation.Nop)];

        var rewritten = Rewrite(Method);

        Assert.Equal([B.Type, A.Type, Plain.Type, null, A.Type, B.Type, A.Type, null],
            rewritten.Instructions.Select(instruction => (instruction.Operand as CilOperand.Entity)?.Key));
        Assert.Equal(3, rewritten.MaxStack);
        Assert.Equal(["plan entry: B", "find: B", "plan loops"], _actors.Calls);
    }

    [Fact]
    public void AnEntryCheckAloneNeedsNoDeeperStack()
    {
        _actors.Entry = [Method.Instructions[1]];

        Assert.Equal(2, Rewrite(Method).MaxStack);
        Assert.Equal(1, Rewrite(Method with { MaxStack = 0 }).MaxStack);
    }

    [Fact]
    public void NothingPlannedLeavesTheBody() => Assert.Same(Method, Rewrite(Method));

    // Off, with exception regions, in a type initializer, or with no access an entry check could serve.
    [Fact]
    public void ABodyWithoutACandidateIsNotWalked()
    {
        Assert.Same(Method, Rewrite(Method, enabled: false));
        foreach (var body in (CilMethodBody[])
            [Method with { ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 1, 1, 1, null, null)] },
                Method with { Method = Method.Method with { Name = ".cctor" } }, Body(Access(B), Op(CilOperation.Return))])
        {
            Assert.Same(body, Rewrite(body));
        }
        _actors.Checked = [Access(A)];
        Assert.Same(Method, Rewrite(Method));
        Assert.Empty(_actors.Calls);
    }

    [Fact]
    public void ABodyIsRequired() => Assert.Throws<ArgumentNullException>("body", () => Rewrite(null!));

    private CilMethodBody Rewrite(CilMethodBody body, bool enabled = true)
    {
        var program = new Program();
        return new BeforeFieldInitEntryInitializer(new ControlFlowGraphBuilderFactory().Create(), program, program, _actors, program,
            _actors, new DepthFirstWalker(), _actors, _actors, _actors, _actors, enabled).Rewrite(body);
    }

    private sealed class Actors : IEntryStaticAccessReader, IOwnTypeTriggerDecider, IEntryCheckPlanner, IFirstStaticAccessFinder,
        ILoopCheckPlanner, IInitializationCheckWriter
    {
        public ImmutableArray<CilInstruction> Checked { get; set; } = [];

        public StaticFieldOwner? Triggered { get; set; }

        public IReadOnlyList<CilInstruction> Entry { get; set; } = [];

        public Dictionary<int, List<CilInstruction>> Loops { get; } = [];

        public List<string> Calls { get; } = [];

        public ImmutableArray<CilInstruction> Read(ImmutableArray<CilInstruction> body) => Checked;

        public bool Triggers(CilMethodBody body, StaticFieldOwner owner) => owner == Triggered;

        public IReadOnlyList<CilInstruction> Plan(ControlFlowGraph graph, DepthFirstWalk walk, EntryInitializationState state)
        {
            Calls.Add($"plan entry: {(state.Checked.Contains(B.InitializationKey) ? "B" : "")}");
            return Entry;
        }

        public IReadOnlyList<CilInstruction?> Find(ControlFlowGraph graph, DepthFirstWalk walk, EntryInitializationState state)
        {
            Calls.Add($"find: {(state.Checked.Contains(B.InitializationKey) ? "B" : "")}");
            return [];
        }

        public IReadOnlyDictionary<int, List<CilInstruction>> Plan(ControlFlowGraph graph, DepthFirstWalk walk, IReadOnlyList<CilInstruction?> first)
        {
            Calls.Add("plan loops");
            return Loops;
        }

        public IReadOnlyList<CilInstruction> Write(CilInstruction access) => [access];
    }
}
