// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NetWasm.Compiler.Tests.Analysis.StaticArrays.StaticArrayTestSupport;

// A store naming a closed instantiation writes that instantiation's field only; a store naming a non-generic type or
// a type with generic parameters, and a root, write the field everywhere, and an access naming no closed instantiation
// sees every instantiation's writes.
public sealed class InstantiationFieldWriteCollectorTests
{
    private static readonly AssemblyIdentity Fixture = new("InstantiationFieldWrites");
    private static readonly EntityKey SlotKey = new(Fixture, 0x02000001);
    private static readonly CliTypeIdentity Slot = CliTypeIdentity.Named(Fixture, "Fixture", "Slot`1", false);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Long = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly FieldDefinitionModel Count = new(new(Fixture, 0x04000001), SlotKey, "_count", CliValueKind.I4, false);
    private static readonly FieldDefinitionModel Plain = new(new(Fixture, 0x04000002), SlotKey, "_plain", CliValueKind.I4, false);
    private static readonly FieldDefinitionModel Rooted = new(new(Fixture, 0x04000003), SlotKey, "_rooted", CliValueKind.I4, false);

    [Fact]
    public void AStoreNamingAClosedInstantiationWritesOnlyThatInstantiation()
    {
        var program = Program(
            I(0, CilOperation.StoreField, Of(Count, Long)),
            I(1, CilOperation.StoreField, new CilOperand.Entity(Plain.Key)),
            I(2, CilOperation.LoadFieldAddress, Of(Rooted, CliTypeIdentity.GenericParameter(false, 0))),
            I(3, CilOperation.Return));

        var writes = new InstantiationFieldWriteCollector(new Facts(), new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())).Collect(program, ReachabilityRoots.Empty);

        Assert.True(writes.Writes(Count.Key, Of(Count, Long)));
        Assert.False(writes.Writes(Count.Key, Of(Count, Byte)));
        Assert.True(writes.Writes(Count.Key, new CilOperand.Entity(Count.Key)));
        Assert.True(writes.Writes(Plain.Key, Of(Plain, Byte)));
        Assert.True(writes.Writes(Rooted.Key, Of(Rooted, Byte)));
    }

    [Fact]
    public void RootsAndDescriptorsWriteEveryInstantiation()
    {
        var program = Program(I(0, CilOperation.Return)) with
        {
            FieldDescriptors = ImmutableDictionary<string, FieldInstanceModel>.Empty.Add("plain",
                new FieldInstanceModel(Plain, Slot, Int)),
        };

        var writes = new InstantiationFieldWriteCollector(new Facts(), new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())).Collect(program, new([], [Rooted.Key], []));

        Assert.True(writes.Writes(Plain.Key, Of(Plain, Long)));
        Assert.True(writes.Writes(Rooted.Key, Of(Rooted, Long)));
        Assert.False(writes.Writes(Count.Key, Of(Count, Long)));
        Assert.False(writes.Writes(Count.Key, new CilOperand.Entity(Count.Key)));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var collector = new InstantiationFieldWriteCollector(new Facts(), new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder()));
        Assert.Throws<ArgumentNullException>(() => new InstantiationFieldWriteCollector(null!, new FieldWriteFinder(new ControlTargetFinder(), new StoredValueFinder())));
        Assert.Throws<ArgumentNullException>(() => new InstantiationFieldWriteCollector(new Facts(), null!));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(null!, ReachabilityRoots.Empty));
        Assert.Throws<ArgumentNullException>(() => collector.Collect(Program(I(0, CilOperation.Return)), null!));
    }

    private static CilOperand.FieldInstance Of(FieldDefinitionModel field, CliTypeIdentity argument) =>
        new(new FieldInstanceModel(field, CliTypeIdentity.GenericInstantiation(Slot, [argument]), Int));

    private static ReachableProgram Program(params CilInstruction[] instructions)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void);
        var method = new MethodInstanceModel(new(new(Fixture, 0x06000001), SlotKey, "Run", true, signature, 1), Slot, [], signature);
        var numbered = instructions.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 });
        var body = Managed(new CilMethodBody(method.Definition, 8, [], [.. numbered]) { MethodInstance = method });
        return new(null, ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty.Add(method.Definition.Key, body).ToProgramDictionary(), [], [], [], [], [],
            [], ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty, []);
    }

    private sealed class Facts : IFieldRepository
    {
        private readonly Dictionary<EntityKey, FieldDefinitionModel> _fields = new[] { Count, Plain, Rooted }.ToDictionary(field => field.Key);

        public FieldDefinitionModel GetField(EntityKey key) => _fields[key];
    }
}
