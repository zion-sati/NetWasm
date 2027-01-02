// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>The function an edit added that serves the virtual calls of a method, by the method's name.</summary>
internal sealed record AppendedDispatch(string Declaration, int Index);
