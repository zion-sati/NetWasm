// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal interface IUnsafeAccessorArrayBinder
{
    // The binding of an accessor whose owner is an array type.
    UnsafeAccessorBinding Bind(UnsafeAccessorMemberKind kind, CliTypeIdentity array, MethodSignature<CliTypeIdentity> signature,
        MethodInstanceModel accessor);
}
