// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.CalleeFacts;

internal static class CallerViewFingerprinterFactory
{
    // Only a compile of the development mode takes edits, so another has nothing to tell its next one.
    internal static CallerViewFingerprinter Create(CalleeReaders readers, ITypeRepository types, IFieldRepository fields, ManagedOptimizationMode mode)
    {
        ArgumentNullException.ThrowIfNull(readers);
        return mode != ManagedOptimizationMode.Development
            ? new([])
            : new(
            [
                new NonReturningFactReader(readers.Returning),
                new ConstantStringFactReader(readers.ConstantStrings),
                new LookupFactReader(readers.Lookups),
                new ResourceTableFactReader(readers.ResourceTables),
                new CompositeFormatFactReader(readers.Formats),
                new ReferenceComparisonFactReader(readers.Comparisons),
                new ConstructorStoreFactReader(readers.ConstructorStores, types, fields),
                new EffectFreeInitializerFactReader(readers.EffectFreeInitializers),
                new NamedParameterFactReader(readers.NamedParameters),
                new AcceleratedVectorFactReader(readers.VectorAnswers),
            ]);
    }
}
