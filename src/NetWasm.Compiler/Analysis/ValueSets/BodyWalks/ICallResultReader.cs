// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

internal interface ICallResultReader
{
    // What a call gives: of the callee, or of the site's targets where it is dispatched.
    ValueSource Read(MethodInstanceModel callee, string? site);
}
