// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

// A call to a static, parameterless method whose body only returns one string becomes that string; a static virtual
// method answers by the type its call is constrained to, so it stays.
public sealed class ConstantStringCallRewriterTests
{
    private static readonly AssemblyIdentity CoreLib = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);

    [Fact]
    public void ACallToAMethodReturningOneStringBecomesTheString()
    {
        var rewritten = Rewriter().Rewrite(Body(Method()));

        var load = Assert.Single(rewritten.Instructions);
        Assert.Equal(CilOperation.LoadString, load.Operation);
        Assert.Equal("Arg_Key", Assert.IsType<CilOperand.UserString>(load.Operand).Value);
    }

    [Fact]
    public void AStaticVirtualMethodStays()
    {
        var body = Body(Method(isVirtual: true));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // A class constructor that runs at a precise point runs at the call, and a body that cannot be read says nothing.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ACallWhoseTypeInitializesPreciselyOrWhoseBodyIsUnreadableStays(bool precise, bool readable)
    {
        var body = Body(Method());

        Assert.Same(body, Rewriter(readable, precise).Rewrite(body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var calls = new Calls();
        var bodies = new Bodies();
        var pruner = new Pruner();
        var types = new Types();
        var constructors = new Constructors();
        Assert.Throws<ArgumentNullException>(() => new ConstantStringCallRewriter(null!, bodies, pruner, types, constructors));
        Assert.Throws<ArgumentNullException>(() => new ConstantStringCallRewriter(calls, null!, pruner, types, constructors));
        Assert.Throws<ArgumentNullException>(() => new ConstantStringCallRewriter(calls, bodies, null!, types, constructors));
        Assert.Throws<ArgumentNullException>(() => new ConstantStringCallRewriter(calls, bodies, pruner, null!, constructors));
        Assert.Throws<ArgumentNullException>(() => new ConstantStringCallRewriter(calls, bodies, pruner, types, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static ConstantStringCallRewriter Rewriter(bool readable = true, bool precise = false) =>
        new(new Calls(), new Bodies(readable), new Pruner(), new Types(), new Constructors(precise));

    private static MethodInstanceModel Method(bool isVirtual = false)
    {
        var signature = new MethodSignatureModel(String, []);
        var definition = new MethodDefinitionModel(new EntityKey(CoreLib, 0x06000001), new EntityKey(CoreLib, 0x02000001), "get_Key",
            true, signature, 0)
        { IsVirtual = isVirtual };
        return new(definition, CliTypeIdentity.Named(CoreLib, "System", "SR", false), [], signature);
    }

    private static CilMethodBody Body(MethodInstanceModel callee)
    {
        var method = new MethodDefinitionModel(new EntityKey(CoreLib, 0x06000009), new EntityKey(CoreLib, 0x02000002), "Read",
            true, MethodSignatureModel.Create(CliValueKind.ManagedReference), 0);
        return new CilMethodBody(method, 1, [], [new CilInstruction(0, 5, CilOperation.Call, new CilOperand.MethodInstance(callee))]);
    }

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method : null;
    }

    // Every callee returns "Arg_Key", or none can be read.
    private sealed class Bodies(bool readable = true) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = readable
                ? new CilMethodBody(method, 1, [],
                [
                    new CilInstruction(0, 5, CilOperation.LoadString, new CilOperand.UserString("Arg_Key")),
                    new CilInstruction(5, 6, CilOperation.Return, new CilOperand.None()),
                ])
                : null;
            return readable;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            TryReadMethodBody(method.Definition, out body);
    }

    private sealed class Pruner : ISwitchDecidedBranchPruner
    {
        public CilMethodBody Prune(CilMethodBody body) => body;
    }

    private sealed class Types : ITypeRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "System", "SR", false, [], []);
    }

    private sealed class Constructors(bool precise = false) : IPreciseStaticConstructorClassifier
    {
        public bool Classify(TypeDefinitionModel type) => precise;
    }
}
