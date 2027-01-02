// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

internal interface IClassConstructorStarter
{
    // The type's code or static fields are used, so its class constructor may run.
    void Start(CliTypeIdentity type);
}
