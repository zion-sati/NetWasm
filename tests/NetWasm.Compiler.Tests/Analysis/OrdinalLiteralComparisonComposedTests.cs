// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

// An ordinal comparison of a string with a literal of at most 16 chars calls String.OrdinalLiteral0 to 16 with the
// comparison, the literal's length and its first and last chunks, little-endian UTF-16; everything else stays.
// The rewriter composed of its real actors over the fake call and helper resolvers; each actor has its own tests.
public sealed class OrdinalLiteralComparisonComposedTests
{
    private static readonly AssemblyIdentity Core = new("NetWasm.CoreLib");
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Bool = CliTypeIdentity.Primitive("bool", CliValueKind.I4);
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Comparison = CliTypeIdentity.Named(Core, "System", "StringComparison", true);
    private static readonly CliTypeIdentity Culture = CliTypeIdentity.Named(Core, "System.Globalization", "CultureInfo", false);

    // The chunks are the widest of 2, 4, 8 and 16 bytes the literal fills, from its start and from its end.
    [Theory]
    [InlineData("a", 2, "i4:97", "i4:97")]
    [InlineData("ab", 4, "i4:6422625", "i4:6422625")]
    [InlineData("abc", 4, "i4:6422625", "i4:6488162")]
    [InlineData("abcd", 8, "i8:28147922879250529", "i8:28147922879250529")]
    [InlineData("abcde", 8, "i8:28147922879250529", "i8:28429402150994018")]
    [InlineData("abcdefgh", 16, "v:0064006300620061:0068006700660065", "v:0064006300620061:0068006700660065")]
    [InlineData("abcdefghijklmnop", 16, "v:0064006300620061:0068006700660065", "v:006c006b006a0069:0070006f006e006d")]
    public void ALiteralBecomesItsLengthAndChunks(string literal, int width, string first, string last)
    {
        var body = Body(Argument(), Literal(literal), Call(Method("op_Equality", true, String, String)));

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(["ldarg", "i4:0", $"i4:{literal.Length}", first, last, $"call:{width}", "ret"], Shape(rewritten));
        // The literal's one value became four.
        Assert.Equal(body.MaxStack + 3, rewritten.MaxStack);
    }

    // A lone surrogate keeps its own code unit (here, as test data would replace it).
    [Fact]
    public void ALoneSurrogateKeepsItsCodeUnit() =>
        ALiteralBecomesItsLengthAndChunks("\ud83d", 2, "i4:55357", "i4:55357");

    [Fact]
    public void TheEmptyLiteralPassesOnlyTheComparison()
    {
        var rewritten = Rewriter().Rewrite(Body(Argument(), Literal(""), Call(Method("op_Equality", true, String, String))));

        Assert.Equal(["ldarg", "i4:0", "call:0", "ret"], Shape(rewritten));
    }

    // Each form, with the literal as its last string: the comparison it passes, the StringComparison.Ordinal argument it
    // drops, and != negating the result.
    [Theory]
    [InlineData("op_Inequality", true, false, 0, true)]
    [InlineData("Equals", true, false, 0, false)]
    [InlineData("Equals", true, true, 0, false)]
    [InlineData("Equals", false, false, 1, false)]
    [InlineData("Equals", false, true, 1, false)]
    [InlineData("StartsWith", false, true, 2, false)]
    [InlineData("EndsWith", false, true, 3, false)]
    public void EachFormPassesItsComparison(string name, bool isStatic, bool ordinal, int comparison, bool negated)
    {
        var callee = isStatic
            ? Method(name, true, [String, String, .. ordinal ? new[] { Comparison } : []])
            : Method(name, false, [String, .. ordinal ? new[] { Comparison } : []]);
        var body = Body([Argument(), Literal("abcd"), .. ordinal ? new[] { Int32(4) } : [], Call(callee, virtualCall: !isStatic)]);

        var rewritten = Rewriter().Rewrite(body);

        string[] call = negated ? ["call:8", "i4:0", "ceq"] : ["call:8"];
        Assert.Equal(["ldarg", $"i4:{comparison}", "i4:4", "i8:28147922879250529", "i8:28147922879250529", .. call, "ret"],
            Shape(rewritten));
    }

    // With the literal on the left, equality passes it after the argument or local it is compared with; a literal that
    // receives Equals compares as string.Equals does, null being unequal.
    [Theory]
    [InlineData("op_Equality", true, false, CilOperation.LoadArgument)]
    [InlineData("Equals", true, true, CilOperation.LoadLocal)]
    [InlineData("Equals", false, false, CilOperation.LoadLocal)]
    [InlineData("Equals", false, true, CilOperation.LoadArgument)]
    public void EqualityTakesTheLiteralOnTheLeft(string name, bool isStatic, bool ordinal, CilOperation load)
    {
        var callee = isStatic
            ? Method(name, true, [String, String, .. ordinal ? new[] { Comparison } : []])
            : Method(name, false, [String, .. ordinal ? new[] { Comparison } : []]);
        var body = Body([Literal("ab"), Op(load, new CilOperand.Index(0)), .. ordinal ? new[] { Int32(4) } : [],
            Call(callee, virtualCall: !isStatic)]);

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal([load == CilOperation.LoadArgument ? "ldarg" : "ldloc", "i4:0", "i4:2", "i4:6422625", "i4:6422625",
            "call:4", "ret"], Shape(rewritten));
    }

    // A branch to a literal on the left lands on what it is compared with, which now comes first.
    [Fact]
    public void ABranchToALiteralOnTheLeftLandsOnTheOtherOperand()
    {
        var body = Body(Branch(1), Literal("ab"), Argument(), Call(Method("op_Equality", true, String, String)));

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(["br", "ldarg", "i4:0", "i4:2", "i4:6422625", "i4:6422625", "call:4", "ret"], Shape(rewritten));
        Assert.Equal(1, Assert.IsType<CilOperand.BranchTarget>(rewritten.Instructions[0].Operand).Offset);
    }

    [Fact]
    public void EveryComparisonInABodyIsRewritten()
    {
        var equality = Method("op_Equality", true, String, String);
        var body = Body(Argument(), Literal("a"), Call(equality), Op(CilOperation.Pop), Argument(), Literal("abcde"), Call(equality));

        var rewritten = Rewriter().Rewrite(body);

        Assert.Equal(["ldarg", "i4:0", "i4:1", "i4:97", "i4:97", "call:2", "pop",
            "ldarg", "i4:0", "i4:5", "i8:28147922879250529", "i8:28429402150994018", "call:8", "ret"], Shape(rewritten));
    }

    public enum Unmatched
    {
        TooLong,
        TwoLiterals,
        LiteralAndNull,
        NullAndLiteral,
        NotOrdinal,
        NoComparisonConstant,
        StartsWithOnTheLeft,
        CallOnTheLeft,
        CultureStartsWith,
        CultureOverload,
        NotABool,
        NotAString,
        OneString,
        OtherType,
        Unresolved,
        NoStringArguments,
        OtherName,
        BranchToTheCall,
        BranchIntoTheLeft,
        ArrayBoundsProof,
        IntegerCheckProof,
        ArrayStoreProof,
        NoLiteral,
        LiteralFirst,
    }

    [Theory]
    [InlineData(Unmatched.TooLong)]
    [InlineData(Unmatched.TwoLiterals)]
    [InlineData(Unmatched.LiteralAndNull)]
    [InlineData(Unmatched.NullAndLiteral)]
    [InlineData(Unmatched.NotOrdinal)]
    [InlineData(Unmatched.NoComparisonConstant)]
    [InlineData(Unmatched.StartsWithOnTheLeft)]
    [InlineData(Unmatched.CallOnTheLeft)]
    [InlineData(Unmatched.CultureStartsWith)]
    [InlineData(Unmatched.CultureOverload)]
    [InlineData(Unmatched.NotABool)]
    [InlineData(Unmatched.NotAString)]
    [InlineData(Unmatched.OneString)]
    [InlineData(Unmatched.OtherType)]
    [InlineData(Unmatched.Unresolved)]
    [InlineData(Unmatched.NoStringArguments)]
    [InlineData(Unmatched.OtherName)]
    [InlineData(Unmatched.BranchToTheCall)]
    [InlineData(Unmatched.BranchIntoTheLeft)]
    [InlineData(Unmatched.ArrayBoundsProof)]
    [InlineData(Unmatched.IntegerCheckProof)]
    [InlineData(Unmatched.ArrayStoreProof)]
    [InlineData(Unmatched.NoLiteral)]
    [InlineData(Unmatched.LiteralFirst)]
    public void OtherCallsStay(Unmatched shape)
    {
        var equality = Method("op_Equality", true, String, String);
        var ordinalEquals = Method("Equals", true, String, String, Comparison);
        var startsWith = Method("StartsWith", false, String, Comparison);
        CilInstruction[] instructions = shape switch
        {
            Unmatched.TooLong => [Argument(), Literal("abcdefghijklmnopq"), Call(equality)],
            Unmatched.TwoLiterals => [Literal("a"), Literal("b"), Call(equality)],
            Unmatched.LiteralAndNull => [Literal("a"), Op(CilOperation.LoadNull), Call(equality)],
            Unmatched.NullAndLiteral => [Op(CilOperation.LoadNull), Literal("a"), Call(equality)],
            Unmatched.NotOrdinal => [Argument(), Literal("a"), Int32(5), Call(ordinalEquals)],
            Unmatched.NoComparisonConstant => [Argument(), Literal("a"), Argument(), Call(ordinalEquals)],
            Unmatched.StartsWithOnTheLeft => [Literal("a"), Argument(), Int32(4), Call(startsWith, virtualCall: true)],
            Unmatched.CallOnTheLeft => [Literal("a"), Argument(), Call(Method("Trim", false)), Call(equality)],
            Unmatched.CultureStartsWith => [Argument(), Literal("a"), Call(Method("StartsWith", false, String), virtualCall: true)],
            Unmatched.CultureOverload => [Argument(), Literal("a"), Int32(1), Op(CilOperation.LoadNull),
                Call(Method("StartsWith", false, String, Bool, Culture), virtualCall: true)],
            Unmatched.NotABool => [Argument(), Literal("a"), Call(Method("CompareOrdinal", true, Int, String, String))],
            Unmatched.NotAString => [Argument(), Literal("a"), Call(Method("Equals", true, String, Culture))],
            Unmatched.OneString => [Literal("a"), Argument(), Call(Method("IsNullOrEmpty", true, String))],
            Unmatched.OtherType => [Argument(), Literal("a"), Call(Method("op_Equality", true, String, String) with
            {
                DeclaringType = CliTypeIdentity.Named(Core, "System", "Other", false),
            })],
            Unmatched.Unresolved => [Argument(), Literal("a"), Op(CilOperation.Call, new CilOperand.Entity(new(Core, 0x0A000001)))],
            Unmatched.NoStringArguments => [Argument(), Literal("a"), Call(Method("Trim", false))],
            Unmatched.OtherName => [Argument(), Literal("a"), Call(Method("Contains", false, String), virtualCall: true)],
            Unmatched.BranchToTheCall => [Argument(), Literal("a"), Call(equality), Branch(2)],
            Unmatched.BranchIntoTheLeft => [Literal("a"), Argument(), Call(equality), Branch(1)],
            Unmatched.LiteralFirst => [Literal("a"), Int32(4), Call(ordinalEquals)],
            _ => [Argument(), Literal("a"), Call(equality)],
        };
        var body = shape == Unmatched.NoLiteral ? Body(Argument(), Argument(), Call(equality)) : Body(instructions);
        body = shape switch
        {
            Unmatched.ArrayBoundsProof => body with { ArrayBoundsProof = new(body.Instructions, [], [], []) },
            Unmatched.IntegerCheckProof => body with { IntegerCheckProof = new(body.Instructions, [], []) },
            Unmatched.ArrayStoreProof => body with { ArrayStoreProof = new(body.Instructions, []) },
            _ => body,
        };

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // A call alone, or a call right after the first instruction, has no room for a literal and a string before it.
    [Fact]
    public void ABodyTooShortForAComparisonStays()
    {
        var body = Body(Literal("a"));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void RejectsAMissingBody()
    {
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private static OrdinalLiteralComparisonRewriter Rewriter() =>
        new(new OrdinalLiteralCallFormReader(new Calls()), new OrdinalLiteralSiteFinder(), new Helpers(), new NonFallthroughEntryFinder());

    private static MethodInstanceModel Method(string name, bool isStatic, params CliTypeIdentity[] parameters) =>
        Method(name, isStatic, name == "CompareOrdinal" ? Int : name == "Trim" ? String : Bool, parameters);

    private static MethodInstanceModel Method(string name, bool isStatic, CliTypeIdentity returns, CliTypeIdentity[] parameters)
    {
        var signature = new MethodSignatureModel(returns, [.. parameters]);
        return new(new MethodDefinitionModel(new EntityKey(Core, 0x06000100), new EntityKey(Core, 0x02000100), name, isStatic,
            signature, 0), String, [], signature);
    }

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
            MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.ManagedReference), 1);
        return new CilMethodBody(method, 8, [CliValueKind.ManagedReference],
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
        { Operation: CilOperation.CompareEqual } => "ceq",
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
        public MethodInstanceModel Resolve(int chunkBytes) => Method($"OrdinalLiteral{chunkBytes}", true, String);
    }
}
