// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Core;

public interface ILargeStackThreadStarter
{
    /// <summary>Starts a thread for compiler work; throws when the system has no room for another.</summary>
    void Start(Action work);
}
