// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// As Metadata.IReadonlyTypeFieldValueResolver: only the constructors of its class write one.
internal sealed class HeldTypeFieldClassifier : IHeldTypeFieldClassifier
{
    public bool Classify(FieldDefinitionModel field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field is { IsPrivate: true, IsInitOnly: true, IsStatic: false, SignatureType.FullName: "System.Type" };
    }
}
