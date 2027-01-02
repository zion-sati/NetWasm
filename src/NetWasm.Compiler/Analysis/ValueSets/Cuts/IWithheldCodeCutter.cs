// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Cuts;

// The body with a stop in place of the code that starts at each arm's offset, and of the code after each instruction that never
// ends.
internal interface IWithheldCodeCutter
{
    CilMethodBody Cut(CilMethodBody body, ImmutableArray<int> arms, ImmutableArray<ValueEnding> rests);
}
