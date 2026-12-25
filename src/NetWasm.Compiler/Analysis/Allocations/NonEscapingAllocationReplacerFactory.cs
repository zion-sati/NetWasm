// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Inlining.Initialization;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations;

internal static class NonEscapingAllocationReplacerFactory
{
    public static INonEscapingAllocationReplacer Create(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        ICalleeMethodBodyReader methodBodies,
        ICalleeKeptAddressReader keptAddresses,
        ICalledMethodResolver calledMethods,
        ITypeRepository types,
        IFieldRepository fieldRepository,
        ITypeDefinitionResolver typeDefinitions,
        IFinalizerResolver finalizers,
        IMethodInitializationTriggerClassifier initializationTriggers,
        IConstantGetterReader getters,
        bool enabled)
    {
        var fields = new AccessedFieldReader(fieldRepository);
        var replaceable = new ReplaceableFieldClassifier(types);
        var copies = new ObjectCopyReader();
        var merger = new ObjectFreshnessMerger();
        var consumers = new StackValueConsumerFinder(new StackEffectResolver(calledMethods));
        var stores = new FieldLocalStoreBuilder(typeDefinitions);
        return new NonEscapingAllocationReplacer(
            new NonFallthroughEntryFinder(),
            new ReplaceableAllocationFinder(new ReplaceableConstructionReader(calledMethods, finalizers,
                new ConstructorFieldStoreReader(methodBodies, calledMethods, initializationTriggers, fields, replaceable, getters))),
            new ObjectReplacementMethodReader(graphs, stacks, new HandlerInstructionFinder()),
            new ReplaceableObjectPlanner(
                new ObjectLocalFinder(copies),
                copies,
                new ObjectUseReader(consumers, fields,
                    new FieldAddressUseReader(consumers, fields, calledMethods, keptAddresses, typeDefinitions)),
                fields,
                replaceable,
                new ObjectUseInterruptionDetector(),
                new ObjectFreshnessProver(new BlockFreshnessReader(merger),
                    new ObjectFreshnessTransfer(new HandlerFreshnessRecorder(merger)), merger)),
            new ObjectReplacementWriter(new LocalZeroingWriter(), new AllocationReplacementBuilder(stores), new ObjectUseReplacementBuilder(stores),
                new ReplacedInstructionSplicer()),
            enabled);
    }
}
