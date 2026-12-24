// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.StateMachines;

internal interface ITemporaryLocalFinder
{
    // Whether each local's every use is a store with its address taken right after, so dropping one such pair loses
    // nothing a later use reads.
    bool[] Find(CilMethodBody body);
}
