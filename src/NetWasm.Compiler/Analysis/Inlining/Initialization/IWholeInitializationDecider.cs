// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Inlining.Initialization;

internal interface IWholeInitializationDecider
{
    // Whether the local's address, taken at `position`, initializes the local whole before anything reads it.
    bool InitializesWhole(CilMethodBody body, int position, int local);
}
