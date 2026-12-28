// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.ModuleEmission;

internal interface IPlannedTypeLister
{
    // The types by name, each written alike in every compile of the same program.
    ImmutableArray<CliTypeIdentity> List(IEnumerable<CliTypeIdentity> types, ITypeDefinitionResolver definitions);
}
