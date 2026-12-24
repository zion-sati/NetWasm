// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats;

// Local 0 holds plain handlers, local 1 does not.
public sealed class InterpolatedHexHoleRewriterTests
{
    private static readonly MethodInstanceModel Hole = HandlerCode.Method("AppendFormatted", HandlerCode.DefaultHandler, [HandlerCode.Int]);
    private static readonly MethodInstanceModel Helper = HandlerCode.Method("AppendDefault", HandlerCode.Builder, [HandlerCode.Int]);

    [Fact]
    public void AConstantHexadecimalHoleCallsTheHelper()
    {
        var code = Append(Append(new HandlerCode()), format: "x");
        var body = code.Body;
        var analyses = new Analyses(code);

        var rewritten = Rewriter(analyses).Rewrite(body);

        Assert.Equal([3, 7], Enumerable.Range(0, body.Instructions.Length).Where(index => rewritten.Instructions[index] != body.Instructions[index]));
        foreach (var index in new[] { 3, 7 })
        {
            Assert.Equal((CilOperation.Call, new CilOperand.MethodInstance(Helper)),
                (rewritten.Instructions[index].Operation, (CilOperand.MethodInstance)rewritten.Instructions[index].Operand));
        }
        Assert.Equal(1, analyses.LocalSearches);
    }

    [Fact]
    public void AnyOtherHoleKeepsItsCall()
    {
        HandlerCode[] codes =
        [
            Append(new HandlerCode(), format: "D2"),
            Append(new HandlerCode(), local: 1),
            Append(new HandlerCode()).Unreached(),
            new HandlerCode().Argument().Call(Hole, pops: 1),
            new HandlerCode().Address(0).Argument().Argument().Call(Hole, pops: 3),
            new HandlerCode().Address(0).Argument().String("X").Merged().Call(Hole, pops: 3),
            new HandlerCode().Address(0).Merged().Argument().String("X").Call(Hole, pops: 3),
            new HandlerCode().Argument().Argument().String("X").Call(Hole, pops: 3),
        ];
        foreach (var code in codes)
        {
            var body = code.Body;
            Assert.Same(body, Rewriter(new Analyses(code)).Rewrite(body));
        }
    }

    [Fact]
    public void ABodyWithoutAHoleIsNotAnalyzed()
    {
        var code = new HandlerCode().Null();
        var body = code.Body;
        var analyses = new Analyses(code);

        Assert.Same(body, Rewriter(analyses).Rewrite(body));
        Assert.Equal(0, analyses.Validations);
        Assert.Throws<ArgumentNullException>(() => Rewriter(analyses).Rewrite(null!));
    }

    // handler.AppendFormatted(argument, format)
    private static HandlerCode Append(HandlerCode code, int local = 0, string format = "X2") =>
        code.Address(local).Argument().String(format).Call(Hole, pops: 3);

    private static InterpolatedHexHoleRewriter Rewriter(Analyses analyses) => new(analyses, analyses, analyses, analyses, analyses, analyses);

    private sealed class Analyses(HandlerCode code) : IControlFlowGraphBuilder, ITypedStackValidator, IStackSlotOriginAnalyzer,
        IIntegerHoleReader, IPlainHandlerLocalFinder, IHexHoleHelperResolver
    {
        public int Validations { get; private set; }

        public int LocalSearches { get; private set; }

        public ControlFlowGraph Build(CilMethodBody methodBody) => null!;

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Validations++;
            return new(graph, code.Stacks, code.Stacks);
        }

        public StackSlotOrigins Analyze(ValidatedControlFlowGraph controlFlow) => code.Origins;

        public IntegerHole? Read(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance { Value: var method } && ReferenceEquals(method, Hole) ? new(method, 2) : null;

        public IReadOnlyDictionary<int, bool> Find(HandlerBody body)
        {
            LocalSearches++;
            return new Dictionary<int, bool> { [0] = true, [1] = false };
        }

        public MethodInstanceModel Resolve(IntegerHole hole)
        {
            Assert.Equal(new IntegerHole(Hole, 2), hole);
            return Helper;
        }
    }
}
