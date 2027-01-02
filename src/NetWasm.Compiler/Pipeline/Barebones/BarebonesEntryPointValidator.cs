// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline.Barebones;

// A barebones program has no Main, which a runtime would call: its module exports each method .NET would export from a native
// library.
internal sealed class BarebonesEntryPointValidator : IBarebonesEntryPointValidator
{
    private const string EntryPoints =
        "its module exports each static method marked [UnmanagedCallersOnly(EntryPoint = \"name\")], under that name";

    public void Validate(MetadataCompilationSnapshot metadata, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(options);
        if (options.EntryPointKind != CompilerEntryPointKind.Library || !options.Exports.IsEmpty)
            throw Error($"a barebones program is a library, with no Main and no named exports: {EntryPoints}");
        if (options.WitPath is not null)
            throw Error("a barebones program is a plain WebAssembly module, not a component, so it takes no WIT world");
        // As in .NET, a library's JSExport is the program's export too. Its WIT exports are unused in a program without a world.
        var hosted = metadata.Methods.FirstOrDefault(static method => method.JSExport is not null) ??
            metadata.EntryAssemblyMethods.FirstOrDefault(static method => method.WitExport is not null);
        if (hosted is not null)
            throw Error($"{hosted.Name} in {hosted.Key.Assembly.Name} is exported to a NetWasm host, which a barebones program has none of: {EntryPoints}");
        if (!metadata.Methods.Any(static method => method.NativeCallback?.EntryPoint is not null))
            throw Error($"a barebones program needs an entry point: {EntryPoints}");
    }

    private static CompilerException Error(string message) => new(new CompilerDiagnostic(DiagnosticCode.BarebonesConstruct, message));
}
