// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Outlines;

/// <summary>What one method does.</summary>
/// <param name="Body">Its locals, instructions and handlers, with all they name. Empty for one without a body.</param>
/// <param name="Lines">Where its instructions are in the sources. Empty for one that has no lines.</param>
internal sealed record MethodOutline(string Body, string Lines);
