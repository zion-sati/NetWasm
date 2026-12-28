// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ExpressionTrees;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.ExpressionTrees;

// Expression.NewArrayBounds(typeof(T), new[] { a, b }) calls RectangularArrayBounds.Create<T[,]>.
public sealed class RectangularArrayBoundsCallRewriterTests
{
    private static readonly CliTypeIdentity Node = HandlerCode.Type("System.Linq.Expressions", "Expression");
    private static readonly EntityKey NodeKey = new(HandlerCode.Assembly, 0x02000010);
    private static readonly EntityKey TypeKey = new(HandlerCode.Assembly, 0x02000011);
    private static readonly CliTypeIdentity SystemType = HandlerCode.Type("System", "Type");
    private static readonly MethodInstanceModel TypeOf = Method("GetTypeFromHandle", SystemType);
    private static readonly MethodInstanceModel Bounds = Method("NewArrayBounds", Node, SystemType, CliTypeIdentity.SzArray(Node));
    private static readonly DeclaredTypeFixture Factory = new("System.Linq.Expressions", "RectangularArrayBounds",
        ("Create", true, MethodSignatureModel.Create(CliValueKind.ManagedReference)));
    private static readonly TypedTreeMethodResolver Helpers = new(Factory, Factory, Factory, Factory);

    [Fact]
    public void AnArrayOfSeveralDimensionsIsMadeByItsType()
    {
        var code = Tree(dimensions: 3);
        var body = code.Body;

        var rewritten = Rewriter(code).Rewrite(body);

        var last = body.Instructions.Length - 1;
        Assert.Equal(body.Instructions[..last], rewritten.Instructions[..last]);
        var called = Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[last].Operand).Value;
        Assert.Equal((Factory.Identity, "Create"), (called.DeclaringType, called.Definition.Name));
        Assert.Equal([CliTypeIdentity.Array(HandlerCode.Int, 3)], called.MethodArguments.AsEnumerable());
    }

    [Fact]
    public void AnyOtherCallStays()
    {
        HandlerCode[] codes =
        [
            Tree(dimensions: 1),
            Tree(dimensions: 0),
            Tree(call: Method("NewArrayInit", Node, SystemType, CliTypeIdentity.SzArray(Node))),
            Tree(call: Method("NewArrayBounds", SystemType, SystemType, CliTypeIdentity.SzArray(Node))),
            Tree(call: Method("NewArrayBounds", Node, SystemType, Node)),
            Tree(typeOf: Method("GetType", SystemType)),
            Tree(element: CliTypeIdentity.GenericParameter(method: true, 0)),
            Tree(element: CliTypeIdentity.Primitive("void", CliValueKind.Void)),
            Tree().Unreached(),
            // The type or the array comes from somewhere else, or the length is not a constant.
            new HandlerCode().Argument().Argument().Call(Bounds, pops: 2, pushes: 1),
            new HandlerCode().Argument().Call(TypeOf, pops: 1, pushes: 1).Argument().Call(Bounds, pops: 2, pushes: 1),
            Token(new HandlerCode()).Call(TypeOf, pops: 1, pushes: 1).Argument().Call(Bounds, pops: 2, pushes: 1),
            Token(new HandlerCode()).Call(TypeOf, pops: 1, pushes: 1).Argument().Add(CilOperation.NewArray, pops: 1).Call(Bounds, pops: 2, pushes: 1),
            Token(new HandlerCode()).Call(TypeOf, pops: 1, pushes: 1).Merged().Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(2))
                .Add(CilOperation.NewArray, pops: 1).Call(Bounds, pops: 2, pushes: 1),
        ];
        foreach (var code in codes)
        {
            var body = code.Body;
            Assert.Same(body, Rewriter(code).Rewrite(body));
        }
    }

    [Fact]
    public void ItNeedsItsCollaboratorsAndABody()
    {
        var a = new Analyses(new());
        var f = Factory;
        Assert.Throws<ArgumentNullException>("graphs", () => new RectangularArrayBoundsCallRewriter(null!, a, a, f, Helpers, f));
        Assert.Throws<ArgumentNullException>("stacks", () => new RectangularArrayBoundsCallRewriter(a, null!, a, f, Helpers, f));
        Assert.Throws<ArgumentNullException>("origins", () => new RectangularArrayBoundsCallRewriter(a, a, null!, f, Helpers, f));
        Assert.Throws<ArgumentNullException>("calledMethods", () => new RectangularArrayBoundsCallRewriter(a, a, a, null!, Helpers, f));
        Assert.Throws<ArgumentNullException>("typedMethods", () => new RectangularArrayBoundsCallRewriter(a, a, a, f, null!, f));
        Assert.Throws<ArgumentNullException>("symbols", () => new RectangularArrayBoundsCallRewriter(a, a, a, f, Helpers, null!));
        Assert.Throws<ArgumentNullException>("body", () => Rewriter(new()).Rewrite(null!));
    }

    // typeof(element), new Expression[dimensions] with each bound stored in a copy of it, then the call.
    private static HandlerCode Tree(int dimensions = 2, MethodInstanceModel? call = null, MethodInstanceModel? typeOf = null, CliTypeIdentity? element = null)
    {
        var code = Token(new HandlerCode(), element).Call(typeOf ?? TypeOf, pops: 1, pushes: 1)
            .Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(dimensions)).Add(CilOperation.NewArray, pops: 1);
        for (var dimension = 0; dimension < dimensions; dimension++)
        {
            code.Add(CilOperation.Duplicate, pops: 1, pushes: 2).Add(CilOperation.LoadInt32, new CilOperand.ConstantI4(dimension))
                .Argument().Add(CilOperation.StoreArrayElementReference, pops: 3, pushes: 0);
        }
        return code.Call(call ?? Bounds, pops: 2, pushes: 1);
    }

    // Each owner has a key of its own, by which the calls' declaring types are named.
    private static MethodInstanceModel Method(string name, CliTypeIdentity owner, params CliTypeIdentity[] parameters)
    {
        var method = HandlerCode.Method(name, owner, isStatic: true, parameters: parameters);
        return method with { Definition = method.Definition with { DeclaringType = owner.Equals(Node) ? NodeKey : TypeKey } };
    }

    private static HandlerCode Token(HandlerCode code, CliTypeIdentity? element = null) =>
        code.Add(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(element ?? HandlerCode.Int));

    private static RectangularArrayBoundsCallRewriter Rewriter(HandlerCode code)
    {
        var analyses = new Analyses(code);
        return new(analyses, analyses, analyses, Factory, Helpers, analyses);
    }

    private sealed class Analyses(HandlerCode code) : IControlFlowGraphBuilder, ITypedStackValidator, IStackSlotOriginAnalyzer, ISymbolFormatter
    {
        public ControlFlowGraph Build(CilMethodBody methodBody) => null!;

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(graph, code.Stacks, code.Stacks);

        public StackSlotOrigins Analyze(ValidatedControlFlowGraph controlFlow) => code.Origins;

        public string Format(EntityKey key) => key == NodeKey ? "System.Linq.Expressions.Expression" : "System.Type";

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
