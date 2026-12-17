// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal interface IUnsafeAccessorGenericArgumentValidator
{
    // Whether the arguments, one for each of the definition's generic parameters, meet those parameters'
    // constraints, as MakeGenericType requires; the accessor's own type parameters meet them through theirs.
    bool Admits(TypeDefinitionModel definition, ImmutableArray<CliTypeIdentity> arguments,
        UnsafeAccessorTypeNameScope scope);
}
