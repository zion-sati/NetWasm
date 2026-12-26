// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Pipeline;

internal sealed class RandomCompileIdSource : ICompileIdSource
{
    public Guid Next() => Guid.NewGuid();
}
