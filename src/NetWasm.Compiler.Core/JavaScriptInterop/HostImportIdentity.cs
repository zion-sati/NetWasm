// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Core.JavaScriptInterop;

/// <summary>An import of the module by its two names.</summary>
public sealed record HostImportIdentity(string Module, string Name);
