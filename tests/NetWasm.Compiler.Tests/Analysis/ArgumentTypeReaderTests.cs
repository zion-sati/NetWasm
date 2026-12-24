// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis;

// The reader over in-memory method instances: which type each argument is declared with. The fixture's Run is
// static Run(int[], int).
public sealed class ArgumentTypeReaderTests
{
    private static readonly ArgumentTypeReader Reader = new();

    [Fact]
    public void ReadsAStaticMethodsArguments()
    {
        Assert.Equal(Ints, Reader.Read(Run, 0));
        Assert.Equal(IntType, Reader.Read(Run, 1));
        Assert.Null(Reader.Read(Run, 2));
        Assert.Null(Reader.Read(Run, -1));
    }

    // The instance's signature is closed where the definition's names a type parameter.
    [Fact]
    public void ReadsTheInstancesSignature()
    {
        var open = CliTypeIdentity.GenericParameter(method: true, 0);
        var generic = Method(0x06000007, "Generic", IntType, open);
        var instance = new MethodInstanceModel(generic.Definition, generic.DeclaringType, [LongType],
            new MethodSignatureModel(IntType, [LongType]));

        Assert.Equal(LongType, Reader.Read(instance, 0));
    }

    // Argument 0 of an instance method is its receiver: the class that declares the method, or the address of a
    // struct; argument 1 its first parameter.
    [Fact]
    public void ReadsAnInstanceMethodsReceiverAndParametersPastIt()
    {
        var onClass = Instance(Owner(isValueType: false), LongType, IntType);
        Assert.Equal(Owner(isValueType: false), Reader.Read(onClass, 0));
        Assert.Equal(LongType, Reader.Read(onClass, 1));
        Assert.Equal(IntType, Reader.Read(onClass, 2));
        Assert.Null(Reader.Read(onClass, 3));

        var onStruct = Instance(Owner(isValueType: true), LongType);
        Assert.Equal(CliTypeIdentity.ManagedByReference(Owner(isValueType: true)), Reader.Read(onStruct, 0));
        Assert.Equal(LongType, Reader.Read(onStruct, 1));
    }

    [Fact]
    public void RejectsAMissingMethod() => Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, 0));

    // void Owner.Run(...) as an instance method of the owner.
    internal static MethodInstanceModel Instance(CliTypeIdentity owner, params CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [.. parameters]);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000005), new EntityKey(Assembly, 0x02000001),
            "Run", false, signature, 0), owner, [], signature);
    }

    internal static CliTypeIdentity Owner(bool isValueType) => CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType);
}
