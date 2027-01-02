// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.InterfaceMembers;

internal interface IExplicitImplementationFinder
{
    // The body the type itself names (a MethodImpl) for the interface method, on the interface exactly or on one variance
    // converts to it, or null.
    MethodInstanceModel? Find(CliTypeIdentity type, MethodInstanceModel declaration, bool variant);
}
