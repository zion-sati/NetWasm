// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.FormatCalls;
using NetWasm.Compiler.Tests.Analysis.CompositeFormats.HexHoles;

namespace NetWasm.Compiler.Tests.Analysis.CompositeFormats;

public sealed class CompositeFormatCallResolverFactoryTests
{
    // static string Forward(string format, object value) => string.Format(format, value);
    [Fact]
    public void AForwarderMakesTheCallItReaches()
    {
        var format = FormatMethods.Method("Format", FormatMethods.Text, FormatMethods.Text, FormatMethods.Object);
        var forwarder = FormatMethods.Method("Forward", FormatMethods.Resources, FormatMethods.Text, FormatMethods.Object);
        var bodies = new Bodies(FormatMethods.Body(FormatMethods.Load(0), FormatMethods.Load(1), FormatMethods.Call(format), FormatMethods.Return));

        var resolver = CompositeFormatCallResolverFactory.Create(new OperandMethods(), bodies, bodies);

        Assert.Equal(new CompositeFormatCall(1, Provider: false),
            resolver.Resolve(new(0, 1, CilOperation.Call, new CilOperand.MethodInstance(forwarder))));
    }

    private sealed class Bodies(CilMethodBody forward) : ICalleeMethodBodyReader, ISwitchDecidedBranchPruner
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = forward;
            return true;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            TryReadMethodBody(method.Definition, out body);

        public CilMethodBody Prune(CilMethodBody body) => body;
    }
}
