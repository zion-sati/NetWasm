// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal interface IRepeatableCleanupDecider
{
    // Whether the method, run on an object of the class right after it ran on it, does nothing but store to the object's own
    // fields, however the first run ended.
    bool IsRepeatable(MethodInstanceModel method, CliTypeIdentity type);
}
