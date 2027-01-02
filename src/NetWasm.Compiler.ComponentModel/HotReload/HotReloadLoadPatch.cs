// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.HotReload;

/// <summary>
/// The module that makes a program starting from an earlier build's module, the base, this build's program. It is applied before any
/// of the program's code runs.
/// </summary>
public sealed record HotReloadLoadPatch(string Base, byte[] Module);
