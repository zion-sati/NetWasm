// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// Each body records the never-null fields it loads; a body whose record changes, either way, drops its bounds proof, and
// one whose record stays is left as it is. NeverNullFieldCorpusTests covers what C# programs reach.
public sealed class NeverNullFieldProgramReducerTests
{
    private static readonly AssemblyIdentity Fixture = new("NeverNullFields");
    private static readonly EntityKey Items = new(Fixture, 0x04000001);
    private static readonly EntityKey Other = new(Fixture, 0x04000002);

    [Fact]
    public void ABodyRecordsTheNeverNullFieldsItLoadsAndDropsItsProof()
    {
        var reduced = Assert.Single(Reduce([Items], Body([])));

        Assert.Equal([Items], reduced.NonNullFields);
        Assert.Null(reduced.ArrayBoundsProof);
    }

    [Fact]
    public void ABodyWhoseRecordStaysIsLeftAlone()
    {
        Assert.Empty(Reduce([Items], Body([Items])));
        Assert.Empty(Reduce([], Body([])));
        Assert.Empty(Reduce([Other], Body([])));
    }

    // A field a later round no longer finds never-null leaves the body's record, and the proof that may have relied on it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFieldNoLongerFoundLeavesTheRecordAndTheProof(bool othersFound)
    {
        var reduced = Assert.Single(Reduce(othersFound ? [Other] : [], Body([Items])));

        Assert.Empty(reduced.NonNullFields);
        Assert.Null(reduced.ArrayBoundsProof);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new NeverNullFieldProgramReducer(null!));
        var reducer = new NeverNullFieldProgramReducer(new Finder([]));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => reducer.Reduce(Program(Body([])), null!));
    }

    private static ImmutableArray<CilMethodBody> Reduce(EntityKey[] never, ManagedMethodBody body) =>
        [.. new NeverNullFieldProgramReducer(new Finder(never)).Reduce(Program(body), ReachabilityRoots.Empty).Values];

    // static object Read() => Holder.items; holding a bounds proof and the fields given.
    private static ManagedMethodBody Body(EntityKey[] marked)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        var method = new MethodInstanceModel(new(new(Fixture, 0x06000001), new(Fixture, 0x02000001), "Read", true, signature, 1),
            CliTypeIdentity.Named(Fixture, "Fixture", "Holder", false), [], signature);
        CilInstruction[] instructions = [I(0, CilOperation.LoadStaticField, new CilOperand.Entity(Items)), I(1, CilOperation.Return)];
        return Managed(new CilMethodBody(method.Definition, 8, [], [.. instructions])
        {
            MethodInstance = method,
            NonNullFields = [.. marked],
            ArrayBoundsProof = new([.. instructions], [], [], []),
        });
    }

    private sealed class Finder(EntityKey[] never) : INeverNullFieldFinder
    {
        public ImmutableHashSet<EntityKey> Find(ReachableProgram program) => [.. never];
    }
}
