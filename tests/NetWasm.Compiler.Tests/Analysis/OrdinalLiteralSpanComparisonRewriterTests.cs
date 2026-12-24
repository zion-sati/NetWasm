// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// An ordinal comparison of a span of chars with a literal's span (`ldstr; call AsSpan(string)`) of at most 16 chars
// calls MemoryExtensions.OrdinalLiteral0 to 16 with the comparison, the literal's length and its first and last chunks;
// everything else stays.
public sealed class OrdinalLiteralSpanComparisonRewriterTests
{
    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity Extensions = CliTypeIdentity.Named(Core, "System", "MemoryExtensions", false);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Char = CliTypeIdentity.Primitive("char", CliValueKind.I4);
    private static readonly CliTypeIdentity Byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity Generic = CliTypeIdentity.GenericParameter(method: true, 0);
    private static readonly CliTypeIdentity Comparison = CliTypeIdentity.Named(Core, "System", "StringComparison", true);
    private static readonly CliTypeIdentity Chars = Span(Char);
    private static readonly MethodInstanceModel AsSpan = Method("AsSpan", [String], Chars);
    private static readonly MethodInstanceModel SequenceEqual = Method("SequenceEqual", [Span(Generic), Span(Generic)], arguments: [Char]);

    // The chunks are the widest of 2, 4, 8 and 16 bytes the literal fills, from its start and from its end.
    [Theory]
    [InlineData("a", 2, "i4:97", "i4:97")]
    [InlineData("abc", 4, "i4:6422625", "i4:6488162")]
    [InlineData("abcde", 8, "i8:28147922879250529", "i8:28429402150994018")]
    [InlineData("abcdefghijklmnop", 16, "v:0064006300620061:0068006700660065", "v:006c006b006a0069:0070006f006e006d")]
    public void ALiteralSpanBecomesItsLengthAndChunks(string literal, int width, string first, string last)
    {
        var body = Body([Argument(), .. LiteralSpan(literal), Call(SequenceEqual)]);

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(["ldarg", "i4:0", $"i4:{literal.Length}", first, last, $"call:{width}", "ret"], Shape(rewritten));
        // The literal's one span became four values.
        Assert.Equal(body.MaxStack + 3, rewritten.MaxStack);
    }

    [Fact]
    public void TheEmptyLiteralPassesOnlyTheComparison()
    {
        var rewritten = Rewriter().Rewrite(Body([Argument(), .. LiteralSpan(""), Call(SequenceEqual)]));

        Assert.Equal(["ldarg", "i4:0", "call:0", "ret"], Shape(rewritten));
    }

    // Each form, with the literal as its second span: the comparison it passes and the StringComparison.Ordinal argument
    // it drops. The generic forms name char as the method's type argument; the others name it in their spans.
    [Theory]
    [InlineData("SequenceEqual", false, 0)]
    [InlineData("StartsWith", false, 2)]
    [InlineData("EndsWith", false, 3)]
    [InlineData("Equals", true, 0)]
    [InlineData("StartsWith", true, 2)]
    [InlineData("EndsWith", true, 3)]
    public void EachFormPassesItsComparison(string name, bool ordinal, int comparison)
    {
        var callee = ordinal
            ? Method(name, [Chars, Chars, Comparison])
            : Method(name, [Span(Generic), Span(Generic)], arguments: [Char]);
        var body = Body([Argument(), .. LiteralSpan("ab"), .. ordinal ? new[] { Int32(4) } : [], Call(callee)]);

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(["ldarg", $"i4:{comparison}", "i4:2", "i4:6422625", "i4:6422625", "call:4", "ret"], Shape(rewritten));
    }

    // With the literal on the left, equality passes it after the argument or local it is compared with.
    [Theory]
    [InlineData(false, CilOperation.LoadArgument)]
    [InlineData(true, CilOperation.LoadLocal)]
    public void EqualityTakesTheLiteralOnTheLeft(bool ordinal, CilOperation load)
    {
        var callee = ordinal ? Method("Equals", [Chars, Chars, Comparison]) : SequenceEqual;
        var body = Body([.. LiteralSpan("ab"), Op(load, new CilOperand.Index(0)), .. ordinal ? new[] { Int32(4) } : [], Call(callee)]);

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal([load == CilOperation.LoadArgument ? "ldarg" : "ldloc", "i4:0", "i4:2", "i4:6422625", "i4:6422625",
            "call:4", "ret"], Shape(rewritten));
        Assert.Equal(body.MaxStack + 3, rewritten.MaxStack);
    }

    // A branch to a literal on the left lands on what it is compared with, which now comes first.
    [Fact]
    public void ABranchToALiteralOnTheLeftLandsOnTheOtherOperand()
    {
        var body = Body([Branch(1), .. LiteralSpan("ab"), Argument(), Call(SequenceEqual)]);

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(["br", "ldarg", "i4:0", "i4:2", "i4:6422625", "i4:6422625", "call:4", "ret"], Shape(rewritten));
        Assert.Equal(1, Assert.IsType<CilOperand.BranchTarget>(rewritten.Instructions[0].Operand).Offset);
    }

    [Fact]
    public void EveryComparisonInABodyIsRewritten()
    {
        var body = Body([Argument(), .. LiteralSpan("a"), Call(SequenceEqual), Op(CilOperation.Pop), Argument(),
            .. LiteralSpan("abcde"), Call(SequenceEqual)]);

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(["ldarg", "i4:0", "i4:1", "i4:97", "i4:97", "call:2", "pop",
            "ldarg", "i4:0", "i4:5", "i8:28147922879250529", "i8:28429402150994018", "call:8", "ret"], Shape(rewritten));
    }

    public enum Unmatched
    {
        TooLong,
        NotOrdinal,
        NoComparisonConstant,
        StartsWithOnTheLeft,
        CallOnTheLeft,
        AsSpanWithAStart,
        AsSpanOfAnotherType,
        AsSpanOfAnInstance,
        AsSpanByAnotherName,
        AsSpanByCallVirtual,
        UnresolvedAsSpan,
        NoAsSpan,
        NotABool,
        ByteSpans,
        UnboundTypeArgument,
        NotASpan,
        ThreeSpans,
        OrdinalSequenceEqual,
        EqualsWithoutAComparison,
        OtherName,
        OtherType,
        Unresolved,
        CallVirtual,
        BranchToTheCall,
        BranchIntoTheLeft,
        ArrayBoundsProof,
        IntegerCheckProof,
        ArrayStoreProof,
        NoLiteral,
    }

    [Theory]
    [InlineData(Unmatched.TooLong)]
    [InlineData(Unmatched.NotOrdinal)]
    [InlineData(Unmatched.NoComparisonConstant)]
    [InlineData(Unmatched.StartsWithOnTheLeft)]
    [InlineData(Unmatched.CallOnTheLeft)]
    [InlineData(Unmatched.AsSpanWithAStart)]
    [InlineData(Unmatched.AsSpanOfAnotherType)]
    [InlineData(Unmatched.AsSpanOfAnInstance)]
    [InlineData(Unmatched.AsSpanByAnotherName)]
    [InlineData(Unmatched.AsSpanByCallVirtual)]
    [InlineData(Unmatched.UnresolvedAsSpan)]
    [InlineData(Unmatched.NoAsSpan)]
    [InlineData(Unmatched.NotABool)]
    [InlineData(Unmatched.ByteSpans)]
    [InlineData(Unmatched.UnboundTypeArgument)]
    [InlineData(Unmatched.NotASpan)]
    [InlineData(Unmatched.ThreeSpans)]
    [InlineData(Unmatched.OrdinalSequenceEqual)]
    [InlineData(Unmatched.EqualsWithoutAComparison)]
    [InlineData(Unmatched.OtherName)]
    [InlineData(Unmatched.OtherType)]
    [InlineData(Unmatched.Unresolved)]
    [InlineData(Unmatched.CallVirtual)]
    [InlineData(Unmatched.BranchToTheCall)]
    [InlineData(Unmatched.BranchIntoTheLeft)]
    [InlineData(Unmatched.ArrayBoundsProof)]
    [InlineData(Unmatched.IntegerCheckProof)]
    [InlineData(Unmatched.ArrayStoreProof)]
    [InlineData(Unmatched.NoLiteral)]
    public void OtherCallsStay(Unmatched shape)
    {
        var ordinalEquals = Method("Equals", [Chars, Chars, Comparison]);
        var startsWith = Method("StartsWith", [Span(Generic), Span(Generic)], arguments: [Char]);
        CilInstruction[] Right(MethodInstanceModel asSpan, MethodInstanceModel callee) =>
            [Argument(), Literal("ab"), Call(asSpan), Call(callee)];
        CilInstruction[] instructions = shape switch
        {
            Unmatched.TooLong => [Argument(), .. LiteralSpan("abcdefghijklmnopq"), Call(SequenceEqual)],
            Unmatched.NotOrdinal => [Argument(), .. LiteralSpan("ab"), Int32(5), Call(ordinalEquals)],
            Unmatched.NoComparisonConstant => [Argument(), .. LiteralSpan("ab"), Argument(), Call(ordinalEquals)],
            Unmatched.StartsWithOnTheLeft => [.. LiteralSpan("ab"), Argument(), Call(startsWith)],
            Unmatched.CallOnTheLeft => [.. LiteralSpan("ab"), Argument(), Call(Method("Trim", [Chars], Chars)), Call(SequenceEqual)],
            Unmatched.AsSpanWithAStart => [Argument(), Literal("ab"), Int32(1), Call(Method("AsSpan", [String, Int], Chars)),
                Call(SequenceEqual)],
            Unmatched.AsSpanOfAnotherType => Right(AsSpan with { DeclaringType = String }, SequenceEqual),
            Unmatched.AsSpanOfAnInstance => Right(AsSpan with { Definition = AsSpan.Definition with { IsStatic = false } }, SequenceEqual),
            Unmatched.AsSpanByAnotherName => Right(Method("AsMemory", [String], Chars), SequenceEqual),
            Unmatched.AsSpanByCallVirtual => [Argument(), Literal("ab"), Call(AsSpan, virtualCall: true), Call(SequenceEqual)],
            Unmatched.UnresolvedAsSpan => [Argument(), Literal("ab"), Op(CilOperation.Call, new CilOperand.Entity(new(Core, 0x0A000001))),
                Call(SequenceEqual)],
            Unmatched.NoAsSpan => [Argument(), Argument(), Literal("ab"), Call(Method("Equals", [String, String], Bool))],
            Unmatched.NotABool => Right(AsSpan, Method("SequenceCompareTo", [Span(Generic), Span(Generic)], Int, [Char])),
            Unmatched.ByteSpans => Right(AsSpan, Method("SequenceEqual", [Span(Byte), Span(Byte)])),
            Unmatched.UnboundTypeArgument => Right(AsSpan, Method("SequenceEqual", [Span(Generic), Span(Generic)])),
            Unmatched.NotASpan => Right(AsSpan, Method("SequenceEqual", [String, String])),
            Unmatched.ThreeSpans => Right(AsSpan, Method("SequenceEqual", [Chars, Chars, Chars])),
            Unmatched.OrdinalSequenceEqual => [Argument(), .. LiteralSpan("ab"), Int32(4),
                Call(Method("SequenceEqual", [Chars, Chars, Comparison]))],
            Unmatched.EqualsWithoutAComparison => Right(AsSpan, Method("Equals", [Chars, Chars])),
            Unmatched.OtherName => Right(AsSpan, Method("Contains", [Chars, Chars])),
            Unmatched.OtherType => Right(AsSpan, SequenceEqual with { DeclaringType = String }),
            Unmatched.Unresolved => [Argument(), .. LiteralSpan("ab"), Op(CilOperation.Call, new CilOperand.Entity(new(Core, 0x0A000001)))],
            Unmatched.CallVirtual => [Argument(), .. LiteralSpan("ab"), Call(SequenceEqual, virtualCall: true)],
            Unmatched.BranchToTheCall => [Argument(), .. LiteralSpan("ab"), Call(SequenceEqual), Branch(3)],
            Unmatched.BranchIntoTheLeft => [.. LiteralSpan("ab"), Argument(), Call(SequenceEqual), Branch(1)],
            _ => [Argument(), .. LiteralSpan("ab"), Call(SequenceEqual)],
        };
        var body = shape == Unmatched.NoLiteral ? Body(Argument(), Argument(), Call(SequenceEqual)) : Body(instructions);
        body = shape switch
        {
            Unmatched.ArrayBoundsProof => body with { ArrayBoundsProof = new(body.Instructions, [], [], []) },
            Unmatched.IntegerCheckProof => body with { IntegerCheckProof = new(body.Instructions, [], []) },
            Unmatched.ArrayStoreProof => body with { ArrayStoreProof = new(body.Instructions, []) },
            _ => body,
        };

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // A comparison with too few instructions before it for a literal span and another span stays.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ABodyTooShortForAComparisonStays(bool ordinal)
    {
        var body = ordinal
            ? Body(Literal("a"), Int32(4), Call(Method("Equals", [Chars, Chars, Comparison])))
            : Body(Literal("a"), Argument(), Call(SequenceEqual));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralSpanComparisonRewriter(null!, new Helpers(), new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralSpanComparisonRewriter(new Calls(), null!, new NonFallthroughEntryFinder()));
        Assert.Throws<ArgumentNullException>(() => new OrdinalLiteralSpanComparisonRewriter(new Calls(), new Helpers(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static OrdinalLiteralSpanComparisonRewriter Rewriter() => new(new Calls(), new Helpers(), new NonFallthroughEntryFinder());

    private static CliTypeIdentity Span(CliTypeIdentity element) =>
        CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(Core, "System", "ReadOnlySpan`1", true), [element]);

    private static MethodInstanceModel Method(
        string name,
        CliTypeIdentity[] parameters,
        CliTypeIdentity? returns = null,
        ImmutableArray<CliTypeIdentity> arguments = default)
    {
        var signature = new MethodSignatureModel(returns ?? Bool, [.. parameters]);
        return new(new MethodDefinitionModel(new EntityKey(Core, 0x06000100), new EntityKey(Core, 0x02000100), name, true,
            signature, 0), Extensions, arguments.IsDefault ? [] : arguments, signature);
    }

    private static CilInstruction[] LiteralSpan(string value) => [Literal(value), Call(AsSpan)];

    private static CilInstruction Call(MethodInstanceModel method, bool virtualCall = false) =>
        Op(virtualCall ? CilOperation.CallVirtual : CilOperation.Call, new CilOperand.MethodInstance(method));

    private static CilInstruction Argument() => Op(CilOperation.LoadArgument, new CilOperand.Index(0));

    private static CilInstruction Literal(string value) => Op(CilOperation.LoadString, new CilOperand.UserString(value));

    private static CilInstruction Int32(int value) => Op(CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Branch(int target) => Op(CilOperation.Branch, new CilOperand.BranchTarget(target));

    private static CilInstruction Op(CilOperation operation, CilOperand? operand = null) =>
        new(0, 0, operation, operand ?? new CilOperand.None());

    private static CilMethodBody Body(params CilInstruction[] instructions)
    {
        CilInstruction[] all = [.. instructions, Op(CilOperation.Return)];
        var method = new MethodDefinitionModel(new(Core, 0x06000010), new(Core, 0x02000010), "Run", true,
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ValueType), 1);
        return new CilMethodBody(method, 8, [CliValueKind.ValueType],
            [.. all.Select((instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })]);
    }

    // Each instruction as a short name: a constant with its value, a vector by its two halves in hex, a helper call by
    // its chunk width.
    private static string[] Shape(CilMethodBody body) => [.. body.Instructions.Select(static instruction => instruction switch
    {
        { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } => $"i4:{value}",
        { Operation: CilOperation.LoadInt64, Operand: CilOperand.ConstantI8 { Value: var value } } => $"i8:{value}",
        { Operation: CilOperation.LoadVector128, Operand: CilOperand.VectorBytes { Low: var low, High: var high } } =>
            $"v:{low:x16}:{high:x16}",
        { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } when
            method.Definition.Name.StartsWith("OrdinalLiteral", StringComparison.Ordinal) =>
            $"call:{method.Definition.Name["OrdinalLiteral".Length..]}",
        { Operation: CilOperation.LoadArgument } => "ldarg",
        { Operation: CilOperation.LoadLocal } => "ldloc",
        { Operation: CilOperation.Branch } => "br",
        { Operation: CilOperation.Pop } => "pop",
        { Operation: CilOperation.Return } => "ret",
        _ => instruction.Operation.ToString(),
    })];

    private sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method : null;
    }

    private sealed class Helpers : IOrdinalLiteralHelperResolver
    {
        public MethodInstanceModel Resolve(int chunkBytes) => Method($"OrdinalLiteral{chunkBytes}", [Chars]);
    }
}
