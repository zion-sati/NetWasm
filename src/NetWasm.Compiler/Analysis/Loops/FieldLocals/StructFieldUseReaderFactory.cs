// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal static class StructFieldUseReaderFactory
{
    public static IStructFieldUseReader Create(
        IControlFlowGraphBuilder graphs,
        ICalledMethodResolver calledMethods,
        IFieldRepository fields,
        ITypeDefinitionResolver typeDefinitions)
    {
        var accessed = new AccessedFieldReader(fields);
        return new StructFieldUseReader(graphs, new StackEffectResolver(calledMethods), calledMethods, accessed,
            new PartAccessDecider(accessed, typeDefinitions, calledMethods, new ArgumentTypeReader()),
            new ReversePostorderPlacer());
    }
}
