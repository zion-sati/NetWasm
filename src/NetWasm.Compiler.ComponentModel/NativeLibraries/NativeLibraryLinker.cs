// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;

namespace NetWasm.Compiler.ComponentModel.NativeLibraries;

public sealed class NativeLibraryLinker(
    INativeLibraryLinkArgumentBuilder arguments,
    IExportedFunctionNameReader exports,
    IComponentPackageWorkspaceFactory workspaces,
    IByteFileWriter writer,
    IByteFileReader reader,
    IExternalToolRunner tools,
    INativeLibraryLinkFailureExplainer failures,
    IWasmCoreModuleMerger merger) : INativeLibraryLinker
{
    // The module wasm-ld takes every undefined function from.
    private const string UndefinedModule = "env";

    private readonly INativeLibraryLinkArgumentBuilder _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IExportedFunctionNameReader _exports = exports ?? throw new ArgumentNullException(nameof(exports));
    private readonly IComponentPackageWorkspaceFactory _workspaces =
        workspaces ?? throw new ArgumentNullException(nameof(workspaces));
    private readonly IByteFileWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    private readonly IByteFileReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IExternalToolRunner _tools = tools ?? throw new ArgumentNullException(nameof(tools));
    private readonly INativeLibraryLinkFailureExplainer _failures = failures ?? throw new ArgumentNullException(nameof(failures));
    private readonly IWasmCoreModuleMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));

    public byte[] Link(byte[] program, NativeLibraryLinkRequest request)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(request);
        var provided = _exports.Read(program);
        var application = new WasmMergeInput(RuntimeAbi.ApplicationModule, program)
        {
            Redirection = request.OwnFunctions.IsEmpty
                ? null
                : new(RuntimeAbi.RuntimeModule, request.OwnFunctions, RuntimeAbi.ApplicationModule),
        };
        if (request.Archives.IsEmpty) return _merger.Merge([application]);
        var libraries = new WasmMergeInput(RuntimeAbi.RuntimeModule, LinkLibraries(request, provided))
        {
            HasInternalExports = true,
            StartExport = NativeLibraryExports.Constructors,
            Redirection = new(UndefinedModule, provided, RuntimeAbi.ApplicationModule),
        };
        return _merger.Merge([libraries, application]);
    }

    private byte[] LinkLibraries(NativeLibraryLinkRequest request, ImmutableHashSet<string> provided)
    {
        using var workspace = _workspaces.Create(Path.Combine(request.WorkingDirectory, "libraries.wasm"));
        var allowed = Path.Combine(workspace.TemporaryDirectory, "program-functions.txt");
        var linked = Path.Combine(workspace.TemporaryDirectory, "libraries.wasm");
        _writer.Write(allowed, Encoding.UTF8.GetBytes(string.Join('\n', provided.Order(StringComparer.Ordinal))));
        var result = _tools.Run("wasm-ld", _arguments.Build(request, allowed, linked));
        return result.ExitCode == 0 ? _reader.Read(linked) : throw _failures.Explain(result);
    }
}
