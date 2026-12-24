// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NarrowingFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

// Each instruction that stores, passes or returns a value reports it by its depth in the entry stack with the type
// declared for it.
public sealed class StoredValueReaderTests
{
    private static readonly CliTypeIdentity Byte = Type("u1");
    private static readonly CliTypeIdentity Short = Type("i2");

    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        Assert.Throws<ArgumentNullException>(() => new StoredValueReader(null!, new Slots(_ => null)));
        Assert.Throws<ArgumentNullException>(() => new StoredValueReader(new Methods(), null!));
    }

    [Fact]
    public void ALocalStoreReportsTheLocalsDeclaredType()
    {
        var code = new IntegerCode().Arg(0).Store(1).Ld(0).Op(CilOperation.Return);
        var body = Typed(code.Body([CliValueKind.I4, CliValueKind.I4]), locals: [Int32Type, Byte]);

        Assert.Equal([new StoredValue(1, Byte)], Read(body, "StoreLocal"));
    }

    [Fact]
    public void AnArgumentStoreReportsTheTypeTheSlotReaderDeclaresForThatArgument()
    {
        var code = new IntegerCode().Arg(0).Op(CilOperation.StoreArgument, 2).Ld(0).Op(CilOperation.Return);
        var slots = new Slots(slot => slot == (true, 2) ? Short : null);

        Assert.Equal([new StoredValue(1, Short)], Read(code.Body(), "StoreArgument", slots: slots));
    }

    // The receiver of a body without an instance, or an argument past the signature, has no declared type.
    [Fact]
    public void AnArgumentStoreTheSlotReaderKnowsNothingOfReportsNothing()
    {
        var code = new IntegerCode().Arg(0).Op(CilOperation.StoreArgument, 2).Ld(0).Op(CilOperation.Return);

        Assert.Empty(Read(code.Body(), "StoreArgument", slots: new Slots(_ => null)));
    }

    [Fact]
    public void AReturnReportsTheMethodsReturnTypeUnlessItReturnsNothing()
    {
        var code = new IntegerCode().Ld(0).Op(CilOperation.Return);
        var body = code.Body();
        var narrow = body with { Method = body.Method with { Signature = new MethodSignatureModel(Byte, []) } };
        var none = body with { Method = body.Method with { Signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), []) } };

        Assert.Equal([new StoredValue(1, Byte)], Read(narrow, "Return"));
        Assert.Empty(Read(none, "Return"));
    }

    // An instantiated method's own signature declares its return, not the definition's.
    [Fact]
    public void AReturnOfAnInstantiatedMethodReportsTheInstancesReturnType()
    {
        var body = new IntegerCode().Ld(0).Op(CilOperation.Return).Body();
        var instance = new MethodInstanceModel(body.Method, Owner, [], new MethodSignatureModel(Short, []));

        Assert.Equal([new StoredValue(1, Short)], Read(body with { MethodInstance = instance }, "Return"));
    }

    // The last parameter is the top of the entry stack, so the first is as deep as there are parameters.
    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.NewObject)]
    public void ACallReportsEachParameterByItsDepthFromTheTop(CilOperation operation)
    {
        var code = new IntegerCode().Ld(0).Ld(0).Ld(0).Op(operation, Call("Three", Int32Type, Int32Type, Byte, Short));
        var body = code.Op(CilOperation.Pop).Ld(0).Op(CilOperation.Return).Body();

        Assert.Equal([new StoredValue(3, Int32Type), new StoredValue(2, Byte), new StoredValue(1, Short)], Read(body, operation.ToString()));
    }

    [Fact]
    public void ACallNamingAMethodByItsKeyReportsTheParametersOfTheDefinitionTheRepositoryHolds()
    {
        var key = new EntityKey(Fixture, 0x06000009);
        var methods = new Methods { Found = Definition("ByKey", Int32Type, Byte, Short) };
        var code = new IntegerCode().Ld(0).Ld(0).Op(CilOperation.Call, new CilOperand.Entity(key)).Op(CilOperation.Pop).Ld(0).Op(CilOperation.Return);

        Assert.Equal([new StoredValue(2, Byte), new StoredValue(1, Short)], Read(code.Body(), "Call", methods));
        Assert.Equal(key, methods.Asked);
    }

    // An indirect call's function pointer is above its arguments.
    [Fact]
    public void AnIndirectCallReportsEachParameterOneDeeperForTheFunctionPointer()
    {
        var code = new IntegerCode().Ld(0).Ld(0).Ld(0).Op(CilOperation.ConvertNativeInt)
            .Op(CilOperation.CallIndirect, new CilOperand.CallSite(new(Int32Type, [Byte, Short])))
            .Op(CilOperation.Pop).Ld(0).Op(CilOperation.Return);

        Assert.Equal([new StoredValue(3, Byte), new StoredValue(2, Short)], Read(code.Body(), "CallIndirect"));
    }

    [Fact]
    public void AnInstructionThatStoresNothingReportsNothing()
    {
        var code = new IntegerCode().Arg(0).Ld(1).Op(CilOperation.Add).Op(CilOperation.Pop).Ld(0).Op(CilOperation.Return);
        var body = code.Body();

        foreach (var instruction in body.Instructions.Where(i => i.Operation != CilOperation.Return))
        {
            var stored = new List<StoredValue>();
            new StoredValueReader(new Methods(), new Slots(_ => null)).Read(body, instruction, stored);
            Assert.Empty(stored);
        }
    }

    [Fact]
    public void AddsToTheListItIsGivenWithoutClearingIt()
    {
        var code = new IntegerCode().Arg(0).Store(0).Ld(0).Op(CilOperation.Return);
        var body = Typed(code.Body([CliValueKind.I4]), locals: [Byte]);
        var stored = new List<StoredValue> { new(7, Short) };

        var reader = new StoredValueReader(new Methods(), new Slots(_ => null));
        reader.Read(body, body.Instructions.Single(i => i.Operation == CilOperation.StoreLocal), stored);

        Assert.Equal([new StoredValue(7, Short), new StoredValue(1, Byte)], stored);
    }

    private static List<StoredValue> Read(CilMethodBody body, string operation, Methods? methods = null, Slots? slots = null)
    {
        var stored = new List<StoredValue>();
        var instruction = body.Instructions.Single(i => i.Operation.ToString() == operation);
        new StoredValueReader(methods ?? new Methods(), slots ?? new Slots(_ => null)).Read(body, instruction, stored);
        return stored;
    }

    private sealed class Slots(Func<(bool IsArgument, int Index), CliTypeIdentity?> declared) : ISlotDeclaredTypeReader
    {
        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot) => declared(slot);
    }

    private sealed class Methods : IMethodRepository
    {
        public MethodDefinitionModel? Found { get; init; }

        public EntityKey? Asked { get; private set; }

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            Asked = key;
            return Found ?? throw new InvalidOperationException("no method was expected");
        }
    }
}
