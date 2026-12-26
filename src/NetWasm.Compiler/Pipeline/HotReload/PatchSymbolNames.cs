// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// The names a patch gives stack-trace symbols: a call of the runtime's function that names one for each, and the texts'
/// data. The runtime copies them, so they lie in the room for edits only until the patch has started, and the module an edit
/// leaves, whose sidecar names its symbols, has none of them.
/// </summary>
internal sealed record PatchSymbolNames(ImmutableArray<PatchStartCall> Calls, ImmutableArray<DataSegment> Texts);
