// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.CompositeFormats;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Analysis.LibraryMessages;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

/// <summary>
/// What a compile without optimizations reads of another method's body to make a caller's code. A rewrite that reads more takes
/// its reader from here and gives it an <see cref="ICalleeFactReader"/> (<see cref="CallerViewFingerprinterFactory"/>): an edit
/// that changes what the reader answers then compiles the callers again.
/// </summary>
internal sealed class CalleeReaders(
    IReturningMethodClassifier returning,
    IConstantStringMethodReader constantStrings,
    ILookupKindReader lookups,
    IResourceManagerTableReader resourceTables,
    ICompositeFormatCallResolver formats,
    IPureReferenceComparisonClassifier comparisons,
    IStaticConstructorStoreReader constructorStores,
    IEffectFreeTypeInitializerClassifier effectFreeInitializers,
    INamedParameterReader namedParameters,
    IAcceleratedVectorAnswerReader vectorAnswers)
{
    public IReturningMethodClassifier Returning { get; } = returning ?? throw new ArgumentNullException(nameof(returning));
    public IConstantStringMethodReader ConstantStrings { get; } = constantStrings ?? throw new ArgumentNullException(nameof(constantStrings));
    public ILookupKindReader Lookups { get; } = lookups ?? throw new ArgumentNullException(nameof(lookups));
    public IResourceManagerTableReader ResourceTables { get; } = resourceTables ?? throw new ArgumentNullException(nameof(resourceTables));
    public ICompositeFormatCallResolver Formats { get; } = formats ?? throw new ArgumentNullException(nameof(formats));
    public IPureReferenceComparisonClassifier Comparisons { get; } = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    public IStaticConstructorStoreReader ConstructorStores { get; } = constructorStores ?? throw new ArgumentNullException(nameof(constructorStores));
    public IEffectFreeTypeInitializerClassifier EffectFreeInitializers { get; } = effectFreeInitializers ?? throw new ArgumentNullException(nameof(effectFreeInitializers));
    public INamedParameterReader NamedParameters { get; } = namedParameters ?? throw new ArgumentNullException(nameof(namedParameters));
    public IAcceleratedVectorAnswerReader VectorAnswers { get; } = vectorAnswers ?? throw new ArgumentNullException(nameof(vectorAnswers));
}
