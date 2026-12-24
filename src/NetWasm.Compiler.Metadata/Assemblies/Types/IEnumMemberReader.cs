// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Types;

// Reads an enum's members from its fields, in declaration order, their values cut to the underlying type.
internal interface IEnumMemberReader
{
    ImmutableArray<EnumMemberModel> Read(ImmutableArray<FieldDefinitionModel> fields, CliTypeIdentity underlyingType);
}
