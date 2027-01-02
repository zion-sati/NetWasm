// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.Analysis.TypeNames;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeNames;

using static Constants.ConstantRewriteTestSupport;
using static KnownTypeNameFixtures;

public sealed class KnownTypeNameFormatRewriterTests
{
    private static readonly CliTypeIdentity RuntimeType = Named("System", "Type");
    private static readonly CliTypeIdentity Member = Named("System.Reflection", "MemberInfo");

    // x.GetType() stays, for the exception it throws when x is null.
    [Fact]
    public void AMessageOfAKnownTypeIsGivenItsText()
    {
        var rewritten = Rewriter().Rewrite(Body(
        [
            Format(0),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Instruction(2, CilOperation.GetObjectType, new CilOperand.ExactType(Known)),
            Print(3, RuntimeType),
            .. Drops(4),
        ])).Instructions;

        Assert.Equal([CilOperation.GetObjectType, CilOperation.Pop, CilOperation.LoadString, CilOperation.Call],
            rewritten.Skip(2).Take(4).Select(static instruction => instruction.Operation));
        Assert.Equal("DisplayName of Fixture.Known", Text(rewritten[4]));
        Assert.Equal([CompositeFormatValues.String], Printed(rewritten[5]));
    }

    // An inlined SR.Format holds its arguments in locals.
    [Fact]
    public void ATypeHeldInALocalIsPrintedAsItsText()
    {
        var rewritten = Rewriter().Rewrite(Body(
        [
            Token(0),
            TypeOf(1, Known),
            Instruction(2, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Format(3),
            Instruction(4, CilOperation.LoadLocal, new CilOperand.Index(0)),
            Print(5, RuntimeType),
            .. Drops(6),
        ]) with
        { Locals = [CliValueKind.ManagedReference] }).Instructions;

        Assert.Equal([CilOperation.LoadLocal, CilOperation.Pop, CilOperation.LoadString, CilOperation.Call],
            rewritten.Skip(4).Take(4).Select(static instruction => instruction.Operation));
        Assert.Equal([CompositeFormatValues.String], Printed(rewritten[7]));
    }

    [Fact]
    public void OnlyTheArgumentsOfKnownTypesChange()
    {
        var rewritten = Rewriter().Rewrite(Body(
        [
            Format(0),
            Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)),
            Token(2),
            TypeOf(3, Known),
            Print(4, RuntimeType, RuntimeType),
            .. Drops(5),
        ])).Instructions;

        Assert.Equal("DisplayName of Fixture.Known", Text(rewritten[5]));
        Assert.Equal([RuntimeType, CompositeFormatValues.String], Printed(rewritten[6]));
    }

    // Another reader needs the Type, and an argument of another type the member the formatter is made for.
    [Fact]
    public void ATypeReadElsewhereOrPrintedAsAnotherTypeStays()
    {
        Unchanged(Format(0), Token(1), TypeOf(2, Known), Instruction(3, CilOperation.Duplicate), Instruction(4, CilOperation.StoreLocal, new CilOperand.Index(0)),
            Print(5, RuntimeType));
        Unchanged(Format(0), Token(1), TypeOf(2, Known), Instruction(3, CilOperation.Duplicate), Print(4, RuntimeType, RuntimeType));
        Unchanged(Format(0), Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)), Token(2), TypeOf(3, Known),
            Print(4, RuntimeType, Member));
    }

    [Fact]
    public void ATypeWithoutItsNameStays() =>
        Unchanged(new UnreadTypeNameReader(), Format(0), Token(1), TypeOf(2, Known), Print(3, RuntimeType));

    // The analysis has no stack in code nothing reaches.
    [Fact]
    public void AMessageNothingReachesStays()
    {
        var body = Body([.. Returns(0), Format(2), Token(3), TypeOf(4, Known), Print(5, RuntimeType), .. Drops(6)]);

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // Following values costs an analysis, which a method that cannot change is spared.
    [Fact]
    public void AMethodThatPrintsNoTypeOrNamesNoneIsNotAnalyzed()
    {
        var rewriter = Rewriter(graphs: new NoGraphs());
        foreach (var body in new[]
        {
            Body([Token(0), TypeOf(1, Known), .. Drops(2)]),
            Body([Format(0), Token(1), TypeOf(2, Known), Print(3, Member), .. Drops(4)]),
            Body([Format(0), Instruction(1, CilOperation.LoadArgument, new CilOperand.Index(0)), Print(2, RuntimeType), .. Drops(3)]),
        })
        {
            Assert.Same(body, rewriter.Rewrite(body));
        }
        Assert.Throws<ArgumentNullException>(() => rewriter.Rewrite(null!));
    }

    private static void Unchanged(params CilInstruction[] instructions) => Unchanged(new KindNames(), instructions);

    private static void Unchanged(IClosedTypeNameReader names, params CilInstruction[] instructions)
    {
        var body = Body([.. instructions, .. Drops(instructions.Length)]) with { Locals = [CliValueKind.ManagedReference] };

        Assert.Same(body, Rewriter(names).Rewrite(body));
    }

    private static CilInstruction Format(int offset) => Instruction(offset, CilOperation.LoadString, new CilOperand.UserString("{0}"));

    private static CilInstruction Print(int offset, params CliTypeIdentity[] arguments) =>
        Instruction(offset, CilOperation.Call, new CilOperand.MethodInstance(Formatter(arguments)));

    private static ImmutableArray<CliTypeIdentity> Printed(CilInstruction call) =>
        Assert.IsType<CilOperand.MethodInstance>(call.Operand).Value.MethodArguments;

    private static MethodInstanceModel Formatter(CliTypeIdentity[] arguments)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference,
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, arguments.Length + 1)]);
        return new(new(new(Assembly, 0x06000060), TypeKey, "Format", true, signature, 1), Owner, [.. arguments], signature);
    }

    private static KnownTypeNameFormatRewriter Rewriter(IClosedTypeNameReader? names = null, IControlFlowGraphBuilder? graphs = null) =>
        new(new FormatCalls(), Analyzer(graphs), names ?? new KindNames(), new Formatters());

    private sealed class FormatCalls : IStringFormatArgumentReader
    {
        public ImmutableArray<CliTypeIdentity>? Read(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } ? method.MethodArguments : null;
    }

    private sealed class Formatters : IStringFormatResolver
    {
        public MethodInstanceModel Resolve(CliTypeIdentity[] typeArguments) => Formatter(typeArguments);
    }
}
