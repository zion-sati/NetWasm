// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal interface IUnsafeAccessorOwnerReader
{
    // Reads the owning type off the accessor's signature; arity is the number of type arguments of its declaring type.
    UnsafeAccessorOwner Read(UnsafeAccessorMemberKind kind, UnsafeAccessorDeclaration declaration,
        MethodSignature<CliTypeIdentity> signature, int arity);
}
