// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Analysis.ValueSets.BodyWalks;
using NetWasm.Compiler.Analysis.ValueSets.FieldValues;
using NetWasm.Compiler.Analysis.ValueSets.Objects;
using NetWasm.Compiler.Analysis.ValueSets.Reach;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;

namespace NetWasm.Compiler.Analysis.ValueSets;

// Composes the value flow over a compile's programs, whose bodies follow as many variables as the allowance has room for
// (TrackedVariables), and may use an object only once one exists.
internal static class ValueFlowRunnerFactory
{
    internal static IValueFlowRunner Create(ReceiverFlowServices receiverFlow, ICalledMethodResolver calls,
        ITypeOperandResolver typeOperands, ITypeDefinitionResolver typeDefinitions, ITypeIdentityResolver typeIdentities,
        ITypeRepository typeRepository, IFieldRepository fields, IBaseTypeResolver baseTypes,
        IDispatchSiteKeyBuilder siteKeys, IDelegateTypeRecognizer delegates, IRuntimeIntrinsicRegistry intrinsics,
        IProgramFactQueries programFacts, IRunningBodyClassifier runningBodies, IBuiltWithoutILBaseTypes built, int variableAllowance,
        bool followsObjects)
    {
        var written = new RuntimeWrittenFields(typeRepository);
        var chains = new BaseTypeChainReader(baseTypes, typeDefinitions);
        var classes = new ConstructorBuiltClassClassifier(typeIdentities, typeDefinitions, baseTypes);
        var defaults = new InstanceFieldDefaults(classes, written, new ConstantFieldStorageReader(typeDefinitions));
        var unconstructed = new UnconstructedTypeFinder(chains);
        var arguments = new ArgumentTypeReader();
        return new ValueFlowRunner(
            new ViewedTypeFinder(receiverFlow),
            new UnseenFieldValueReaderFactory(written, built, defaults),
            new AlwaysSetFieldFinder(fields, defaults, unconstructed,
                InitializedFieldFinderFactory.Create(new StackEffectResolver(calls), calls, fields, chains)),
            followsObjects ? new ConstructedClassFinder(unconstructed, built, classes) : new UnfollowedClassFinder(),
            new ValueFlowEngineFactory(
                new ValueFlowSummarizerFactory(calls, new ValueFieldReader(fields, typeIdentities), arguments, typeOperands, siteKeys, delegates,
                    new LaterAnsweredQueryClassifier(programFacts), intrinsics, typeDefinitions, runningBodies, variableAllowance),
                new MakeableTypeFinder(calls), typeDefinitions, arguments, intrinsics, runningBodies,
                new EntryCalledMethodClassifier(new StartupPreflightClassifier(typeRepository), typeRepository), chains));
    }
}
