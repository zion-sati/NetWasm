// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ComponentModel;

/// <summary>
/// A command compiles against the platform's world, so of its component's world it exports only the asynchronous functions
/// its own assembly implements. wasm-tools names the first function it misses but not why, and the exports of a library
/// that a component would bind are the usual reason.
/// </summary>
public sealed class CommandExportValidator(IByteFileReader files, IWasmFunctionExportFinder exports) : ICommandExportValidator
{
    // The interfaces the command's adapter exports over Main.
    private static readonly ImmutableArray<string> AdapterInterfaces = ["wasi:cli/run", "netwasm:diagnostics/command"];

    private readonly IByteFileReader _files = files ?? throw new ArgumentNullException(nameof(files));
    private readonly IWasmFunctionExportFinder _exports = exports ?? throw new ArgumentNullException(nameof(exports));

    public void Validate(ComponentBuildRequest request, WitDocument document, WitWorld world)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(world);
        if (request.ManagedExecutableEntryPoint is null) return;
        var declared = world.Exports.Where(static item => !AdapterInterfaces.Contains(item.Name.Split('@')[0]))
            .SelectMany(item => Functions(document, item)).ToArray();
        if (declared.Length == 0) return;
        var module = _files.Read(request.CoreModulePath);
        var target = request.Target.Width == "wasm64" ? WasmTarget.Wasm64 : WasmTarget.Wasm32;
        var missing = declared.FirstOrDefault(function => !_exports.Finds(module, CoreName(function, target)));
        if (missing is not null)
        {
            throw ComponentException.Invalid(
                $"world '{world.Name}' exports '{missing.DisplayName}', which this program does not. A program with Main exports " +
                "only the asynchronous functions its own project implements: set OutputType to Component to export a world " +
                "that the project or its libraries implement, or remove the export from the world");
        }
    }

    private static IEnumerable<DeclaredFunction> Functions(WitDocument document, WitWorldItem item) => item.Function is { } function
        ? [new(string.Empty, function)]
        : document.Interfaces[item.InterfaceId!.Value].Functions.Select(member => new DeclaredFunction(item.Name, member));

    private static string CoreName(DeclaredFunction declared, WasmTarget target) =>
        declared.Function.Kind.Name.StartsWith("async", StringComparison.Ordinal)
            ? CanonicalAbiNames.AsyncExport(declared.Interface, declared.Function.Name)
            : CanonicalAbiNames.Export(declared.Interface, declared.Function.Name, target);

    private sealed record DeclaredFunction(string Interface, WitFunction Function)
    {
        public string DisplayName => Interface.Length == 0 ? Function.Name : $"{Interface}#{Function.Name}";
    }
}
