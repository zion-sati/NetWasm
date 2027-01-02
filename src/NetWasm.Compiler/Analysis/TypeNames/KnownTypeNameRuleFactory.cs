// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.CompositeFormats.ConstantFormats;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.TypeNames;

// Abstract Factory: the rules that write the name of a type the compiler knows as text. A method's own types are known
// when it is specialized, and the types only the whole program names later, so both stages run them.
internal static class KnownTypeNameRuleFactory
{
    public static ImmutableArray<IMethodRewriteRule> Create(
        ICalledMethodResolver calledMethods,
        ISymbolFormatter symbols,
        IClosedTypeNameReader names,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ITypeFinder types,
        IMethodRepository methods,
        IMethodInstanceResolver instances)
    {
        var known = new KnownTypeBodyAnalyzer(new KnownTypeObjectReader(), graphs, stacks,
            new StackSlotOriginAnalyzer(new PushedValueCounter(calledMethods)),
            new ReachingStores(StoredSlots.LocalsAndTheirStart));
        return
        [
            new KnownTypeNameCallRewriter(new TypeNameCallReader(calledMethods, symbols), known, names),
            new KnownTypeNameFormatRewriter(new StringFormatArgumentReader(calledMethods, symbols), known, names,
                new StringFormatResolver(types, methods, instances, symbols)),
        ];
    }
}
