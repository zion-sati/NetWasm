// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// Composes the rule that puts what a fresh object's fields hold in place of their reads.
internal static class FreshFieldRuleFactory
{
    public static IMethodRewriteRule Create(
        IControlFlowGraphBuilder graphs,
        ICalleeMethodBodyReader methodBodies,
        ICalledMethodResolver calledMethods,
        ITypeRepository types,
        IFieldRepository fieldRepository,
        ITypeFinder typeFinder,
        IDelegateMethodClassifier delegateMethods,
        ITypeDefinitionResolver typeDefinitions,
        ITypeRelationshipClassifier relationships,
        IFinalizerResolver finalizers,
        IBaseTypeResolver baseTypes,
        IMethodInitializationTriggerClassifier initializationTriggers,
        IConstantGetterReader getters)
    {
        var fields = new AccessedFieldReader(fieldRepository);
        var followed = new ReplaceableFieldClassifier(types);
        var slotTypes = new SlotDeclaredTypeReader(new ArgumentTypeReader());
        var references = new ReferenceSlotClassifier(slotTypes, relationships);
        var values = new FreshFieldValueReader(slotTypes, references, typeDefinitions);
        var dropper = new FreshObjectDropper();
        var fieldReader = new FreshFieldStateReader(fields, followed, new FreshFieldDefaultReader());
        var constructors = new FollowedConstructorReader(
            new DelegateConstructorStoreReader(
                new ConstructorFieldStoreReader(methodBodies, calledMethods, initializationTriggers, fields, followed, getters),
                delegateMethods, typeFinder, fieldRepository),
            finalizers);
        return new FreshFieldLoadRewriter(
            new FreshFieldReadClassifier(fields, calledMethods, constructors, new BaseTypeChainReader(baseTypes, typeDefinitions)),
            new FreshFieldLoadFinder(
            graphs,
            new ExceptionalFlowFinder(),
            new AddressTakenVariableFinder(),
            new FreshObjectTransfer(
                new SlotAccessReader(),
                new StackEffectResolver(calledMethods),
                new FreshObjectCreator(calledMethods, constructors, values, dropper),
                fieldReader,
                new FreshFieldWriter(fields, followed, values, dropper),
                new FreshSlotReader(dropper),
                new FreshSlotWriter(dropper),
                dropper),
            new FreshObjectMerger(dropper),
            fieldReader,
            new FreshValueLoadReader(fields, references)));
    }
}
