// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface IUnsharedObjectVerifier
{
    // Whether the local is the only way to the objects of exactly this type it holds: no load of it hands the object to
    // another local, another object or a method that may keep it.
    bool IsUnshared(CilMethodBody body, int local, CliTypeIdentity type);
}
