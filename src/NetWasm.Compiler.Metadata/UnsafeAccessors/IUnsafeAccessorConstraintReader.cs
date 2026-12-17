// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal interface IUnsafeAccessorConstraintReader
{
    UnsafeAccessorGenericConstraints Read(MethodDefinitionModel method);

    // The constraints of a type's own generic parameters, in the type's own variables.
    ImmutableArray<UnsafeAccessorGenericParameterConstraints> Read(TypeDefinitionModel type);
}
