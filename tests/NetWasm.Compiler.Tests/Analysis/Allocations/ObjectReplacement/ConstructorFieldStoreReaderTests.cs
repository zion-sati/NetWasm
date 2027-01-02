// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ConstructorFieldStoreReaderTests
{
    private static readonly MethodInstanceModel Subject = Constructor(1, Int32, Int64);
    private static readonly MethodInstanceModel Base = Constructor(2, Int32, Int64);
    private readonly Program _program = new();

    private ImmutableArray<ConstructorFieldStore>? Read() => Reader().Read(Subject);

    private ConstructorFieldStoreReader Reader(params CliTypeIdentity[] refused) =>
        new(_program, new OperandMethodResolver(), _program, new InstanceFieldReader(), new FakeFieldClassifier(refused), _program);

    private static CilBuilder Code() => new();

    private static CilBuilder This() => Code().Local(CilOperation.LoadArgument, 0);

    [Fact]
    public void ArgumentsAndConstantsAreStoredInOrder()
    {
        _program.Bodies[Subject] = Body(This().Local(CilOperation.LoadArgument, 2).Access(CilOperation.StoreField, Second)
            .Op(CilOperation.Nop)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 7).Access(CilOperation.StoreField, First).Return());

        var stores = Assert.NotNull(Read());

        Assert.Equal([(SecondKey, Int64, 1), (FirstKey, Int32, null)],
            stores.Select(static store => (store.Field, store.Type, store.Argument)));
        Assert.Null(stores[0].Constant);
        Assert.Equal(new CilOperand.ConstantI4(7), stores[1].Constant!.Operand);
    }

    [Theory]
    [InlineData(CilOperation.LoadInt64)]
    [InlineData(CilOperation.LoadFloat32)]
    [InlineData(CilOperation.LoadFloat64)]
    [InlineData(CilOperation.LoadVector128)]
    [InlineData(CilOperation.LoadNull)]
    public void EveryKindOfConstantIsOne(CilOperation constant)
    {
        _program.Bodies[Subject] = Body(This().Op(constant).Access(CilOperation.StoreField, First).Return());

        Assert.Equal(constant, Assert.Single(Assert.NotNull(Read())).Constant!.Operation);
    }

    // The store makes it one again, extending its sign, which is not what a conversion of a number below zero without one does.
    [Theory]
    [InlineData(CilOperation.ConvertNativeInt, -1, true)]
    [InlineData(CilOperation.ConvertNativeUInt, 5, true)]
    [InlineData(CilOperation.ConvertNativeUInt, -1, false)]
    [InlineData(CilOperation.ConvertInt32, 5, false)]
    public void ANumberMadeANativeIntegerIsAConstant(CilOperation conversion, int value, bool isConstant)
    {
        _program.Bodies[Subject] = Body(This().Op(CilOperation.LoadInt32, value).Op(conversion).Access(CilOperation.StoreField, First).Return());

        Assert.Equal(isConstant ? new CilOperand.ConstantI4(value) : null, Read()?.Single().Constant!.Operand);
    }

    [Fact]
    public void AnArgumentMadeANativeIntegerIsNone()
    {
        _program.Bodies[Subject] = Body(This().Local(CilOperation.LoadArgument, 1).Op(CilOperation.ConvertNativeInt).Access(CilOperation.StoreField, First).Return());

        Assert.Null(Read());
    }

    // What a getter returns is stored, or passed on, as the constant written in its place is.
    [Fact]
    public void AGettersConstantIsAConstant()
    {
        var getter = Method(3, "get_Answer", isStatic: true, Pair);
        var answer = new CilInstruction(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(42));
        _program.Getters[getter] = answer;
        _program.Bodies[Base] = Body(This().Local(CilOperation.LoadArgument, 1).Access(CilOperation.StoreField, First).Return());
        _program.Bodies[Subject] = Body(This().Op(CilOperation.Call, new CilOperand.MethodInstance(getter)).Op(CilOperation.LoadInt64, 1)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Base))
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.Call, new CilOperand.MethodInstance(getter))
            .Access(CilOperation.StoreField, First).Return());

        Assert.Equal([new(FirstKey, Int32, null, answer), new(FirstKey, Int32, null, answer)], Assert.NotNull(Read()));
    }

    // The base constructor's stores come first, of what this one passes it.
    [Fact]
    public void ABaseConstructorsStoresAreInThisOnesTerms()
    {
        _program.Bodies[Base] = Body(This().Local(CilOperation.LoadArgument, 1).Access(CilOperation.StoreField, First)
            .Local(CilOperation.LoadArgument, 0).Local(CilOperation.LoadArgument, 2).Access(CilOperation.StoreField, Second)
            .Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 3).Access(CilOperation.StoreField, First).Return());
        _program.Bodies[Subject] = Body(This().Op(CilOperation.LoadInt32, 9).Local(CilOperation.LoadArgument, 2)
            .Op(CilOperation.Call, new CilOperand.MethodInstance(Base)).Return());

        var stores = Assert.NotNull(Read());

        Assert.Equal([(FirstKey, null), (SecondKey, 1), (FirstKey, null)], stores.Select(static store => (store.Field, store.Argument)));
        Assert.Equal(new CilOperand.ConstantI4(9), stores[0].Constant!.Operand);
        Assert.Equal(new CilOperand.ConstantI4(3), stores[2].Constant!.Operand);
    }

    [Theory]
    [InlineData(8, true)]
    [InlineData(9, false)]
    public void AChainIsFollowedEightConstructorsDeep(int length, bool expected)
    {
        var chain = Enumerable.Range(0, length).Select(static link => Constructor(0x10 + link)).ToArray();
        for (var link = 0; link < length; link++)
        {
            _program.Bodies[chain[link]] = Body(link + 1 < length
                ? This().Op(CilOperation.Call, new CilOperand.MethodInstance(chain[link + 1])).Return()
                : Code().Return());
        }

        Assert.Equal(expected, Reader().Read(chain[0]) is not null);
    }

    public static TheoryData<string> OtherConstructors() =>
    [
        "store below another value", "stores the object", "stores into an argument", "computes", "throws",
        "calls a method", "calls a static method", "calls something unresolved", "calls with a value below",
        "calls on an argument", "passes the object", "calls a constructor that computes",
    ];

    [Theory]
    [MemberData(nameof(OtherConstructors))]
    public void AConstructorThatDoesAnythingElseIsRefused(string shape)
    {
        _program.Bodies[Base] = Body(shape == "calls a constructor that computes" ? Code().Op(CilOperation.Add).Return() : Code().Return());
        CilBuilder Call(CilBuilder code, MethodInstanceModel method) =>
            code.Op(CilOperation.Call, new CilOperand.MethodInstance(method)).Return();
        _program.Bodies[Subject] = Body(shape switch
        {
            "store below another value" => This().Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadInt32, 1)
                .Access(CilOperation.StoreField, First).Return(),
            "stores the object" => This().Local(CilOperation.LoadArgument, 0).Access(CilOperation.StoreField, First).Return(),
            "stores into an argument" => Code().Local(CilOperation.LoadArgument, 1).Local(CilOperation.LoadArgument, 1)
                .Access(CilOperation.StoreField, First).Return(),
            "computes" => Code().Op(CilOperation.Add).Return(),
            "throws" => Code().Op(CilOperation.LoadNull).Op(CilOperation.Throw),
            "calls a method" => Call(This(), Method(3, "Initialize", isStatic: false, Pair)),
            "calls a static method" => Call(Code(), Method(3, ".ctor", isStatic: true, Pair)),
            "calls something unresolved" => This().Op(CilOperation.Call).Return(),
            "calls with a value below" => Call(This().Local(CilOperation.LoadArgument, 0).Op(CilOperation.LoadInt32, 1)
                .Op(CilOperation.LoadInt64, 1), Base),
            "calls on an argument" => Call(Code().Local(CilOperation.LoadArgument, 1).Op(CilOperation.LoadInt32, 1)
                .Op(CilOperation.LoadInt64, 1), Base),
            "passes the object" => Call(This().Op(CilOperation.LoadInt32, 1).Local(CilOperation.LoadArgument, 0), Base),
            _ => Call(This().Op(CilOperation.LoadInt32, 1).Op(CilOperation.LoadInt64, 1), Base),
        });

        Assert.Null(Read());
    }

    [Fact]
    public void AFieldALocalCannotStandForIsRefused()
    {
        _program.Bodies[Subject] = Body(This().Op(CilOperation.LoadInt32, 1).Access(CilOperation.StoreField, First).Return());

        Assert.NotNull(Reader(Int64).Read(Subject));
        Assert.Null(Reader(Int32).Read(Subject));
    }

    [Fact]
    public void AConstructorWithoutAReadableBodyIsRefused()
    {
        Assert.Null(Read());

        _program.Bodies[Subject] = Body(Code().Return(), new CilExceptionRegion(CilExceptionRegionKind.Finally, 0, 1, 0, 1, null, null));
        Assert.Null(Read());

        _program.Bodies[Subject] = Body(Code().Return());
        Assert.Empty(Assert.NotNull(Read()));
        Assert.Null(Reader().Read(Subject with { Definition = Subject.Definition with { RelativeVirtualAddress = 0 } }));
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!));
    }

    // The static constructor must still run.
    [Fact]
    public void AConstructorThatTriggersTypeInitializationIsRefused()
    {
        _program.Bodies[Subject] = Body(Code().Return());
        _program.Triggers = true;

        Assert.Null(Read());
    }

    private sealed class Program : ICalleeMethodBodyReader, IMethodInitializationTriggerClassifier, IConstantGetterReader
    {
        public Dictionary<MethodInstanceModel, CilMethodBody> Bodies { get; } = [];

        public Dictionary<MethodInstanceModel, CilInstruction> Getters { get; } = [];

        public bool Triggers { get; set; }

        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            throw new NotSupportedException();

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            Bodies.TryGetValue(method, out body);

        public bool Classify(MethodDefinitionModel method) => Triggers;

        CilInstruction? IConstantGetterReader.Read(MethodInstanceModel getter) => Getters.GetValueOrDefault(getter);
    }
}
