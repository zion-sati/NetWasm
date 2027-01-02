// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

public sealed class EmittedUnitCommitterTests
{
    private readonly List<string> _steps = [];
    private readonly List<object?[]> _commits = [];
    private readonly List<string> _invalidated = [];
    private Exception? _failure;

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
        // The compile kept is not read with other units, so it goes first.
        Assert.Equal(committed ? [directory!] : [], _invalidated);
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

    // The module is made by now: a store that takes nothing more costs the next build its reuse, not this one its output.
    [Fact]
    public void AStoreThatCannotBeWrittenIsAnObstacle()
    {
        _failure = new IOException("No space left on device");
        using var units = new CompiledUnitState("units") { Change = new([], null, new HashSet<int>(), "nothing") };

        Commit(units);

        Assert.Equal("No space left on device", units.KeepObstacle);
        _commits.Clear();
        _failure = new InvalidOperationException("a defect");
        Assert.Throws<InvalidOperationException>(() => Commit(units));
    }

    private void Commit(CompiledUnitState? units) => new EmittedUnitCommitter(
        EmissionFixtures.Fake<IUnitKeptCompileInvalidator>((_, arguments) =>
        {
            Assert.Empty(_commits);
            _invalidated.Add((string)arguments[0]!);
            return null;
        }),
        EmissionFixtures.Fake<IUnitStoreCommitter>((_, arguments) =>
        {
            _commits.Add(arguments);
            return _failure is null ? null : throw _failure;
        }), new NamedSteps(_steps), new KeptLayoutReader(), new UnitlessAnswerAdder(), new PatchableInstanceReader(), new UncompiledMethodSelector(), new TypeCaseReader([]), new PlannedTypeLister(), new UnitPlanMemoryPolicy(), new KeepObstacleReader()).Commit(units, [1], EmissionFixtures.Layouts(), ValidationTestData.Program(),
        NetWasm.Compiler.Core.Numbering.ProgramNumbers.None, EditedMethodFixtures.Metadata());
}
