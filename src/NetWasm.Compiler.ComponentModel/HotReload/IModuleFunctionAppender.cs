// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IModuleFunctionAppender
{
    /// <summary>
    /// The module with the functions after its own, in order, and the types it lacked after its own; every other byte of
    /// every other section as it was.
    /// </summary>
    byte[] Append(byte[] application, ImmutableArray<AppendedModuleFunction> functions);
}
