// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal interface IUnsafeAccessorTypeNameResolver
{
    // The type an UnsafeAccessorTypeAttribute names for an accessor in the given scope, or the exception the CLR
    // throws at the call when the name is invalid or the program has no such type.
    UnsafeAccessorNamedType Resolve(string typeName, UnsafeAccessorTypeNameScope scope);
}
