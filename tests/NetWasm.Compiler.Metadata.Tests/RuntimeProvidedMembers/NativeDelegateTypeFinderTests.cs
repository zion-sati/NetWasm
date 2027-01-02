// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeProvidedMembers;

public sealed class NativeDelegateTypeFinderTests
{
    private static readonly AssemblyIdentity Program = new("Program");
    private static readonly CliTypeIdentity Callee = CliTypeIdentity.Named(Program, "", "Callee", false);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ATypeWhoseInvokeHasAStubIsOne(bool hasStub)
    {
        var program = new Definitions(hasStub);

        Assert.Equal(hasStub ? "Invoke" : null, new NativeDelegateTypeFinder(program, program).Find(Callee)?.Name);
    }

    [Fact]
    public void ValuesPrimitivesAndGenericTypesAreNone()
    {
        var program = new Definitions(hasStub: true);
        var finder = new NativeDelegateTypeFinder(program, program);

        Assert.Null(finder.Find(CliTypeIdentity.Primitive("i4", CliValueKind.I4)));
        Assert.Null(finder.Find(CliTypeIdentity.Named(Program, "", "Point", true)));
        Assert.Null(finder.Find(CliTypeIdentity.GenericInstantiation(Callee, [Callee])));
    }

    [Fact]
    public void ItsInputsAreRequired()
    {
        var program = new Definitions(hasStub: true);

        Assert.Throws<ArgumentNullException>("types", () => new NativeDelegateTypeFinder(null!, program));
        Assert.Throws<ArgumentNullException>("methods", () => new NativeDelegateTypeFinder(program, null!));
        Assert.Throws<ArgumentNullException>("type", () => new NativeDelegateTypeFinder(program, program).Find(null!));
    }

    private sealed class Definitions(bool hasStub) : ITypeDefinitionResolver, IMethodRepository
    {
        private static readonly EntityKey Type = new(Program, 0x02000002);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            Assert.Equal(Callee, identity);
            return new(Type, "", "Callee", false, [], [new(Program, 0x06000001), new(Program, 0x06000002)]);
        }

        public MethodDefinitionModel GetMethod(EntityKey key)
        {
            var isInvoke = key.MetadataToken == 0x06000002;
            return new(key, Type, isInvoke ? "Invoke" : ".ctor", false, new MethodSignatureModel(CliValueKind.Void, []), 0)
            {
                NativeDelegateStub = hasStub && isInvoke ? new(Program, 0x06000003) : null,
            };
        }
    }
}
