// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Inlining.Requests;

internal interface IInliningRequestReader
{
    // What the resolver weighs for the instruction, or null when it is not a call inlining may replace.
    ManagedInliningRequest? Read(int index);
}
