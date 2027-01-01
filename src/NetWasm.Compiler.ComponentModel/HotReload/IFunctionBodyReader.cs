// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IFunctionBodyReader
{
    // The bodies of the functions a module defines, in their order.
    ImmutableArray<ReadOnlyMemory<byte>> Read(byte[] application);
}
