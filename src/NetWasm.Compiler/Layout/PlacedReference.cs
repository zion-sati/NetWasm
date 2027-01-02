// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

// An object reference in a layout: an instance field of the type that holds it, as that type declares it, or what such a
// ref field points to.
internal sealed record PlacedReference(FieldDefinitionModel Definition, CliTypeIdentity DeclaringType, CliTypeIdentity Type)
{
    // The field is the ref, not the reference it points to.
    public bool IsPointedTo => Definition.SignatureType.Unmodified().Shape == CliTypeShape.ManagedByReference;
}
