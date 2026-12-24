// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class FoldedFieldReadFinderFactory : IFoldedFieldReadFinderFactory
{
    public IFoldedFieldReadFinder Create(IFieldRepository fields, ITypeRepository types, ITypeDefinitionResolver typeDefinitions)
    {
        var storages = new ConstantFieldStorageReader(typeDefinitions);
        return new FoldedFieldReadFinder(fields, types, storages, new FoldableStaticFieldClassifier(storages));
    }
}
