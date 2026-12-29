// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.FastEdits.Compilation;

namespace NetWasm.FastEdits.Rewriting;

/// <param name="Assembly">What nwc gets.</param>
/// <param name="Last">The newest assembly that Avalonia's own task made, and from which the next edit can be made without it.</param>
internal sealed record MadeProgram(EmittedAssembly Assembly, RewrittenAssembly Last);
