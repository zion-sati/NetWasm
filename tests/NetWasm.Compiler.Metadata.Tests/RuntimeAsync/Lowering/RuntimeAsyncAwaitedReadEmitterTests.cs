// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncAwaitedReadEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    [Theory]
    [InlineData(false, "LoadLocal temporary", "Call GetResult(System.Threading.Tasks.Task)")]
    [InlineData(true, "LoadLocalAddress temporary", "Call GetResultAt(System.Threading.Tasks.ValueTask)")]
    public void ReadsAValueTaskThroughItsAddressAndATaskByItsReference(bool isValueTask, string load, string call)
    {
        var site = Site(1, 0) with { Temporary = new(isValueTask ? ValueTask() : Task()) };

        var elements = new RuntimeAsyncAwaitedReadEmitter(() => _members).Emit(site, "GetResult");

        Assert.Equal([load, call], Text(elements, (site.Temporary, "temporary")));
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncAwaitedReadEmitter(null!));
}
