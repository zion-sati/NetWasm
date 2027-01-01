// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ReplaceableAllocationFinderTests
{
    private static readonly ImmutableArray<ConstructorFieldStore> Stores = [new(FirstKey, Int32, 0, null)];
    private readonly Classes _classes = new();

    private IReadOnlyList<ReplaceableAllocation> Find(CilBuilder code, params int[] entries) =>
        new ReplaceableAllocationFinder(new ReplaceableConstructionReader(new ReplaceableClassReader(new OperandMethodResolver(), _classes), _classes)).Find(Body(code), entries.ToHashSet());

    [Fact]
    public void AllocationsStoredIntoALocalAreFoundInOrder()
    {
        var generic = Constructor(2) with { DeclaringType = CliTypeIdentity.GenericInstantiation(Other, [Int32]) };

        var found = Find(new CilBuilder().New(1).New(0, generic).Return());

        Assert.Equal([(0, 1, Pair, Constructor(1)), (2, 0, generic.DeclaringType, generic)],
            found.Select(static allocation => (allocation.Index, allocation.Local, allocation.Type, allocation.Constructor)));
        Assert.All(found, static allocation => Assert.Equal(Stores, allocation.Stores));
    }

    [Fact]
    public void AnObjectNotStoredStraightIntoALocalIsNone()
    {
        var made = new CilOperand.MethodInstance(Constructor(1));

        Assert.Empty(Find(new CilBuilder().Op(CilOperation.NewObject, made).Op(CilOperation.Pop).Return()));
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0).Return()));
        Assert.Empty(Find(new CilBuilder().Op(CilOperation.NewObject, made)));
        Assert.Empty(Find(new CilBuilder().New(0).Return(), 1));
    }

    public static TheoryData<string> OtherConstructors() =>
        ["unresolved", "struct", "open type", "array", "open parameter"];

    [Theory]
    [MemberData(nameof(OtherConstructors))]
    public void AnObjectOfAnotherKindIsNone(string kind)
    {
        var open = CliTypeIdentity.GenericParameter(false, 0);
        Assert.Empty(Find(kind == "unresolved"
            ? new CilBuilder().Op(CilOperation.NewObject).Local(CilOperation.StoreLocal, 0).Return()
            : new CilBuilder().New(0, kind switch
            {
                "struct" => Constructor(1) with { DeclaringType = CliTypeIdentity.Named(Assembly, "Fixture", "Point", isValueType: true) },
                "open type" => Constructor(1) with { DeclaringType = CliTypeIdentity.GenericInstantiation(Other, [open]) },
                "array" => Constructor(1) with { DeclaringType = CliTypeIdentity.Array(Int32, 2) },
                _ => Constructor(1, open),
            }).Return()));
    }

    [Fact]
    public void AClassWithAFinalizerIsNone()
    {
        _classes.Finalizer = Method(9, "Finalize", isStatic: false, Pair);

        Assert.Empty(Find(new CilBuilder().New(0).Return()));
    }

    [Fact]
    public void AConstructorThatDoesMoreThanStoreIsNone()
    {
        _classes.Stored = null;

        Assert.Empty(Find(new CilBuilder().New(0).Return()));
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var finder = new ReplaceableAllocationFinder(new ReplaceableConstructionReader(new ReplaceableClassReader(new OperandMethodResolver(), _classes), _classes));

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Body(new CilBuilder().Return()), null!));
    }

    private sealed class Classes : IFinalizerResolver, IConstructorFieldStoreReader
    {
        public MethodInstanceModel? Finalizer { get; set; }

        public ImmutableArray<ConstructorFieldStore>? Stored { get; set; } = Stores;

        public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType) => Finalizer;

        public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor) => Stored;
    }
}
