// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal interface IDefaultImplementationFinder
{
    // The most specific default implementation the type's interfaces give an interface method, or null.
    MethodInstanceModel? Find(CliTypeIdentity type, MethodInstanceModel declaration);
}
