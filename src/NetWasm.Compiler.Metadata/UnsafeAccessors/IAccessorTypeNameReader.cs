// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors;

internal interface IAccessorTypeNameReader
{
    // The types that an accessor's [UnsafeAccessorType] attributes name, found or not.
    IEnumerable<AskedMember> Read(UnsafeAccessorDeclaration accessor);
}
