// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Rewriting;

internal interface IRewrittenAssemblyReader
{
    RewrittenAssembly Read(EmittedAssembly source, EmittedAssembly result);
}
