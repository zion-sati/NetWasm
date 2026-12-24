// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// a.Equals(b) on a type parameter that is an enum boxes b, then calls
// Object.Equals constrained to the enum; the rule compares the values instead.
// It takes the Equals of Object, ValueType or Enum and an enum only.
public sealed class EnumEqualsCallRewriterTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Shade = CliTypeIdentity.Named(Assembly, "Fixture", "Shade", true);

    [Theory]
    [InlineData("System.Object", true)]
    [InlineData("System.ValueType", true)]
    [InlineData("System.Enum", true)]
    [InlineData("Fixture.Other", false)]
    public void ComparesAnEnumThroughTheEqualsOfItsBaseTypes(string declaringType, bool rewritten)
    {
        var body = Body(Shade);

        var result = Rule(declaringType, isEnum: true).Rewrite(body);

        Assert.Equal(rewritten, !ReferenceEquals(body, result));
    }

    // The instructions the rewrite keeps keep their call sites; what replaces the call is no call.
    [Fact]
    public void KeptInstructionsKeepTheirCallSites()
    {
        var body = CallSiteStamps.Stamp(Body(Shade));

        var result = Rule("System.Object", isEnum: true).Rewrite(body);

        Assert.Equal([1, 1, 0, 0, 0, 1], Enumerable.Range(0, 6).Select(index => CallSiteStamps.Copies(body, result, index)));
    }

    // A lowered runtime-async method's suspension return leaves its protected blocks (CilInstruction.Suspends); like
    // every instruction the rewrite keeps, it keeps all it carries, its line among them.
    [Fact]
    public void KeptInstructionsKeepWhatTheyCarry()
    {
        var body = Body(Shade);
        body = body with
        {
            Instructions = body.Instructions.SetItem(5, body.Instructions[5] with { Suspends = true, SequencePointOffset = 9 }),
        };

        var result = Rule("System.Object", isEnum: true).Rewrite(body);

        var suspension = Assert.Single(result.Instructions, static instruction => instruction.Suspends);
        Assert.Same(result.Instructions[^1], suspension);
        Assert.Equal(CilOperation.Return, suspension.Operation);
        Assert.Equal(9, suspension.LineOffset);
    }

    // A lowered runtime-async method's suspension return that the rewrite keeps is still one, with its line: without
    // the mark, a suspension inside a try read as a return leaving the try (NW1002).
    [Fact]
    public void KeptInstructionsKeepASuspensionReturnAndItsLine()
    {
        var body = Body(Shade);
        body = body with
        {
            Instructions = [.. body.Instructions[..^1], body.Instructions[^1] with { Suspends = true, SequencePointOffset = 9 }],
        };

        var result = Rule("System.Object", isEnum: true).Rewrite(body);

        Assert.NotSame(body, result);
        Assert.Equal(CilOperation.Return, result.Instructions[^1].Operation);
        Assert.True(result.Instructions[^1].Suspends);
        Assert.Equal(9, result.Instructions[^1].SequencePointOffset);
        Assert.Single(result.Instructions, static instruction => instruction.Suspends);
    }

    // A struct that is no enum and a primitive keep their call.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LeavesOtherValueTypesAlone(bool primitive)
    {
        var body = Body(primitive ? CliTypeIdentity.Primitive("i4", CliValueKind.I4) : Shade);

        Assert.Same(body, Rule("System.Object", isEnum: false).Rewrite(body));
    }

    private static EnumEqualsCallRewriter Rule(string declaringType, bool isEnum)
    {
        var program = new Program(declaringType, isEnum);
        return new(program, program, program, new NonFallthroughEntryFinder(), enabled: true);
    }

    private static CilMethodBody Body(CliTypeIdentity type)
    {
        var equals = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Equals", false,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), 1)
        { IsVirtual = true };
        var call = new CilOperand.MethodInstance(new(equals,
            CliTypeIdentity.Named(Assembly, "System", "Object", false), [], equals.Signature));
        return new(
            new MethodDefinitionModel(new(Assembly, 0x06000002), new(Assembly, 0x02000002), "Run", true,
                MethodSignatureModel.Create(CliValueKind.I4, type.StackKind, type.StackKind), 1),
            2, [],
            [
                I(0, CilOperation.LoadArgumentAddress, new CilOperand.Index(0)),
                I(1, CilOperation.LoadArgument, new CilOperand.Index(1)),
                I(2, CilOperation.Box, new CilOperand.TypeIdentity(type)),
                I(3, CilOperation.Constrained, new CilOperand.TypeIdentity(type)),
                I(4, CilOperation.CallVirtual, call),
                I(5, CilOperation.Return),
            ])
        { LocalSignatureTypes = [] };
    }

    private static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    private sealed class Program(string declaringType, bool isEnum) :
        ITypeDefinitionResolver, ICalledMethodResolver, ISymbolFormatter
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(new(Assembly, 0x02000003), "Fixture", "Shade", true, [], []) { IsEnum = isEnum };

        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            (instruction.Operand as CilOperand.MethodInstance)?.Value;

        public string Format(EntityKey key) => declaringType;

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
