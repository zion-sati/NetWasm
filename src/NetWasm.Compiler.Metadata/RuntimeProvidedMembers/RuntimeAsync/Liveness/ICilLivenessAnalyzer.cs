// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Finds what is live after a body's instructions.
internal interface ICilLivenessAnalyzer
{
    // Records the live-out sets of the instructions at the offsets given (the awaits), or of every instruction for null.
    CilLiveness Analyze(CilMethodBody body, CilAddressUses addresses, IReadOnlyCollection<int>? recordedOffsets);
}
