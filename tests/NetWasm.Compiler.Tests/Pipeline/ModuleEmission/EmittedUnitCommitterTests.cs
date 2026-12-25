// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class EmittedUnitCommitterTests
{
    private readonly List<string> _steps = [];
    private readonly List<object?[]> _commits = [];

    [Fact]
    public void ACompileWithoutUnitsKeepsNothing()
    {
        Commit(null);

        Assert.Empty(_steps);
        Assert.Empty(_commits);
    }

    [Theory]
    [InlineData(null, true, false)]
    [InlineData("units", false, false)]
    [InlineData("units", true, true)]
    public void AChangeIsCommittedToItsDirectory(string? directory, bool changed, bool committed)
    {
        using var units = new CompiledUnitState(directory);
        if (changed) units.Change = new([], null, new HashSet<int>(), "nothing");

        Commit(units);

        Assert.Equal(committed ? ["emission unit commit"] : [], _steps);
        Assert.Equal(committed ? 1 : 0, _commits.Count);
        if (committed) Assert.Equal((directory, units.Change), (_commits[0][0], _commits[0][1]));
        Assert.Null(units.Kept);
    }

    [Fact]
    public void WithoutATargetNoCompileIsKept()
    {
        using var units = new CompiledUnitState(null) { FunctionIndices = [1] };

        Commit(units);

        Assert.Null(units.Kept);
    }

    private void Commit(CompiledUnitState? units) => new EmittedUnitCommitter(
        EmissionFixtures.Fake<IUnitStoreCommitter>((_, arguments) =>
        {
            _commits.Add(arguments);
            return null;
        }), new NamedSteps(_steps), new KeptLayoutReader(), new PatchableInstanceReader()).Commit(units, [1], EmissionFixtures.Layouts(), ValidationTestData.Program(),
        NetWasm.Compiler.Core.Numbering.ProgramNumbers.None);
}
