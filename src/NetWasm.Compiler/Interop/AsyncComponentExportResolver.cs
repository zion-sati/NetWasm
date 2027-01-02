// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Interop;

// An asynchronous export is a [ComponentExport] start under its full canonical name and the callback that delivers its
// events. The start is bound as a synchronous export is, the application's own before a library's, and its callback comes
// from the assembly that declares it, so one library's start never runs with another's callback. A function without a start
// is left to wit-component, as the command adapter supplies `wasi:cli/run` itself.
internal sealed class AsyncComponentExportResolver(IWitManagedBindingSelector bindings) : IAsyncComponentExportResolver
{
    private readonly IWitManagedBindingSelector _bindings = bindings ?? throw new ArgumentNullException(nameof(bindings));

    public ImmutableArray<AsyncComponentExport> Resolve(MetadataCompilationSnapshot metadata, WitDocument document, WitWorld world)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(world);
        var names = world.Exports.SelectMany(item => StartNames(document, item)).ToArray();
        if (names.Length == 0) return [];
        var declared = metadata.Methods.Where(static method => method.WitExport is { IsComponentLift: true })
            .ToLookup(static method => method.WitExport!.FunctionName, StringComparer.Ordinal);
        return [.. names.SelectMany(name => Exports(metadata, declared, name)).OrderBy(static export => export.Name, StringComparer.Ordinal)];
    }

    private static IEnumerable<string> StartNames(WitDocument document, WitWorldItem item) => item.Function is { } function
        ? Asynchronous([function]).Select(static own => CanonicalAbiNames.AsyncExport(string.Empty, own.Name))
        : Asynchronous(document.Interfaces[item.InterfaceId!.Value].Functions).Select(member =>
            CanonicalAbiNames.AsyncExport(item.Name, member.Name));

    private static IEnumerable<WitFunction> Asynchronous(IEnumerable<WitFunction> functions) =>
        functions.Where(static function => function.Kind.Name.StartsWith("async", StringComparison.Ordinal));

    private IEnumerable<AsyncComponentExport> Exports(
        MetadataCompilationSnapshot metadata, ILookup<string, MethodDefinitionModel> declared, string name)
    {
        var starts = _bindings.Select(metadata, declared[name]);
        if (starts.IsEmpty) return [];
        if (starts.Length > 1)
        {
            throw new CompilerException(new CompilerDiagnostic(DiagnosticCode.ComponentContract,
                $"component export '{name}' has conflicting managed bindings in " +
                string.Join(", ", starts.Select(static start => start.Key.Assembly.Name)) +
                "; reference one of them, or implement the export in the application, whose own binding is used"));
        }
        var callback = $"[callback]{name}";
        return declared[callback].Where(method => method.Key.Assembly == starts[0].Key.Assembly)
            .Select(method => new AsyncComponentExport(callback, method.Key))
            .Prepend(new(name, starts[0].Key));
    }
}
