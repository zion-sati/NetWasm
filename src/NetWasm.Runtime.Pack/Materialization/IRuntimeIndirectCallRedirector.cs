// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Collections.Immutable;

namespace NetWasm.Runtime.Pack.Materialization;

internal interface IRuntimeIndirectCallRedirector
{
    byte[] Redirect(ReadOnlyMemory<byte> module, ImmutableArray<string> trampolines);
}
