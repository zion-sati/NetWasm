// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using System;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncSubscriptionEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    [Theory]
    [InlineData("direct", false, null, "Call SuspendDirect")]
    [InlineData("direct", true, null, "Call SuspendDirectAnywhere")]
    [InlineData("virtual", false, "LoadLocal temporary", "Call SuspendVirtual(System.Threading.Tasks.Task)")]
    [InlineData("virtual", true, "LoadLocal temporary", "Call SuspendVirtualAnywhere(System.Threading.Tasks.Task)")]
    [InlineData("task", false, "LoadLocal temporary", "Call SuspendOn(System.Threading.Tasks.Task)")]
    [InlineData("task", true, "LoadLocal temporary", "Call SuspendOnAnywhere(System.Threading.Tasks.Task)")]
    [InlineData("value task", false, "LoadLocalAddress temporary", "Call SuspendOnAt(System.Threading.Tasks.ValueTask)")]
    [InlineData("AwaitAwaiter", false, "LoadLocal temporary", "Call SuspendOnNotify<Sample.Awaiter>")]
    [InlineData("UnsafeAwaitAwaiter", false, "LoadLocal temporary", "Call SuspendOnAwaiter<Sample.Awaiter>")]
    public void SubscribesTheFrameToWhatIsAwaited(string shape, bool anywhere, string? load, string call)
    {
        var awaiter = shape.EndsWith("Awaiter", StringComparison.Ordinal);
        var site = Site(3, 0) with
        {
            Await = Method(awaiter ? shape : "Await", parameters: [Task()]),
            Awaited = awaiter ? Class("Awaiter") : Task(),
            Temporary = new(shape == "value task" ? ValueTask() : Task()),
            DirectCallOffset = shape == "direct" ? 0 : null,
            VirtualCallOffset = shape == "virtual" ? 0 : null,
            IsAwaiter = awaiter,
            ContinuesAnywhere = anywhere,
        };
        var frame = new CilBodyLocal(Class("Frame"));

        var elements = new RuntimeAsyncSubscriptionEmitter(() => _members).Emit(site, frame);

        string[] loads = load is null ? [] : [load];
        Assert.Equal([.. loads, "LoadLocal frame", "LoadInt32 3", call],
            Text(elements, (site.Temporary, "temporary"), (frame, "frame")));
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncSubscriptionEmitter(null!));
}
