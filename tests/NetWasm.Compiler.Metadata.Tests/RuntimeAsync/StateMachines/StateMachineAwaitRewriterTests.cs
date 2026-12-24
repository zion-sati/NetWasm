// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines.StateMachineFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.StateMachines;

public sealed class StateMachineAwaitRewriterTests
{
    private readonly Readers _readers = new();
    private readonly RecordingMembers _members = new(Method("Helper"));
    private readonly MoveNextRewrite _rewrite = new(19);

    private bool Rewrite(ImmutableArray<CilInstruction> code) =>
        new StateMachineAwaitRewriter(() => _members, _readers, _readers, new InstructionDropper()).Rewrite(
            Body(code) with { LocalSignatureTypes = [Integer, Class("Awaiter"), Task()] }, 12, 0, Positions(code), [true], _rewrite, true);

    [Fact]
    public void AnAwaitNotReadIsNotRewritten()
    {
        _readers.Suspension = null;

        Assert.False(Rewrite(Awaiting(Task())));
        Assert.Empty(Marked(_rewrite.Removed));
        Assert.Empty(_members.Asked);
    }

    // The awaitable's own Await takes its GetAwaiter's place; the machine's address before GetResult stays, but nothing
    // may branch to it.
    [Fact]
    public void AKnownAwaitableIsAwaitedItself()
    {
        _readers.Awaitable = new(2, Task());

        Assert.True(Rewrite(Awaiting(Task())));

        Assert.Equal([.. Enumerable.Range(3, 12), 16, 17], Marked(_rewrite.Removed));
        Assert.Equal(Enumerable.Range(3, 15), Marked(_rewrite.Blocked));
        Assert.Equal(new RuntimeAsyncMember.AsyncHelpersForAwaited("Await", Task()), Assert.Single(_members.Asked));
        Assert.Equal(["Call Helper"], Text(Assert.Single(_rewrite.Replaced, item => item.Key == 2).Value));
    }

    [Theory]
    [InlineData("AwaitUnsafeOnCompleted", "UnsafeAwaitAwaiter")]
    [InlineData("AwaitOnCompleted", "AwaitAwaiter")]
    public void AnyOtherAwaiterIsAwaitedAfterItsTest(string builderCall, string helper)
    {
        Assert.True(Rewrite(With(Awaiting(Task()), 12, CilOperation.Call, Calls(builderCall, Builder))));

        Assert.Equal(Enumerable.Range(7, 8), Marked(_rewrite.Removed));
        Assert.Equal(Enumerable.Range(7, 8), Marked(_rewrite.Blocked));
        var asked = Assert.IsType<RuntimeAsyncMember.AsyncHelpersNamed>(Assert.Single(_members.Asked));
        Assert.Equal(helper, asked.Name);
        Assert.Equal([Class("Awaiter")], asked.MethodArguments);
        Assert.Equal(["LoadLocal 1", "Call Helper"], Text(Assert.Single(_rewrite.Replaced, item => item.Key == 7).Value));
    }

    [Fact]
    public void ABodyAndARewriteAreRequired()
    {
        var rewriter = new StateMachineAwaitRewriter(() => _members, _readers, _readers, new InstructionDropper());
        Assert.Throws<ArgumentNullException>("moveNext", () => rewriter.Rewrite(null!, 0, 0, Positions([]), [], _rewrite, false));
        Assert.Throws<ArgumentNullException>("rewrite", () => rewriter.Rewrite(Body(Awaiting(Task())), 0, 0, Positions([]), [], null!, false));
    }

    private sealed class Readers : IAwaitSuspensionReader, IKnownAwaitableReader
    {
        public AwaitSuspension? Suspension { get; set; } = StateMachineFixtures.Suspension;

        public KnownAwaitable? Awaitable { get; set; }

        public AwaitSuspension? Read(ImmutableArray<CilInstruction> instructions, int call, int stateLocal, IReadOnlyDictionary<int, int> positions)
        {
            Assert.Equal((12, 0, 19), (call, stateLocal, positions.Count));
            return Suspension;
        }

        public KnownAwaitable? Read(ImmutableArray<CilInstruction> instructions, AwaitSuspension suspension, bool[] temporaries, bool fieldsStay)
        {
            Assert.Equal(Suspension, suspension);
            Assert.Equal([true], temporaries);
            Assert.True(fieldsStay);
            return Awaitable;
        }
    }
}
