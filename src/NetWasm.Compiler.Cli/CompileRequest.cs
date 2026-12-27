// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Cli;

/// <summary>A compile nwc was asked for: its options as they were given, its files, the entry point its assembly names, and the compiler's options.</summary>
internal sealed record CompileRequest(CompileCliOptions Options, CompileFiles Files, ManagedEntryPoint? EntryPoint, CompilerOptions Compile);
