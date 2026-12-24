// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class FoldableStaticFieldClassifier(IConstantFieldStorageReader storages) : IFoldableStaticFieldClassifier
{
    private readonly IConstantFieldStorageReader _storages = storages ?? throw new ArgumentNullException(nameof(storages));

    public bool Classify(FieldDefinitionModel field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.IsStatic && !field.IsLiteral && field.InitialData.IsDefaultOrEmpty &&
            _storages.Read(field.SignatureType) is not null;
    }
}
