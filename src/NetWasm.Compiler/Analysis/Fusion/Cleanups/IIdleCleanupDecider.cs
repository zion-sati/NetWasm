// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface IIdleCleanupDecider
{
    // Whether the method, run on an object of the class whose field holds the number, only stores to the object's fields.
    bool IsIdle(MethodInstanceModel method, CliTypeIdentity type, FieldNumber state);
}
