// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;

internal interface IExactReceiverTypeReader
{
    // The exact class of the receiver the instruction at `receiver` pushes (for a constrained call, loads the address
    // of), or an SZ array's declared type, which fixes its interface methods; null where not known.
    CliTypeIdentity? Read(CilMethodBody body, int receiver, bool constrained, ReceiverFacts facts);
}
