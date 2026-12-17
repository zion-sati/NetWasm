// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal interface IUnsafeAccessorConstraintValidator
{
    bool Validate(UnsafeAccessorGenericConstraints accessor, UnsafeAccessorGenericConstraints target);

    // Whether a generic argument meets a parameter's constraints, whose types are already instantiated; an argument
    // that is one of the accessor's type parameters meets them through its own constraints.
    bool Validate(UnsafeAccessorGenericConstraints accessor, UnsafeAccessorGenericParameterConstraints required,
        CliTypeIdentity argument);
}
