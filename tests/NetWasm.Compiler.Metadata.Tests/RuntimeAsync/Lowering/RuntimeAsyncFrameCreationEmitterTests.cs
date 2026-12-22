// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;
using System;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering;

public sealed class RuntimeAsyncFrameCreationEmitterTests
{
    private readonly FakeRuntimeAsyncMembers _members = new();

    [Theory]
    [InlineData("static", new[] { "LoadNull" })]
    [InlineData("class", new[] { "LoadArgument 0" })]
    [InlineData("struct", new[] { "LoadArgument 0", "LoadObject Sample.Point", "Box Sample.Point" })]
    public void MakesTheFrameOnceWithADelegateToWhatResumingCalls(string shape, string[] target)
    {
        var frame = new CilBodyLocal(Class("Frame"));
        var resumes = Method("Run", Task(), isStatic: shape == "static",
            declaring: shape == "struct" ? Struct("Point") : Class("Owner"));

        var elements = new RuntimeAsyncFrameCreationEmitter(() => _members)
            .Emit(frame, new(Class("Frame"), [], []), resumes);

        Assert.Equal(
        [
            "LoadLocal frame", "BranchIfTrue #1", .. target, "LoadFunction Run", "NewObject .ctor(Sample.Resume)",
            "NewObject .ctor(Sample.Frame)", "StoreLocal frame", "Mark #1",
        ], Text(elements, (frame, "frame")));
    }

    [Fact]
    public void RequiresItsCollaborators() =>
        Assert.Throws<ArgumentNullException>(() => new RuntimeAsyncFrameCreationEmitter(null!));
}
