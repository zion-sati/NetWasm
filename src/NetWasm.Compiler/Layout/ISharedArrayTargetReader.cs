// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Layout;

/// <summary>Reads what a shared array needs to convert to a type: null for a type that no shared array converts to by its element.</summary>
internal interface ISharedArrayTargetReader
{
    SharedArrayTarget? Read(CliTypeIdentity type);
}
