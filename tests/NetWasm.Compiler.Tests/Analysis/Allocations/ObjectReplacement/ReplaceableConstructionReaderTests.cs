// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ReplaceableConstructionReaderTests
{
    private static readonly OperandMethodResolver Calls = new();
    private readonly Classes _classes = new();

    private ReplaceableConstructionReader Reader() => new(new ReplaceableClassReader(Calls, _classes), _classes);

    [Fact]
    public void ANewObjectWhoseConstructorOnlyStoresIsRead()
    {
        var constructor = Constructor(1, Int32);
        var construction = Reader().Read(Make(constructor))!;

        Assert.Equal(Pair, construction.Type);
        Assert.Same(constructor, construction.Constructor);
        Assert.Equal(_classes.Stored!.Value, construction.Stores);
    }

    [Fact]
    public void AnythingElseIsNone()
    {
        var made = Make(Constructor(1));

        Assert.Null(Reader().Read(made with { Operation = CilOperation.Call }));
        Assert.Null(Reader().Read(made with { Operand = new CilOperand.None() }));
        Assert.Null(Reader().Read(Make(Constructor(1) with { DeclaringType = Point })));
        Assert.Null(Reader().Read(Make(Constructor(1) with { DeclaringType = CliTypeIdentity.Array(Int32, 2) })));
        Assert.Null(Reader().Read(Make(Constructor(1, CliTypeIdentity.GenericParameter(false, 0)))));
    }

    [Fact]
    public void AFinalizerOrAConstructorThatDoesMoreRefuses()
    {
        _classes.Finalizer = Method(9, "Finalize", isStatic: false, Pair);
        Assert.Null(Reader().Read(Make(Constructor(1))));

        (_classes.Finalizer, _classes.Stored) = (null, null);
        Assert.Null(Reader().Read(Make(Constructor(1))));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ReplaceableClassReader(null!, _classes));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableClassReader(Calls, null!));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableConstructionReader(null!, _classes));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableConstructionReader(new ReplaceableClassReader(Calls, _classes), null!));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
        Assert.Throws<ArgumentNullException>(() => new ReplaceableAllocationFinder(null!));
    }

    private static CilInstruction Make(MethodInstanceModel constructor) =>
        new(0, 1, CilOperation.NewObject, new CilOperand.MethodInstance(constructor));

    private sealed class Classes : IFinalizerResolver, IConstructorFieldStoreReader
    {
        public MethodInstanceModel? Finalizer { get; set; }

        public ImmutableArray<ConstructorFieldStore>? Stored { get; set; } = [new(FirstKey, Int32, 0, null)];

        public MethodInstanceModel? Resolve(CliTypeIdentity allocatedType) => Finalizer;

        public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor) => Stored;
    }
}
