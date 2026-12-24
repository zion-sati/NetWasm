// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class FoldedReadObstacleFinderTests
{
    private static readonly FieldDefinitionModel Field =
        new(new(EditedMethodFixtures.App, 0x04000001), new(EditedMethodFixtures.App, 0x02000001), "Shared", CliValueKind.I4, IsStatic: true);
    private static readonly UnitFieldWrites Writes = new([new(EditedMethodFixtures.App, 0x04000002)], [new(EditedMethodFixtures.App, 0x04000003)],
        [new(EditedMethodFixtures.App, 0x04000004)], ["Box<i4>"]);

    // A compile whose folds did not run recorded no writes, and folded no read.
    [Fact]
    public void WithoutRecordedWritesNoReadIsFolded() =>
        Assert.Null(Find(new Reads(0), null, EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001))));

    [Fact]
    public void TheFirstMethodReadingAFoldedFieldIsTheObstacle()
    {
        var methods = Enumerable.Range(0x06000001, 2).Select(token => EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(token))).ToArray();
        var reads = new Reads(1);

        var obstacle = Find(reads, Writes, methods);

        Assert.StartsWith(methods[1].Method.CanonicalName + " reads ", obstacle);
        Assert.EndsWith(".Shared, which nothing wrote in the last compile, so a full compile folds it", obstacle);
        Assert.Null(Find(new Reads(2), Writes, methods));
        Assert.Same(Writes.Written, reads.Written);
        Assert.Equal((true, false), (reads.Instances!.Writes(new(EditedMethodFixtures.App, 0x04000003), new CilOperand.None()),
            reads.Instances.Writes(new(EditedMethodFixtures.App, 0x04000005), new CilOperand.None())));
    }

    [Fact]
    public void TheReadsTheMethodsAndTheMetadataAreRequired()
    {
        var finder = new FoldedReadObstacleFinder(new Reads(0));

        Assert.Throws<ArgumentNullException>("foldedReads", () => new FoldedReadObstacleFinder(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => finder.Find(null!, Writes, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find(EditedMethodFixtures.Edited(), Writes, null!));
    }

    private static string? Find(Reads reads, UnitFieldWrites? writes, params ReachableMethodAnalysis[] methods) =>
        new FoldedReadObstacleFinder(reads).Find(EditedMethodFixtures.Edited(methods), writes, EditedMethodFixtures.Metadata());

    // Says the method at that place in the order asked reads the field, and none before it.
    private sealed class Reads(int at) : IFoldedFieldReadFinderFactory, IFoldedFieldReadFinder
    {
        private int _asked;

        public ImmutableHashSet<EntityKey>? Written { get; private set; }
        public InstantiationFieldWrites? Instances { get; private set; }

        public IFoldedFieldReadFinder Create(IFieldRepository fields, ITypeRepository types, ITypeDefinitionResolver typeDefinitions) => this;

        public FieldDefinitionModel? Find(ImmutableArray<CilInstruction> instructions, ImmutableHashSet<EntityKey> writtenFields,
            InstantiationFieldWrites instanceWrites)
        {
            (Written, Instances) = (writtenFields, instanceWrites);
            return _asked++ == at ? Field : null;
        }
    }
}
