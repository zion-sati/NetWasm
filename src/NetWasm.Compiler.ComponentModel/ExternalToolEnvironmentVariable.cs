// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel;

/// <summary>A variable a tool's process gets in place of the build's own value for it.</summary>
public sealed record ExternalToolEnvironmentVariable(string Name, string Value);
