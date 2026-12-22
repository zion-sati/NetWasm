// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats;

public sealed class InterpolatedHexHoleRewriterFactoryTests
{
    private static readonly MethodInstanceModel Constructor = HandlerCode.Method(".ctor", HandlerCode.DefaultHandler,
        parameters: [HandlerCode.Int, HandlerCode.Provider]);
    private static readonly MethodInstanceModel Hole = HandlerCode.Method("AppendFormatted", HandlerCode.DefaultHandler, [HandlerCode.Int],
        parameters: [CliTypeIdentity.GenericParameter(method: true, 0), HandlerCode.Text]);

    // new Handler(argument, provider), then handler.AppendFormatted(argument, "X2"), with the provider null or kept in a local.
    [Fact]
    public void AHoleOfAHandlerWithoutACustomFormatterCallsItsHelper()
    {
        Assert.Equal("AppendDefault", CalledFor(code => code.Null()));
        Assert.Equal("AppendDefault", CalledFor(code => code.Load(1), code => code.Null().Store(1)));
        Assert.Equal("AppendFormatted", CalledFor(code => code.Argument()));
        Assert.Equal("AppendFormatted", CalledFor(code => code.Load(1), code => code.Argument().Store(1)));
    }

    private static string CalledFor(Func<HandlerCode, HandlerCode> provider, Func<HandlerCode, HandlerCode>? before = null)
    {
        var code = before is null ? new HandlerCode() : before(new HandlerCode());
        code = provider(code.Address(0).Argument()).Call(Constructor, pops: 3)
            .Address(0).Argument().String("X2").Call(Hole, pops: 3);
        var call = code.Count - 1;
        code.Add(CilOperation.Return, pushes: 0);
        var helpers = new HexHoleHelpers();

        var rewritten = InterpolatedHexHoleRewriterFactory.Create(new OperandMethods(), helpers, helpers, helpers, helpers,
            new ControlFlowGraphBuilderFactory().Create(), new Stacks(code)).Rewrite(code.Body);

        return ((CilOperand.MethodInstance)rewritten.Instructions[call].Operand).Value.Definition.Name;
    }

    private sealed class Stacks(HandlerCode code) : ITypedStackValidator
    {
        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) => new(graph, code.Stacks, code.Stacks);
    }
}
