// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Counters;

internal interface ICountedStateDetector
{
    // Whether a local of the body may be a state that counts on and is read less the number its count starts at.
    bool Detect(CilMethodBody body);
}
