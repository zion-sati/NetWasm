// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis;

// Array.Copy between arrays whose elements need no conversion calls CopyOfOneType.
public sealed class ArrayCopyCallRewriterTests
{
    private static readonly CliTypeIdentity Ints = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("i4", CliValueKind.I4));
    private static readonly CliTypeIdentity Longs = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("i8", CliValueKind.I8));
    private static readonly CliTypeIdentity Texts = CliTypeIdentity.SzArray(CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, false));
    private static readonly CliTypeIdentity Owners = CliTypeIdentity.SzArray(Owner);
    private static readonly CliTypeIdentity Opens = CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(method: true, 0));
    private static readonly MethodSignatureModel Three = Signature(CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4);
    private static readonly MethodSignatureModel Five =
        Signature(CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.ManagedReference, CliValueKind.I4, CliValueKind.I4);

    [Fact]
    public void ArraysOfOneTypeOrOfReferencesCallTheOverloadOfTheSameParameters()
    {
        Assert.Equal(2, Overload(0, Ints, Ints, null));
        Assert.Equal(2, Overload(0, Texts, Owners, null));
        Assert.Equal(3, Overload(1, Ints, null, Ints, null, null));
    }

    [Fact]
    public void ArraysThatMayConvertOrAreUnknownStay()
    {
        AssertStays(0, Ints, Longs, null);
        AssertStays(0, Texts, Ints, null);
        AssertStays(0, Ints, Texts, null);
        AssertStays(0, Texts, Opens, null);
        AssertStays(0, null, Ints, null);
        AssertStays(0, Ints, null, null);
        AssertStays(0, Owner, Ints, null);
        AssertStays(0, Ints, Owner, null);
        AssertStays(1, Ints, Ints, Longs, null, null);
    }

    [Fact]
    public void ACallControlNeverReachesStays()
    {
        var array = Array();
        var body = Calling(array.Instance(0));
        Assert.Same(body, Rewriter(array, body, ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty).Rewrite(body));
    }

    [Fact]
    public void ABodyWithoutACopyIsNotAnalyzed()
    {
        var program = new DeclaredTypeFixture("Program", "Array", ("Copy", true, Three));
        AssertNotAnalyzed(program, Calling(program.Instance(0)));
        var array = new DeclaredTypeFixture("System", "Array", ("Clear", true, Three), ("Copy", false, Three), ("Copy", true, Signature(CliValueKind.I4)));
        AssertNotAnalyzed(array, Calling(array.Instance(0)));
        AssertNotAnalyzed(array, Calling(array.Instance(1)));
        AssertNotAnalyzed(array, Calling(array.Instance(2)));
        var copy = Array().Instance(0);
        AssertNotAnalyzed(array, Calling(copy with { Definition = copy.Definition with { GenericArity = 1 } }));
        AssertNotAnalyzed(array, Body(Instruction(0, CilOperation.Call), Instruction(1, CilOperation.Return)));
        Assert.Throws<ArgumentNullException>(() => Rewriter(array, null, null).Rewrite(null!));
    }

    private static void AssertNotAnalyzed(DeclaredTypeFixture array, CilMethodBody body) =>
        Assert.Same(body, Rewriter(array, null, null).Rewrite(body));

    private static void AssertStays(int copy, params CliTypeIdentity?[] stack) => Assert.Null(Overload(copy, stack));

    // Which of Array's methods the copy calls instead, or null where it stays.
    private static int? Overload(int copy, params CliTypeIdentity?[] stack)
    {
        var array = Array();
        var body = Calling(array.Instance(copy));
        var types = ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty.Add(0, [null, .. stack]);
        var rewritten = Rewriter(array, body, types).Rewrite(body);
        if (ReferenceEquals(rewritten, body)) return null;
        Assert.Equal(body.Instructions[1], rewritten.Instructions[1]);
        return array.Type.Methods.IndexOf(((CilOperand.MethodInstance)rewritten.Instructions[0].Operand).Value.Definition.Key);
    }

    private static DeclaredTypeFixture Array() => new("System", "Array",
        ("Copy", true, Three), ("Copy", true, Five), ("CopyOfOneType", true, Three), ("CopyOfOneType", true, Five));

    private static MethodSignatureModel Signature(params CliValueKind[] parameters) => MethodSignatureModel.Create(CliValueKind.Void, parameters);

    private static CilMethodBody Calling(MethodInstanceModel called) =>
        Body(Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(called)), Instruction(1, CilOperation.Return));

    // Without a body the graph is never asked for.
    private static ArrayCopyCallRewriter Rewriter(
        DeclaredTypeFixture array, CilMethodBody? body, ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>? types) =>
        new(array, array, array, array, array, body is null ? null! : Graph(body), new Validated(), new Types(types));

    private sealed class Validated : ITypedStackValidator
    {
        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(graph,
            ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty, ImmutableDictionary<int, ImmutableArray<CliValueKind>>.Empty);
    }

    private sealed class Types(ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>? types) : IStaticReferenceTypeAnalyzer
    {
        public ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>> Analyze(ValidatedControlFlowGraph controlFlow) => types!;
    }
}
