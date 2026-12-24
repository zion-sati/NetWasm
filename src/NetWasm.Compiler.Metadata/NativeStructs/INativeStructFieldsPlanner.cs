// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.NativeStructs;

// Lays out a type's fields; null when one of them has no native form.
internal interface INativeStructFieldsPlanner
{
    NativeStructLayout? Plan(CliTypeIdentity type, TypeDefinitionModel definition, ImmutableArray<FieldDefinitionModel> fields,
        NativeStructPass pass, INativeStructTypePlanner types);
}
