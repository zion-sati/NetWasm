// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.AddressLifetimes;

internal static class CallAddressLifetimeReaderFactory
{
    public static ICallAddressLifetimeReader Create(
        ICalleeMethodBodyReader bodies,
        IRuntimeIntrinsicRegistry intrinsics,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalledMethodResolver calledMethods,
        IFieldRepository fields,
        ITypeDefinitionResolver typeDefinitions)
    {
        var carriers = new AddressCarrierClassifier(typeDefinitions);
        var accessed = new AccessedFieldReader(fields);
        var argumentTypes = new ArgumentTypeReader();
        var given = new GivenArgumentTypeReader(argumentTypes);
        var parts = new PartAccessDecider(accessed, typeDefinitions, calledMethods, argumentTypes);
        var effects = new StackEffectResolver(calledMethods);
        return new CallAddressLifetimeReader(carriers, new SpreadingAnswerReader<AddressedCallee>(new AddressEscapeReader(
            bodies, intrinsics, new IntrinsicAddressClassifier(carriers, given), graphs, stacks,
            new GivenCalleeReader(carriers, calledMethods, given),
            new RetypedCarrierFinder(
                carriers, argumentTypes, new StructFieldUseReader(graphs, effects, calledMethods, accessed, parts, new ReversePostorderPlacer()),
                accessed, calledMethods),
            [
                new ConvertedAddressDetector(effects, argumentTypes),
                new StoredAddressDetector(carriers, accessed, calledMethods, given, new OwnVariablePartReader(accessed, parts, argumentTypes), parts),
            ])));
    }
}
