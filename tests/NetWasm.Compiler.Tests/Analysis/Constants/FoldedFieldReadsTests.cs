// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// The loads the unwritten-field folds read as defaults, which the early cutoff declines an edited method for: a static
// field nothing writes, unless volatile or holding initial data; an instance field of a class nothing writes in the
// instantiation the load names, through any receiver, unless its value is dropped or its type has no constant default.
public sealed class FoldedFieldReadsTests
{
    private static readonly AssemblyIdentity Fixture = new("FoldedFieldReads");
    private static readonly EntityKey BoxKey = new(Fixture, 0x02000001);
    private static readonly EntityKey PairKey = new(Fixture, 0x02000002);
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(Fixture, "Fixture", "Box`1", false);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Fixture, "Fixture", "Pair", true);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);

    private static readonly FieldDefinitionModel Shared = new(new(Fixture, 0x04000001), BoxKey, "Shared", Int, true);
    private static readonly FieldDefinitionModel Seeded = new(new(Fixture, 0x04000002), BoxKey, "Seeded", Int, true)
    {
        InitialData = [1, 0, 0, 0],
    };
    private static readonly FieldDefinitionModel Count = new(new(Fixture, 0x04000003), BoxKey, "Count", Int, false);
    private static readonly FieldDefinitionModel Inner = new(new(Fixture, 0x04000004), BoxKey, "Inner", Pair, false);
    private static readonly FieldDefinitionModel Left = new(new(Fixture, 0x04000005), PairKey, "Left", Int, false);

    [Fact]
    public void AStaticFieldNothingWritesIsFolded()
    {
        Assert.Same(Shared, First([], I(0, CilOperation.LoadStaticField, new CilOperand.Entity(Shared.Key))));
        Assert.Null(First([Shared.Key], I(0, CilOperation.LoadStaticField, new CilOperand.Entity(Shared.Key))));
        Assert.Null(First([], I(0, CilOperation.LoadStaticField, new CilOperand.Entity(Seeded.Key))));
        Assert.Null(First([],
            I(0, CilOperation.Volatile),
            I(1, CilOperation.LoadStaticField, new CilOperand.Entity(Shared.Key))));
    }

    [Fact]
    public void AnInstanceFieldOfAClassIsFoldedThroughAnyReceiverPerInstantiation()
    {
        var writes = new InstantiationFieldWrites([], [Count.Key], [Instantiation(Long)]);

        Assert.Same(Count, First([], writes, I(0, CilOperation.LoadLocal), I(1, CilOperation.LoadField, Of(Count, Int))));
        Assert.Null(First([], writes, I(0, CilOperation.LoadLocal), I(1, CilOperation.LoadField, Of(Count, Long))));
        Assert.Same(Count, First([], Unwritten, I(0, CilOperation.LoadField, Of(Count, Int))));
    }

    [Fact]
    public void ADroppedValueAStructsFieldOrAFieldWithNoConstantDefaultIsNotFolded()
    {
        Assert.Null(First([], Unwritten, I(0, CilOperation.LoadField, Of(Count, Int)), I(1, CilOperation.Pop)));
        Assert.Null(First([], Unwritten, I(0, CilOperation.LoadField, new CilOperand.Entity(Left.Key))));
        Assert.Null(First([], Unwritten, I(0, CilOperation.LoadField, Of(Inner, Int))));
        Assert.Null(First([], Unwritten, I(0, CilOperation.LoadStaticField, new CilOperand.Entity(Count.Key)),
            I(1, CilOperation.Return)));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var facts = new Types();
        ImmutableArray<CilInstruction> none = [];
        Assert.Throws<ArgumentNullException>(() => FoldedFieldReads.First(none, null!, Unwritten, facts, facts, facts));
        Assert.Throws<ArgumentNullException>(() => FoldedFieldReads.First(none, [], null!, facts, facts, facts));
        Assert.Throws<ArgumentNullException>(() => FoldedFieldReads.First(none, [], Unwritten, null!, facts, facts));
        Assert.Throws<ArgumentNullException>(() => FoldedFieldReads.First(none, [], Unwritten, facts, null!, facts));
        Assert.Throws<ArgumentNullException>(() => FoldedFieldReads.First(none, [], Unwritten, facts, facts, null!));
    }

    private static readonly InstantiationFieldWrites Unwritten = new([], [], []);

    private static FieldDefinitionModel? First(ImmutableHashSet<EntityKey> written, params CilInstruction[] instructions) =>
        First(written, Unwritten, instructions);

    private static FieldDefinitionModel? First(
        ImmutableHashSet<EntityKey> written,
        InstantiationFieldWrites instanceWrites,
        params CilInstruction[] instructions)
    {
        var facts = new Types();
        return FoldedFieldReads.First([.. instructions], written, instanceWrites, facts, facts, facts);
    }

    private static string Instantiation(CliTypeIdentity argument) => InstantiationFieldWrites.Instantiation(Of(Count, argument))!.CanonicalName;

    private static CilOperand.FieldInstance Of(FieldDefinitionModel field, CliTypeIdentity argument) =>
        new(new FieldInstanceModel(field, CliTypeIdentity.GenericInstantiation(Box, [argument]), field.SignatureType));

    private sealed class Types : IFieldRepository, ITypeRepository, ITypeDefinitionResolver
    {
        private static readonly ImmutableDictionary<EntityKey, FieldDefinitionModel> Fields =
            new[] { Shared, Seeded, Count, Inner, Left }.ToImmutableDictionary(field => field.Key);

        public FieldDefinitionModel GetField(EntityKey key) => Fields[key];

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", key == PairKey ? "Pair" : "Box`1", key == PairKey, [], []);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(PairKey, "Fixture", "Pair", true, [Left.Key], []);
    }
}
