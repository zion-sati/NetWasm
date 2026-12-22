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

public sealed class KickoffAwaitBuilderTests
{
    private readonly RecordingMembers _members = new(Method("Helper", Struct("Configured")));
    private readonly RecordingLayout _layout = new();

    private CilMethodBody Build(MethodInstanceModel kickoff, CilMethodBody body) =>
        new KickoffAwaitBuilder(() => _members, _layout).Build(kickoff, body);

    [Fact]
    public void ATaskIsConfiguredAndAwaitedBeforeTheReturn()
    {
        var kickoff = Method("Run", Task());

        Assert.Same(RecordingLayout.Laid, Build(kickoff, Body((CilOperation.LoadNull, None), (CilOperation.Return, None))));

        var (draft, method, maxStack) = Assert.Single(_layout.Drafts);
        Assert.Same(kickoff, method);
        Assert.Equal(6, maxStack);
        Assert.Empty(draft.Locals);
        Assert.Equal(["Mark #1", "LoadNull", "Mark #2", "LoadInt32 0", "CallVirtual Helper", "Call Helper", "Return", "Mark #3"],
            Text(draft.Elements));
        Assert.Equal(1, draft.Elements[5].Source);
        Assert.Equal(
            [new RuntimeAsyncMember.ConfigureAwait(Task()), new RuntimeAsyncMember.AsyncHelpersForAwaited("Await", Struct("Configured"))],
            _members.Asked);
    }

    // A value task's ConfigureAwait takes its address.
    [Fact]
    public void AValueTaskGoesThroughATemporary()
    {
        Build(Method("Run", ValueTask()), Body((CilOperation.Return, None)));

        var draft = Assert.Single(_layout.Drafts).Draft;
        var temporary = Assert.Single(draft.Locals);
        Assert.Equal(ValueTask(), temporary.Type);
        Assert.Equal(["Mark #1", "StoreLocal task", "LoadLocalAddress task", "LoadInt32 0", "Call Helper", "Call Helper", "Return", "Mark #2"],
            Text(draft.Elements, (temporary, "task")));
    }

    [Fact]
    public void AKickoffAndItsBodyAreRequired()
    {
        Assert.Throws<ArgumentNullException>("kickoff", () => Build(null!, Body()));
        Assert.Throws<ArgumentNullException>("kickoffBody", () => Build(Method("Run", Task()), null!));
    }
}
