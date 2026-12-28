// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

internal static class CalleeReadersFactory
{
    internal static CalleeReaders Create(
        ICalleeMethodBodyReader bodies,
        ICalledMethodResolver calledMethods,
        ITypeRepository types,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        IMethodRepository methods,
        ISymbolFormatter symbols,
        IRuntimeIntrinsicRegistry intrinsics,
        ILibraryStringTable libraryStrings,
        IDecidedBranchFinder decidedBranches,
        IReplaceableMethodClassifier replaceable,
        IOwnStaticFieldClassifier ownStatics)
    {
        // What a caller holds of the method it calls. The other readers tell of a type's constructor and of a generic method's
        // parameters, which the caller's code does not hold in the place of a call.
        var lasting = new LastingMethodBodyReader(bodies, replaceable);
        var switchDecided = new SwitchDecidedBranchPruner(new BranchLandingReader(), new RangeEntryChecker(), decidedBranches);
        var switchDecidedEntries = new SwitchDecidedEntryFinder(decidedBranches);
        var preciseConstructors = new PreciseStaticConstructorClassifier(methods);
        var resourceTables = new ResourceManagerTableReader(calledMethods, lasting);
        var lookups = new LookupKindReader(lasting, types, preciseConstructors, new ReturnedArgumentClassifier(switchDecidedEntries),
            new ResourceTableLookupReader(switchDecidedEntries, calledMethods, resourceTables));
        return new(
            new ReturningMethodClassifier(lasting, intrinsics),
            new ConstantStringMethodReader(calledMethods, lasting, switchDecided, new LookupResultReader(lookups, libraryStrings), types,
                preciseConstructors),
            lookups,
            resourceTables,
            CompositeFormatCallResolverFactory.Create(calledMethods, lasting, switchDecided),
            new PureReferenceComparisonClassifier(lasting, calledMethods, typeDefinitions, methods, new SharedReturnEpilogueRewriter(), intrinsics),
            new StaticConstructorStoreReader(ownStatics, methods, bodies, new BranchTargetFinder(), new StoredValueFinder()),
            new EffectFreeTypeInitializerClassifier(bodies, fields, ownStatics),
            new NamedParameterReader(bodies),
            new AcceleratedVectorAnswerReader(symbols, bodies));
    }
}
