// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// What an instruction pushes has the type of where it comes from, or the one the instruction names; an array is exact when
// it is a newarr's or the element prover accepts its type.
public sealed class PushedSlotReaderTests
{
    private readonly Elements _elements = new();
    private readonly Dictionary<CliTypeIdentity, bool> _cache = [];
    private readonly ImmutableArray<CliTypeIdentity> _locals = [Of(StringType), Of(ObjectType), Int32Type];

    public static TheoryData<CilOperation, CilOperand, CliTypeIdentity> Typed => new()
    {
        { CilOperation.LoadString, new CilOperand.UserString("a"), StringType },
        { CilOperation.LoadLocal, new CilOperand.Index(1), Of(ObjectType) },
        { CilOperation.LoadArgument, new CilOperand.Index(2), Of(SealedClass) },
        { CilOperation.LoadField, Resolved(OpenClass), Of(OpenClass) },
        { CilOperation.LoadStaticField, Resolved(OpenClass), Of(OpenClass) },
        // A field the decoder left the key of is read by its declared type.
        { CilOperation.LoadField, Field(StringsField), Of(StringType) },
        { CilOperation.LoadStaticField, Field(StringsField), Of(StringType) },
        { CilOperation.Call, Method(OpenClass, SealedClass), SealedClass },
        { CilOperation.CallVirtual, Method(OpenClass, SealedClass), SealedClass },
        { CilOperation.NewObject, Method(OpenClass, SealedClass), OpenClass },
        { CilOperation.CastClass, new CilOperand.TypeIdentity(SealedClass), SealedClass },
        { CilOperation.IsInstance, new CilOperand.TypeIdentity(SealedClass), SealedClass },
        { CilOperation.UnboxAny, new CilOperand.TypeIdentity(SealedClass), SealedClass },
        { CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(SealedClass), SealedClass },
        { CilOperation.LoadObject, new CilOperand.TypeIdentity(SealedClass), SealedClass },
        // The array lies under the index.
        { CilOperation.LoadArrayElementReference, None, InterfaceType },
    };

    public static TheoryData<CilOperation, CilOperand> Unknown => new()
    {
        { CilOperation.Nop, None },
        { CilOperation.Duplicate, None },
        { CilOperation.NewArray, None },
        { CilOperation.LoadLocal, new CilOperand.Index(2) },
        { CilOperation.LoadArrayElement, new CilOperand.TypeIdentity(Int32Type) },
        { CilOperation.Call, new CilOperand.Entity(HolderKey) },
        { CilOperation.Call, Method(OpenClass, Int32Type) },
        { CilOperation.NewObject, new CilOperand.Entity(HolderKey) },
        { CilOperation.Call, Method(OpenClass, CliTypeIdentity.GenericParameter(true, 0)) },
        { CilOperation.Call, Method(OpenClass, OpenBoxType) },
    };

    [Theory]
    [MemberData(nameof(Typed))]
    public void AValueHasTheTypeOfWhereItComesFrom(CilOperation operation, CilOperand operand, CliTypeIdentity type)
    {
        foreach (var exact in new[] { false, true })
        {
            _elements.Asked.Clear();
            _elements.Answer = exact;

            Assert.Equal(new StackSlot(type, exact), Read(At(0, operation, operand)));
            Assert.Equal([type], _elements.Asked);
            Assert.Same(_cache, _elements.Cache);
        }
    }

    [Theory]
    [MemberData(nameof(Unknown))]
    public void NothingIsKnownOfAnyOtherValue(CilOperation operation, CilOperand operand)
    {
        _elements.Answer = true;

        Assert.Equal(default, Read(At(0, operation, operand)));
        Assert.Empty(_elements.Asked);
    }

    [Fact]
    public void ANewArrayIsExactWithoutAskingTheElementProver()
    {
        Assert.Equal(new StackSlot(Of(OpenClass), IsExactArray: true),
            Read(At(0, CilOperation.NewArray, new CilOperand.TypeIdentity(OpenClass))));
        Assert.Empty(_elements.Asked);
    }

    [Fact]
    public void ANullIsNull() => Assert.Equal(StackSlot.Null, Read(At(0, CilOperation.LoadNull)));

    [Fact]
    public void AnElementOfAnArrayNothingIsKnownOfIsUnknown()
    {
        var load = At(0, CilOperation.LoadArrayElementReference);

        Assert.Equal(default, Read(load, default, default));
        Assert.Equal(default, Read(load, new StackSlot(Of(OpenClass))));
        Assert.Equal(default, Read(load, StackSlot.Null, default));
    }

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.LoadStaticField)]
    public void AFieldLoadWithoutAFieldFailsLoudly(CilOperation operation)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Read(At(5, operation)));

        Assert.Contains("at 5", error.Message, StringComparison.Ordinal);
        Assert.Empty(_elements.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var reader = Reader();
        var instruction = At(0, CilOperation.LoadNull);

        Assert.Throws<ArgumentNullException>(() => new PushedSlotReader(null!, _elements));
        Assert.Throws<ArgumentNullException>(() => new PushedSlotReader(new FixtureFields(), null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, [], _locals, Arguments, _cache));
        Assert.Throws<ArgumentNullException>(() => reader.Read(instruction, null!, _locals, Arguments, _cache));
        Assert.Throws<ArgumentNullException>(() => reader.Read(instruction, [], _locals, null!, _cache));
        Assert.Throws<ArgumentNullException>(() => reader.Read(instruction, [], _locals, Arguments, null!));
    }

    private static CliTypeIdentity Arguments(int index) => index == 2 ? Of(SealedClass) : Of(ObjectType);

    private StackSlot Read(CilInstruction instruction) => Read(instruction, new StackSlot(Of(InterfaceType)), default);

    private StackSlot Read(CilInstruction instruction, params StackSlot[] before) =>
        Reader().Read(instruction, before, _locals, Arguments, _cache);

    private PushedSlotReader Reader() => new(new FixtureFields(), _elements);

    private sealed class Elements : IExactElementTypeProver
    {
        public bool Answer { get; set; }

        public List<CliTypeIdentity> Asked { get; } = [];

        public Dictionary<CliTypeIdentity, bool>? Cache { get; private set; }

        public bool Prove(CliTypeIdentity type, Dictionary<CliTypeIdentity, bool> soleElements)
        {
            Asked.Add(type);
            Cache = soleElements;
            return Answer;
        }
    }
}
