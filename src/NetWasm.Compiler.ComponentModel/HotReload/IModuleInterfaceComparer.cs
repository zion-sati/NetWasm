// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ComponentModel.HotReload;

public interface IModuleInterfaceComparer
{
    /// <summary>
    /// What a host, the runtime or a patch sees of the compiled module that the running one does not have, with each compiled
    /// function's index in the running one; null where they agree.
    /// </summary>
    string? Difference(byte[] running, byte[] compiled, ImmutableDictionary<int, int> functions);
}
