// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.PlatformServices;

// Resolves the platform the program declares, or null where it declares none.
internal interface IPlatformServiceBindingResolver
{
    // wasi: the program's world provides WASI, so its timers run on the Component Model's loop.
    DeclaredPlatform? Resolve(MetadataCompilationSnapshot metadata, bool wasi);
}
