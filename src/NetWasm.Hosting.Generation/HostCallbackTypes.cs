// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>The interop types that carry delegates.</summary>
internal static class HostCallbackTypes
{
    public const string Argument = "callback";
    public const string Subscription = "subscription";
    public const string Promise = "promise";

    /// <summary>The parameters of an import that are delegates.</summary>
    public static ImmutableArray<int> Parameters(HostInteropImport import) =>
        [.. Enumerable.Range(0, import.Parameters.Length).Where(index => import.Parameters[index] == Argument)];
}
