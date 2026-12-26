// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Interop;

/// <summary>
/// The modules a program names to JSHost.ImportAsync, and the methods whose calls name them: ImportAsync and the wrappers
/// that pass a parameter on to it. The modules change only with a method that calls one of these.
/// </summary>
internal sealed record JSHostModuleImports(ImmutableArray<HostInteropModuleImport> Imports, ImmutableArray<string> NamedByCallsOf)
{
    public static JSHostModuleImports None { get; } = new([], []);
}
