// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal sealed class StructComparisonCallReaderFactory(IStructComparisonResolverFactory comparisons, INullableTypeResolver nullables, ITypeFinderFactory finders) :
    IStructComparisonCallReaderFactory
{
    private readonly IStructComparisonResolverFactory _comparisons = comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly INullableTypeResolver _nullables = nullables ?? throw new ArgumentNullException(nameof(nullables));
    private readonly ITypeFinderFactory _finders = finders ?? throw new ArgumentNullException(nameof(finders));

    public IStructComparisonCallReader Create(MetadataCompilationSnapshot program, ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        return new StructComparisonCallReader(_comparisons.Create(metadata.Intrinsics), new ComparedFieldMethodReader(
            new StructComparisonPlanner(metadata.TypeDefinitions, metadata.Fields, metadata.Methods, _nullables),
            new StructFieldMethodResolver(metadata.TypeDefinitions, metadata.Methods, _nullables)),
            new IntrinsicHelperResolver(_finders.Create(program), metadata.Methods));
    }
}
