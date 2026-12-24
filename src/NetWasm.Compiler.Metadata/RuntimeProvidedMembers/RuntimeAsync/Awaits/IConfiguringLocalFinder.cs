// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;

// Finds, per local, whether only ConfigureAwait patterns use it.
internal interface IConfiguringLocalFinder
{
    bool[] Find(CilMethodBody body);
}
