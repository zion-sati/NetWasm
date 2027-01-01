// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The method of CoreLib's SharedObjectDispatch that makes a virtual call of the declaration for its callers; null for a declaration that has none.
internal interface ISharedDispatchBodyNamer
{
    string? Name(MethodInstanceModel declaration);
}
