// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

public sealed class InputChangeReportWriterTests
{
    private readonly InputChangeReportWriter _writer = new();

    [Fact]
    public void EachChangedAssemblyIsALineAndTheRestACount() =>
        Assert.Equal(
            "App: BodiesChanged 2 (0x06000001, 0x0600000a)\nLib: ShapeChanged\n1 unchanged, 3 removed; shape changed\n",
            _writer.Write(new(
            [
                new("App", AssemblyInputChange.BodiesChanged, [0x06000001, 0x0600000a]),
                new("Core", AssemblyInputChange.Unchanged, []),
                new("Lib", AssemblyInputChange.ShapeChanged, []),
            ], 3)));

    [Theory]
    [InlineData(AssemblyInputChange.Unchanged, 0, true)]
    [InlineData(AssemblyInputChange.BodiesChanged, 0, true)]
    [InlineData(AssemblyInputChange.ShapeChanged, 0, false)]
    [InlineData(AssemblyInputChange.Unknown, 0, false)]
    [InlineData(AssemblyInputChange.Joined, 0, false)]
    [InlineData(AssemblyInputChange.Unchanged, 1, false)]
    public void OnlyUnchangedAndEditedAssembliesAreBodiesOnly(AssemblyInputChange change, int removed, bool bodiesOnly)
    {
        var changes = new CompilationInputChanges([new("App", change, [])], removed);

        Assert.Equal(bodiesOnly, changes.IsBodiesOnly);
        Assert.EndsWith(bodiesOnly ? "; bodies only\n" : "; shape changed\n", _writer.Write(changes), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AssemblyInputChange.Extended)]
    [InlineData(AssemblyInputChange.Reannotated)]
    public void WhatAnAssemblyGainedIsListed(AssemblyInputChange change) =>
        Assert.Equal($"App: {change} 1 (0x06000001), added 1 (0x06000002)\n0 unchanged, 0 removed; extended\n",
            _writer.Write(new([new("App", change, [0x06000001]) { Added = [0x06000002] }], 0)));

    [Fact]
    public void WhatAnAssemblyLostAndGotBackIsListed() =>
        Assert.Equal("App: BodiesChanged 0 (), back 1 (0x06000002), removed Plain.Old, Lost\n0 unchanged, 0 removed; bodies only\n",
            _writer.Write(new([new("App", AssemblyInputChange.BodiesChanged, [])
            {
                Returned = [0x06000002],
                Removed = [new(0x04000001, "Old", 0x02000002, "Plain"), new(0x02000003, "Lost", 0x02000003, "Lost")],
            }], 0)));

    [Fact]
    public void ChangesAreRequired() => Assert.Throws<ArgumentNullException>("changes", () => _writer.Write(null!));
}
