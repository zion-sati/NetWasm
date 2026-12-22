// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats.HexHoles;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

internal static class InterpolatedHexHoleRewriterFactory
{
    internal static InterpolatedHexHoleRewriter Create(
        ICalledMethodResolver calledMethods,
        ITypeFinder types,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks)
    {
        var plainProviders = new PlainProviderClassifier(calledMethods);
        return new(graphs, stacks, new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)), new IntegerHoleReader(),
            new PlainHandlerLocalFinder(calledMethods, new ProviderLocalFinder(plainProviders), plainProviders),
            new HexHoleHelperResolver(types, methods, methodInstances, symbols));
    }
}
