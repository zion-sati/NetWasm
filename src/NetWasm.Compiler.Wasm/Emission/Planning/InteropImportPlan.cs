// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed record InteropImportPlan(
    ImmutableArray<WasmFunctionImport> Imports,
    OptionalFunctionIndex StringLength,
    OptionalFunctionIndex CopyStringUtf16,
    OptionalFunctionIndex ReleaseHandle,
    OptionalFunctionIndex ReleaseSubscription,
    bool UseJavaScriptExportBoundary = false)
{
    // The Wasm functions of CoreLib's conversions (JavaScriptConversion), by name,
    // for the values reachable boundaries convert. A date's take or leave Unix
    // milliseconds with the struct at an address, as any value-type argument or
    // result is.
    public ImmutableDictionary<string, int> Conversions { get; init; } =
        ImmutableDictionary<string, int>.Empty;

    // The program builds a JSException holding a JavaScript error, so its exports offer it back to JavaScript.
    public bool RequiresExportFailure { get; init; }

    /// <summary>The function an export's catch gives its exception to: present exactly where the program builds
    /// JSExceptions holding JavaScript errors.</summary>
    public int? ExportFailure =>
        Conversions.TryGetValue(JavaScriptConversion.ExportFailure, out var function)
            ? function
            : RequiresExportFailure
                ? throw new InvalidOperationException(
                    "the program builds JSExceptions holding JavaScript errors, but no export failure offer was reached")
                : null;

    /// <summary>The function that takes a managed value of the type to JavaScript.</summary>
    public int FromManaged(CliTypeIdentity type) => Require(JavaScriptConversion.FromManaged(type), type);

    /// <summary>The function that brings a JavaScript value into managed code as the type.</summary>
    public int ToManaged(CliTypeIdentity type) => Require(JavaScriptConversion.ToManaged(type), type);

    private int Require(string? name, CliTypeIdentity type) =>
        name is not null && Conversions.TryGetValue(name, out var function)
            ? function
            : throw new InvalidOperationException(
                $"no reachable JavaScript boundary converts '{type.CanonicalName}' that way");
}
