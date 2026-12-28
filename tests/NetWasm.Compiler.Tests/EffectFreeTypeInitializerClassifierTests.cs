// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// A type initializer is effect-free when it only stores default values into its own type's static fields: a store into
// another type's field, another instantiation of its own type included, or a field that is not static (as IL may name in
// stsfld), is an effect the initializer keeps.
public sealed class EffectFreeTypeInitializerClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("effect-free-initializers");
    private static readonly EntityKey Owner = new(Assembly, 0x02000001);
    private static readonly EntityKey FieldKey = new(Assembly, 0x04000001);

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public void OnlyDefaultStoresIntoItsOwnStaticsAreEffectFree(bool isStatic, bool ownType, bool effectFree)
    {
        Assert.Equal(effectFree, Classify(Body(Zero, Store, Return), isStatic, ownType));
    }

    public static TheoryData<string, bool> Initializers() => new()
    {
        { "nothing", true },
        { "a null", true },
        { "a zero of each kind", true },
        { "a converted zero", true },
        { "a default struct", true },
        { "a nop between", true },
        { "a one", false },
        { "a long one", false },
        { "a negative zero", false },
        { "a negative double zero", false },
        { "a zero that is not stored", false },
        { "a zero that is converted and not stored", false },
        { "an address that is not cleared", false },
        { "an address at the end", false },
        { "a call", false },
    };

    [Theory]
    [MemberData(nameof(Initializers))]
    public void OnlyDefaultValuesAreEffectFree(string name, bool effectFree)
    {
        (CilOperation, CilOperand?)[] code = name switch
        {
            "nothing" => [Return],
            "a null" => [(CilOperation.LoadNull, null), Store, Return],
            "a zero of each kind" =>
            [
                Zero, Store, (CilOperation.LoadInt64, new CilOperand.ConstantI8(0)), Store, (CilOperation.LoadFloat32, new CilOperand.ConstantF4(0f)), Store,
                (CilOperation.LoadFloat64, new CilOperand.ConstantF8(0d)), Store, Return,
            ],
            "a converted zero" => [Zero, (CilOperation.ConvertInt64, null), (CilOperation.ConvertFloat64, null), Store, Return],
            "a default struct" => [Address, (CilOperation.InitializeObject, null), Zero, Store, Return],
            "a nop between" => [Zero, (CilOperation.Nop, null), Store, Return],
            "a one" => [(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), Store, Return],
            "a long one" => [(CilOperation.LoadInt64, new CilOperand.ConstantI8(1)), Store, Return],
            "a negative zero" => [(CilOperation.LoadFloat32, new CilOperand.ConstantF4(-0f)), Store, Return],
            "a negative double zero" => [(CilOperation.LoadFloat64, new CilOperand.ConstantF8(-0d)), Store, Return],
            "a zero that is not stored" => [Zero, (CilOperation.Pop, null), Return],
            "a zero that is converted and not stored" => [Zero, (CilOperation.ConvertInt64, null), Return],
            "an address that is not cleared" => [Address, (CilOperation.Pop, null), Return],
            "an address at the end" => [Address, Return],
            _ => [(CilOperation.Call, new CilOperand.Entity(new(Assembly, 0x06000002))), Return],
        };

        Assert.Equal(effectFree, Classify(Body(code)));
    }

    [Fact]
    public void AnInitializerWhoseEndOrBodyIsNotKnownHasEffects()
    {
        Assert.False(Classify(Body()));
        Assert.False(Classify(Body(Zero, Store)));
        Assert.False(Classify(null));
        Assert.False(Classify(Body(Return) with { ExceptionRegions = [new(CilExceptionRegionKind.Finally, 0, 1, 1, 1, null, null)] }));
        Assert.Equal("initializer", Assert.Throws<ArgumentNullException>(() =>
            new EffectFreeTypeInitializerClassifier(new Bodies(null), new Fields(Field(isStatic: true)), new OwnStatics(true)).Classify(null!)).ParamName);
    }

    [Fact]
    public void NeedsAllItAsks()
    {
        var (bodies, fields, own) = (new Bodies(null), new Fields(Field(isStatic: true)), new OwnStatics(true));

        Assert.Equal("bodies", Assert.Throws<ArgumentNullException>(() => new EffectFreeTypeInitializerClassifier(null!, fields, own)).ParamName);
        Assert.Equal("fields", Assert.Throws<ArgumentNullException>(() => new EffectFreeTypeInitializerClassifier(bodies, null!, own)).ParamName);
        Assert.Equal("ownStatics", Assert.Throws<ArgumentNullException>(() => new EffectFreeTypeInitializerClassifier(bodies, fields, null!)).ParamName);
    }

    private static (CilOperation, CilOperand?) Zero => (CilOperation.LoadInt32, new CilOperand.ConstantI4(0));

    private static (CilOperation, CilOperand?) Store => (CilOperation.StoreStaticField, new CilOperand.Entity(FieldKey));

    private static (CilOperation, CilOperand?) Address => (CilOperation.LoadStaticFieldAddress, new CilOperand.Entity(FieldKey));

    private static (CilOperation, CilOperand?) Return => (CilOperation.Return, null);

    private static MethodDefinitionModel Initializer { get; } =
        new(new(Assembly, 0x06000001), Owner, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

    private static FieldDefinitionModel Field(bool isStatic) => new(FieldKey, Owner, "value", CliValueKind.I4, isStatic);

    private static CilMethodBody Body(params (CilOperation Operation, CilOperand? Operand)[] code) => new(Initializer, 1, [],
        [.. code.Select(static (step, index) => new CilInstruction(index, index + 1, step.Operation, step.Operand ?? new CilOperand.None()))]);

    private static bool Classify(CilMethodBody? body, bool isStatic = true, bool ownType = true) =>
        new EffectFreeTypeInitializerClassifier(new Bodies(body), new Fields(Field(isStatic)), new OwnStatics(ownType)).Classify(Initializer);

    private sealed class OwnStatics(bool own) : IOwnStaticFieldClassifier
    {
        public bool Classify(MethodDefinitionModel constructor, CliTypeIdentity? instantiation, CilInstruction access)
        {
            Assert.Null(instantiation);
            return own;
        }
    }

    private sealed class Bodies(CilMethodBody? body) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? read)
        {
            read = body;
            return body is not null;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? read) =>
            throw new InvalidOperationException("An initializer is read by its definition.");
    }

    private sealed class Fields(FieldDefinitionModel field) : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) => field;
    }
}
