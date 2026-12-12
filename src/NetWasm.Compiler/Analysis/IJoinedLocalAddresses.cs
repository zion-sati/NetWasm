// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

internal interface IJoinedLocalAddresses
{
    // The ldloca or ldarga that pushed the address in `slot`, counted from the bottom of the consumer's entry stack,
    // before a join every path into the consumer passes, when the consumer is the only instruction that takes it.
    int? Producer(int consumer, int slot);
}
