// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Metadata.Tests.Inputs;

public sealed class CompilationInputComparerTests
{
    private static AssemblyInputs Assembly(string name, ulong content, ulong shape = 1, params (int Token, ulong Body)[] bodies) =>
        new(name, new(content, content), new(new(shape, shape),
            bodies.ToDictionary(body => body.Token, body => new InputFingerprint(body.Body, body.Body)).ToFrozenDictionary()));

    private static AssemblyInputs WithoutDetail(string name, ulong content) => new(name, new(content, content), null);

    // Each assembly against the last compile's of its name, null for one it did not read; those gone are counted.
    [Fact]
    public void AssembliesAreComparedByNameAndTheRemovedAreCounted()
    {
        var recorder = new Recorder();

        var changes = new CompilationInputComparer(recorder).Compare(new([Assembly("App", 1), Assembly("Lib", 2), Assembly("Old", 3)]),
            new([Assembly("New", 4), Assembly("App", 5)]));

        Assert.Equal([(null, "New"), ("App", "App")], recorder.Asked);
        Assert.Equal(["New", "App"], changes.Assemblies.Select(assembly => assembly.Name));
        Assert.Equal(2, changes.Removed);
    }

    [Fact]
    public void TheSameContentIsUnchangedWhateverItsDetail() =>
        AssertChange(AssemblyInputChange.Unchanged, WithoutDetail("App", 1), Assembly("App", 1));

    [Fact]
    public void AnAssemblyTheLastCompileLackedJoins()
    {
        AssertChange(AssemblyInputChange.Joined, null, Assembly("App", 1));
        AssertChange(AssemblyInputChange.Joined, null, WithoutDetail("App", 1));
    }

    [Fact]
    public void AnAssemblyWithoutItsLastDetailIsUnknown()
    {
        AssertChange(AssemblyInputChange.Unknown, WithoutDetail("App", 1), Assembly("App", 2));
        AssertChange(AssemblyInputChange.Unknown, Assembly("App", 1), WithoutDetail("App", 2));
    }

    // Another shape, another number of bodies, and as many bodies as before but one the last compile did not have.
    [Fact]
    public void AnotherShapeOrSetOfBodiesChangesTheShape()
    {
        AssertChange(AssemblyInputChange.ShapeChanged, Assembly("App", 1), Assembly("App", 2, shape: 2));
        AssertChange(AssemblyInputChange.ShapeChanged, Assembly("App", 1), Assembly("App", 2, 1, (0x06000001, 1)));
        AssertChange(AssemblyInputChange.ShapeChanged, Assembly("App", 1, 1, (0x06000001, 1)), Assembly("App", 2, 1, (0x06000002, 1)));
    }

    [Fact]
    public void EditedBodiesAreNamedInOrder() =>
        AssertChange(AssemblyInputChange.BodiesChanged, Assembly("App", 1, 1, (0x06000003, 1), (0x06000001, 1), (0x06000002, 1)),
            Assembly("App", 2, 1, (0x06000003, 2), (0x06000001, 3), (0x06000002, 1)), 0x06000001, 0x06000003);

    [Fact]
    public void ItsInputsAreRequired()
    {
        Assert.Throws<ArgumentNullException>("assemblies", () => new CompilationInputComparer(null!));
        var comparer = new CompilationInputComparer(new Recorder());
        Assert.Throws<ArgumentNullException>("previous", () => comparer.Compare(null!, CompilationInputs.Empty));
        Assert.Throws<ArgumentNullException>("current", () => comparer.Compare(CompilationInputs.Empty, null!));
        Assert.Throws<ArgumentNullException>("current", () => new AssemblyInputComparer().Compare(null, null!));
    }

    private static void AssertChange(AssemblyInputChange change, AssemblyInputs? previous, AssemblyInputs current, params int[] bodies)
    {
        var delta = new AssemblyInputComparer().Compare(previous, current);
        Assert.Equal(("App", change), (delta.Name, delta.Change));
        Assert.Equal(bodies, delta.ChangedBodies);
    }

    private sealed class Recorder : IAssemblyInputComparer
    {
        public List<(string? Previous, string Current)> Asked { get; } = [];

        public AssemblyInputDelta Compare(AssemblyInputs? previous, AssemblyInputs current)
        {
            Asked.Add((previous?.Name, current.Name));
            return new(current.Name, AssemblyInputChange.Unchanged, []);
        }
    }
}
