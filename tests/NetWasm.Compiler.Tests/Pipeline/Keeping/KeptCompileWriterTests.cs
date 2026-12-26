// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler.Tests.Pipeline.Keeping;

public sealed class KeptCompileWriterTests
{
    private static readonly UnitKeptCompile Compile = new([1], [2], [], [4]);

    private readonly List<object?[]> _dropped = [];

    [Fact]
    public void ACompileIsKeptInItsDirectory()
    {
        var kept = new List<object?[]>();

        new KeptCompileWriter(StageFixtures.Recording<IUnitKeptCompileCommitter>(kept), new KeepObstacleReader(), Dropper()).Write("units", static () => Compile);

        Assert.Equal([["units", Compile]], kept);
        Assert.Empty(_dropped);
    }

    // Whether it fails as it is made or as it is written.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACompileThatCannotBeKeptIsDropped(bool written)
    {
        var full = new IOException("No space left on device");
        var writer = new KeptCompileWriter(EmissionFixtures.Fake<IUnitKeptCompileCommitter>((_, _) => throw full), new KeepObstacleReader(), Dropper());

        writer.Write("units", () => written ? Compile : throw full);

        Assert.Equal([["units", "No space left on device"]], _dropped);
        Assert.Throws<InvalidOperationException>(() => writer.Write("units", static () => throw new InvalidOperationException("a defect")));
    }

    [Fact]
    public void OnlyAFullMachineOrStoreIsAnObstacle()
    {
        var reader = new KeepObstacleReader();

        Assert.Equal("the compiler ran out of memory", reader.Read(new InsufficientMemoryException()));
        Assert.Equal("denied", reader.Read(new UnauthorizedAccessException("denied")));
        Assert.Contains("1,234 bytes", reader.Read(new UnitPlansTooLargeException(1234)), StringComparison.Ordinal);
        Assert.Null(reader.Read(new InvalidOperationException("a defect")));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!));
    }

    [Fact]
    public void ADroppedCompileIsRemovedWithAWarning()
    {
        var removed = new List<object?[]>();
        var log = new WarningLog();

        new KeptCompileDropper(StageFixtures.Recording<IUnitKeptCompileRemover>(removed), log.For<KeptCompileDropper>()).Drop("units", "it is too large");

        Assert.Equal([["units"]], removed);
        var warning = Assert.Single(log.Warnings);
        Assert.Equal("NW1030", warning.Id);
        Assert.Contains("could not be kept for it: it is too large.", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsItsCollaboratorsAndInputs()
    {
        var (compiles, obstacles) = (StageFixtures.Silent<IUnitKeptCompileCommitter>(), new KeepObstacleReader());
        Assert.Throws<ArgumentNullException>("compiles", () => new KeptCompileWriter(null!, obstacles, Dropper()));
        Assert.Throws<ArgumentNullException>("obstacles", () => new KeptCompileWriter(compiles, null!, Dropper()));
        Assert.Throws<ArgumentNullException>("dropper", () => new KeptCompileWriter(compiles, obstacles, null!));
        Assert.Throws<ArgumentNullException>("compile", () => new KeptCompileWriter(compiles, obstacles, Dropper()).Write("units", null!));
        Assert.Throws<ArgumentNullException>("compiles", () => new KeptCompileDropper(null!, null!));
        Assert.Throws<ArgumentNullException>("logger", () => new KeptCompileDropper(StageFixtures.Silent<IUnitKeptCompileRemover>(), null!));
    }

    private IKeptCompileDropper Dropper() => StageFixtures.Recording<IKeptCompileDropper>(_dropped);
}
