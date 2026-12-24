// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis;

// The reader over in-memory bodies: the stack kind of the argument an index names. The fixture's method is static
// Run(int[], int).
public sealed class ArgumentKindReaderTests
{
    private static readonly ArgumentKindReader Reader = new();

    [Fact]
    public void ReadsAStaticMethodsArguments()
    {
        Assert.Equal(Ints.StackKind, Reader.Read(Body([]), 0));
        Assert.Equal(CliValueKind.I4, Reader.Read(Body([]), 1));
    }

    [Fact]
    public void AnIndexOutsideTheParametersHasNoKind()
    {
        Assert.Null(Reader.Read(Body([]), 2));
        Assert.Null(Reader.Read(Body([]), -1));
    }

    // The instance's signature is closed where the definition's names a type parameter.
    [Fact]
    public void TheInstancesSignatureComesFirst()
    {
        var open = CliTypeIdentity.GenericParameter(method: true, 0);
        var generic = Method(0x06000007, "Generic", IntType, open);
        var instance = new MethodInstanceModel(generic.Definition, generic.DeclaringType, [LongType],
            new MethodSignatureModel(IntType, [LongType]));
        var body = Body([], instance);

        Assert.Equal(CliValueKind.I8, Reader.Read(body, 0));
        Assert.Equal(open.StackKind, Reader.Read(body with { MethodInstance = null }, 0));
        Assert.NotEqual(CliValueKind.I8, open.StackKind);
    }

    // Argument 0 of an instance method is its receiver; argument 1 its first parameter.
    [Fact]
    public void ReadsAnInstanceMethodsParameterPastItsReceiver()
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [LongType]);
        var owner = CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false);
        var instance = new MethodInstanceModel(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000005),
            new EntityKey(Assembly, 0x02000001), "Run", false, signature, 0), owner, [], signature);
        var body = Body([], instance) with { Method = instance.Definition };

        Assert.Null(Reader.Read(body, 0));
        Assert.Equal(CliValueKind.I8, Reader.Read(body, 1));
        Assert.Null(Reader.Read(body, 2));
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Reader.Read(null!, 0));
}
