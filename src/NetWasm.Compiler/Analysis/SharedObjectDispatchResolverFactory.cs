// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal static class SharedObjectDispatchResolverFactory
{
    public static ISharedObjectDispatchResolver Create(
        ITypeFinder typeFinder,
        IMethodRepository methods,
        IMethodInstanceResolver methodInstances,
        ISymbolFormatter symbols,
        ProgramTypesPolicy programTypes)
    {
        var objectMethods = new ObjectMethodBodyNamer();
        return new SharedObjectDispatchResolver(
            programTypes == ProgramTypesPolicy.Open ? new FormattedTextBodyNamer(objectMethods) : objectMethods,
            typeFinder, methods, methodInstances, symbols);
    }
}
