// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// DelegateMetadata.InvokeMethodHandle<TDelegate>() is its delegate's Invoke token, or a call that throws.
public sealed class DelegateInvokeMethodTokenRewriterTests
{
    private static readonly MethodSignatureModel None = MethodSignatureModel.Create(CliValueKind.Void);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Handler = CliTypeIdentity.Named(DeclaredTypeFixture.Assembly, "Fixture", "Handler", false);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADelegateTypeGivesItsInvokeToken(bool generic)
    {
        CliTypeIdentity[] arguments = generic ? [Int] : [];
        var rewritten = Rewrite(new("Fixture", "Handler", ("Invoke", false, None), ("Invoke", true, None)),
            generic ? CliTypeIdentity.GenericInstantiation(Handler, [Int]) : Handler, out var types);

        Assert.Equal(CilOperation.LoadMethodToken, rewritten.Operation);
        Assert.Equal(("Invoke", false), Called(rewritten));
        Assert.Equal(arguments, types.Context!.Value.TypeArguments);
    }

    [Theory]
    [InlineData("System", "Delegate")]
    [InlineData("System", "MulticastDelegate")]
    public void TheDelegateBaseTypesThrow(string typeNamespace, string typeName) =>
        AssertThrows(new(typeNamespace, typeName, ("Invoke", false, None)), Handler);

    [Fact]
    public void ATypeWithoutOneInvokeThrows()
    {
        AssertThrows(new("Fixture", "Handler", ("Other", false, None)), Handler);
        AssertThrows(new("Fixture", "Handler", ("Invoke", false, None), ("Invoke", false, None)), Handler);
    }

    [Fact]
    public void AnArrayOrAnOpenTypeThrows()
    {
        var handler = new DeclaredTypeFixture("Fixture", "Handler", ("Invoke", false, None));
        AssertThrows(handler, CliTypeIdentity.SzArray(Handler));
        AssertThrows(handler, CliTypeIdentity.GenericInstantiation(Handler, [CliTypeIdentity.GenericParameter(method: true, 0)]));
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        var metadata = Metadata();
        var other = new DeclaredTypeFixture("Program", "DelegateMetadata", ("InvokeMethodHandle", true, None));
        AssertStays(metadata, metadata.Instance(1, Handler));
        AssertStays(metadata, metadata.Instance(0));
        AssertStays(other, other.Instance(0, Handler));
        var body = Body(Instruction(0, CilOperation.LoadMethodToken, new CilOperand.MethodInstance(metadata.Instance(0, Handler))));
        Assert.Same(body, Rewriter(metadata, metadata).Rewrite(body));
        Assert.Throws<ArgumentNullException>(() => Rewriter(metadata, metadata).Rewrite(null!));
    }

    private static void AssertStays(DeclaredTypeFixture metadata, MethodInstanceModel called)
    {
        var body = Body(Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(called)), Instruction(1, CilOperation.Return));
        Assert.Same(body, Rewriter(metadata, metadata).Rewrite(body));
    }

    private static void AssertThrows(DeclaredTypeFixture type, CliTypeIdentity argument)
    {
        var rewritten = Rewrite(type, argument, out _);
        Assert.Equal(CilOperation.Call, rewritten.Operation);
        Assert.Equal(("ThrowNotDelegate", true), Called(rewritten));
    }

    private static (string, bool) Called(CilInstruction instruction) =>
        ((CilOperand.MethodInstance)instruction.Operand).Value.Definition is var method ? (method.Name, method.IsStatic) : default;

    private static CilInstruction Rewrite(DeclaredTypeFixture type, CliTypeIdentity argument, out DeclaredTypeFixture types)
    {
        var metadata = Metadata();
        types = type;
        return Rewriter(metadata, type).Rewrite(Body(
            Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(metadata.Instance(0, argument))),
            Instruction(1, CilOperation.Return))).Instructions[0];
    }

    private static DeclaredTypeFixture Metadata() => new("System.Runtime.CompilerServices", "DelegateMetadata",
        ("InvokeMethodHandle", true, None), ("ThrowNotDelegate", true, None));

    private static DelegateInvokeMethodTokenRewriter Rewriter(DeclaredTypeFixture metadata, DeclaredTypeFixture type)
    {
        var program = new Program(metadata, type);
        return new(metadata, program, program, program, metadata, new NetWasm.Compiler.Analysis.Delegates.DelegateInvokeResolver(program, program, program, metadata));
    }

    // The metadata class and the type argument's type, each with its own methods.
    private sealed class Program(DeclaredTypeFixture metadata, DeclaredTypeFixture type) : ITypeDefinitionResolver, IMethodRepository,
        IMethodInstanceResolver
    {
        private DeclaredTypeFixture? _asked;

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            (_asked = identity == metadata.Identity ? metadata : type).Type;

        public MethodDefinitionModel GetMethod(EntityKey key) => _asked!.GetMethod(key);

        public MethodInstanceModel ResolveMethodInstance(
            AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null) =>
            _asked!.ResolveMethodInstance(source, metadataToken, methodDisplayName, ilOffset, genericContext);
    }
}
