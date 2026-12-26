// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.Keeping;
using NetWasm.Compiler.Pipeline.KeptPrograms;
using NetWasm.Compiler.Pipeline.Stages;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using NetWasm.Compiler.Wasm.Units;
using static NetWasm.Compiler.Tests.Pipeline.KeptPrograms.KeptProgramFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.KeptPrograms;

public sealed class KeptProgramRecorderTests
{
    private static readonly ReachableProgram Program = Kept((Edited, ["text"]));
    private static readonly UnitQueryIdentities Names = UnitQueryIdentities.Of([]);

    [Fact]
    public void AProgramIsKeptWithWhatItsBodiesName()
    {
        var expected = new UnitModelWriter();
        expected.Int(7);
        expected.Int(8);

        Assert.Equal(expected.ToArray(), Record(null, long.MaxValue).SelectMany(static piece => piece.ToArray()));
    }

    [Fact]
    public void AProgramTheNextCompileCannotStartFromIsNotKept() => Assert.Empty(Record("reason", long.MaxValue));

    [Fact]
    public void AProgramThatDoesNotFitIsNotKept() => Assert.Empty(Record(null, 0));

    [Fact]
    public void AFaultIsReported() =>
        Assert.Throws<InvalidOperationException>(() => Record(null, long.MaxValue, new InvalidOperationException()));

    private static ImmutableArray<ReadOnlyMemory<byte>> Record(string? obstacle, long room, Exception? fault = null) => new KeptProgramRecorder(
        EmissionFixtures.Fake<IKeptProgramObstacleFinder>((_, _) => obstacle),
        EmissionFixtures.Fake<IKeptProgramSerializer>((_, arguments) =>
        {
            Assert.Same(Program, arguments[0]);
            if (fault is not null) throw fault;
            Assert.Same(NoRuntimeIntrinsics.Instance, arguments[1]);
            ((KeptProgramWriter)arguments[2]!).Int(7);
            return null;
        }),
        EmissionFixtures.Fake<IKeptIdentityPlanner>((_, _) => Names),
        EmissionFixtures.Fake<IKeptIdentityWriter>((_, arguments) =>
        {
            Assert.Same(Names, arguments[0]);
            ((KeptProgramWriter)arguments[1]!).Int(8);
            return null;
        }),
        new KeptProgramWriterFactory(new Room(room)), new KeepObstacleReader()).Record(EmissionFixtures.Options, Program, NoRuntimeIntrinsics.Instance);

    private sealed class Room(long bytes) : IUnitPlanSizePolicy
    {
        public bool Allows(long length) => length <= bytes;
    }
}
