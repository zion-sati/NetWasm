// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// Resolves the parameterless constructor of a platform type the program can use.
internal interface IPlatformConstructorResolver
{
    // wasi: the program's world provides WASI, so its timers run on the Component Model's loop.
    MethodInstanceModel Resolve(CliTypeIdentity platform, bool wasi);
}
