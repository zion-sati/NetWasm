// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CompositeFormats;

internal static class ConstantCompositeFormatRewriterFactory
{
    public static ConstantCompositeFormatRewriter Create(
        ICompositeFormatCallResolver formatCalls,
        IToStringOnlyTypeClassifier toStringOnly,
        INullableTypeResolver nullables,
        ITypeFinder types,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        IStackSlotOriginAnalyzer origins,
        IStaticReferenceTypeAnalyzer staticTypes) =>
        new(
            formatCalls,
            graphs,
            stacks,
            origins,
            staticTypes,
            new CompositeFormatArgumentLocator(),
            new CompositeFormatReceiverVerifier(),
            new CompositeFormatStringReader(),
            new CompositeFormatArgumentTyper(toStringOnly, nullables, types),
            new CompositeFormatTextSelector(),
            new CompositeFormatCallWriter(
                new StringFormatResolver(types, methods, methodInstances, symbols),
                new IntegerTextResolver(types, methods, methodInstances, symbols),
                new TypedFormatResolver(types, methods, methodInstances, symbols)));
}
