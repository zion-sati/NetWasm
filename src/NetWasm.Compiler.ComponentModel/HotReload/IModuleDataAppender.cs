// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IModuleDataAppender
{
    /// <summary>The module with the segments after its own, every other byte of every other section as it was.</summary>
    byte[] Append(byte[] application, ImmutableArray<DataSegment> segments);
}
