// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal interface IKnownReceiverReader
{
    // The value type that the call at this index is on, where the instructions themselves say so for every way that leads to it.
    CliTypeIdentity? Read(ImmutableArray<CilInstruction> instructions, int call);
}
