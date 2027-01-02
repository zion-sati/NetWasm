// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface ICallEndReader
{
    // Gives 1 once the call can end, the site's where it is dispatched; null for a call whose callee the analysis does not see.
    ValueSource? Read(MethodInstanceModel callee, string? site);
}
