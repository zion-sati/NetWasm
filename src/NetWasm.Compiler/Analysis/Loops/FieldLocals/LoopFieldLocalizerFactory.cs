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
        IPassedAddressResolver passed,
        ILoopFieldOwnerFinder owners,
        CilOperation source,
        CilOperation push,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodBranchLayoutReader layouts,
        IRoslynLoopFinder loops,
        IHandlerInstructionFinder handlers,
        ISkippableLoopInstructionFinder skippable,
        ILoopFieldSelector selector,
        ILoopFieldWriter writer,
        bool enabled)
    {
        var paths = new FieldPathComparer(fields);
        return new LoopFieldLocalizer(
            layouts,
            loops,
            new LoopFieldMethodReader(graphs, stacks, handlers, uses, passed, new EarliestReturnFinder(), owners, push),
            new WholeSpanFieldFinder(
                new LoopFieldFinder(paths, new AccessedFieldReader(fields), new RareLoopInstructionFinder(skippable), new CaughtInstructionFinder(),
                    new FieldWriteBackFinder(paths)),
                paths, types, fields),
            selector,
            writer,
            source,
            enabled);
    }
}
