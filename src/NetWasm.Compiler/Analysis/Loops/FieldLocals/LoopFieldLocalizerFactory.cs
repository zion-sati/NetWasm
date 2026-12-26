// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal static class LoopFieldLocalizerFactory
{
    public static ILoopStoreForwarder Create(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        IStructFieldUseReader uses,
        ICalleeKeptAddressReader callees,
        ICallAddressLifetimeReader lifetimes,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodBranchLayoutReader layouts,
        IRoslynLoopFinder loops,
        IHandlerInstructionFinder handlers,
        ISkippableLoopInstructionFinder skippable,
        IStackDepthFitter depths,
        bool enabled)
    {
        var paths = new FieldPathComparer(fields);
        return new LoopFieldLocalizer(
            layouts,
            loops,
            new LoopFieldMethodReader(graphs, stacks, handlers, uses, new PassedAddressResolver(callees, lifetimes), new EarliestReturnFinder()),
            new WholeSpanFieldFinder(
                new LoopFieldFinder(paths, new AccessedFieldReader(fields), new RareLoopInstructionFinder(skippable), new CaughtInstructionFinder(),
                    new FieldWriteBackFinder(paths)),
                paths, types, fields),
            new LoopFieldWriter(depths),
            enabled);
    }
}
