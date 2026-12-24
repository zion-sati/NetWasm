// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal interface IGenericInstanceConstructorResolver
{
    // The public parameterless constructor of the closed type, where the first type is a class definition of as many
    // generic parameters as the others and its arguments meet its constraints; null otherwise.
    MethodInstanceModel? Resolve(ImmutableArray<CliTypeIdentity> types);
}
