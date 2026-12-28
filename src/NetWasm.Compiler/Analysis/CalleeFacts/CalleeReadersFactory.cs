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
        IOwnStaticFieldClassifier ownStatics)
    {
        var switchDecided = new SwitchDecidedBranchPruner(new BranchLandingReader(), new RangeEntryChecker(), decidedBranches);
        var switchDecidedEntries = new SwitchDecidedEntryFinder(decidedBranches);
        var preciseConstructors = new PreciseStaticConstructorClassifier(methods);
        var resourceTables = new ResourceManagerTableReader(calledMethods, bodies);
        var lookups = new LookupKindReader(bodies, types, preciseConstructors, new ReturnedArgumentClassifier(switchDecidedEntries),
            new ResourceTableLookupReader(switchDecidedEntries, calledMethods, resourceTables));
        return new(
            new ReturningMethodClassifier(bodies, intrinsics),
            new ConstantStringMethodReader(calledMethods, bodies, switchDecided, new LookupResultReader(lookups, libraryStrings), types,
                preciseConstructors),
            lookups,
            resourceTables,
            CompositeFormatCallResolverFactory.Create(calledMethods, bodies, switchDecided),
            new PureReferenceComparisonClassifier(bodies, calledMethods, typeDefinitions, methods, new SharedReturnEpilogueRewriter(), intrinsics),
            new StaticConstructorStoreReader(ownStatics, methods, bodies, new BranchTargetFinder(), new StoredValueFinder()),
            new EffectFreeTypeInitializerClassifier(bodies, fields, ownStatics),
            new NamedParameterReader(bodies),
            new AcceleratedVectorAnswerReader(symbols, bodies));
    }
}
