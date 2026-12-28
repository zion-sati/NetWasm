// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface ITypeCaseFinder
{
    // The cases for types that the code of these methods has. The sites are all of their virtual calls.
    IEnumerable<TypeCase> Find(IReadOnlyList<ManagedMethodBody> methods, IReadOnlyDictionary<string, DispatchCallSiteModel> sites, IRuntimeIntrinsicRegistry intrinsics);
}
