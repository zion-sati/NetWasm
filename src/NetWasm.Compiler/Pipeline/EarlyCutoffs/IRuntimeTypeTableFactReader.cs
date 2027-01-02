// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

internal interface IRuntimeTypeTableFactReader
{
    // From the items of the methods the program was compiled from.
    RuntimeTypeTableFacts Read(IReadOnlySet<InputFingerprint> items);
}
