// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A registry that knows no runtime intrinsic, for passes built with one they never consult.
internal sealed class NoRuntimeIntrinsics : IRuntimeIntrinsicRegistry
{
    public static NoRuntimeIntrinsics Instance { get; } = new();

    public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
    {
        intrinsic = default;
        return false;
    }
}
