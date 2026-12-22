// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal interface IUnsafeAccessorMemberBinder
{
    // The call or field access the found member stands for, on the owner closed over the accessor's arguments.
    UnsafeAccessorBinding Bind(UnsafeAccessorMemberMatch match, UnsafeAccessorMemberKind kind, CliTypeIdentity owner,
        MethodInstanceModel accessor);
}
