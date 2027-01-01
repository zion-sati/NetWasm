// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.ReturnedArguments;

internal static class ReturnedArgumentReplacerFactory
{
    // The replacer, after the calls that lend it variables by their address return them instead; itself where variables whose
    // address is taken stay in memory.
    internal static IStructLocalScalarReplacer Create(
        IStructLocalScalarReplacer replacer,
        AddressTakenValuePromotionPolicy promotion,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        ICalleeMethodBodyReader calleeBodies,
        IPassedAddressLifetimeReader lifetimes,
        IStructSplitShapes shapes,
        ISlotDeclaredTypeReader types,
        IReturnedValueMembersResolver members) =>
        promotion == AddressTakenValuePromotionPolicy.Disabled
            ? replacer
            : new ReturnedArgumentStructLocalScalarReplacer(replacer, new ReturnedArgumentCallRewriter(
                graphs, stacks, new StackValueOriginAnalysis(),
                new ReturnedArgumentCallFinder(
                    calledMethods,
                    new KnownArgumentCopyClassifier(new CompilerHandledCallClassifier(intrinsics)),
                    new BorrowedVariableFinder(calledMethods, lifetimes),
                    new OverwrittenVariableAddressFinder(new SlotAccessReader()),
                    new ReturnableArgumentClassifier(calleeBodies, lifetimes),
                    new ReturnedValueCounter(shapes),
                    types),
                new ReturnedArgumentCallWriter(members),
                new ReplacedInstructionSplicer()));
}
