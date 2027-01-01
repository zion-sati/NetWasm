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
        var takers = new StackValueTakerFinder(new StackEffectResolver(calledMethods));
        var consumers = new StackValueConsumerFinder(takers);
        var stores = new FieldLocalStoreBuilder(typeDefinitions);
        var locals = new ObjectLocalFinder(copies);
        return new NonEscapingAllocationReplacer(
            new NonFallthroughEntryFinder(),
            new ReplaceableAllocationFinder(new ReplaceableConstructionReader(new ReplaceableClassReader(calledMethods, finalizers),
                new ConstructorFieldStoreReader(methodBodies, calledMethods, initializationTriggers, fields, replaceable, getters))),
            new ObjectReplacementMethodReader(graphs, stacks, new HandlerInstructionFinder()),
            new ReplaceableObjectPlanner(
                locals,
                copies,
                new ObjectUseReader(consumers, fields,
                    FieldAddressUseReaderFactory.Create(takers, fields, calledMethods, keptAddresses, typeDefinitions)),
                fields,
                replaceable,
                new ObjectUseInterruptionDetector(),
                ObjectFreshnessProverFactory.Create()),
            new AllocationGrouper(locals),
            new ObjectReplacementWriter(new LocalZeroingWriter(), new AllocationReplacementBuilder(stores), new ObjectUseReplacementBuilder(stores),
                new ReplacedInstructionSplicer()),
            enabled);
    }
}
