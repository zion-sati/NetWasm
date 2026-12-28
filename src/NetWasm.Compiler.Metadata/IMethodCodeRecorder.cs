// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata;

/// <summary>Notes that the compile read a method's code, whoever asked.</summary>
internal interface IMethodCodeRecorder
{
    void Add(EntityKey method);
}
