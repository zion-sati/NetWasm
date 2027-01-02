// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Core.ManagedExecutables;

namespace NetWasm.Compiler.Cli;

// nwc's default command: compiles one managed assembly to a core WebAssembly
// module and writes the sidecars the options name.
internal sealed class CompileCliCommand(
    ICompileRequestReader requests,
    INwcCompilerSessionFactory sessions,
    ICompilerArtifactWriter artifacts,
    IRestartReporter restarts) : ICompilerCliCommand
{
    private readonly ICompileRequestReader _requests = requests ?? throw new ArgumentNullException(nameof(requests));
    private readonly INwcCompilerSessionFactory _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
    private readonly ICompilerArtifactWriter _artifacts = artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    private readonly IRestartReporter _restarts = restarts ?? throw new ArgumentNullException(nameof(restarts));

    public string Name => string.Empty;

    public FrozenSet<string> Options => CompileCliOptions.Names;

    public int Run(NwcArguments arguments)
    {
        var request = _requests.Read(arguments);
        var files = request.Files;
        using var session = _sessions.Create(request.Options.WasmTools);
        var compilation = session.Compile(request.Compile);
        // The recorded entry ABI describes the export the compiler produced, which hosts follow.
        compilation = compilation with
        {
            EntryPoint = request.EntryPoint?.Abi is { CompletionShape: ManagedExecutableCompletionShape.Asynchronous } abi &&
                compilation.SynchronousEntry
                ? abi with { CompletionShape = ManagedExecutableCompletionShape.Synchronous }
                : request.EntryPoint?.Abi,
        };
        _artifacts.Write(new CompilerArtifactWriteRequest(
            compilation,
            files.Module,
            files.CallbackObject)
        {
            RuntimeLayoutPath = files.RuntimeLayout,
            InteropManifestPath = files.InteropManifest,
            CompilerMetadataPath = files.CompilerMetadata,
            TypeSymbolsPath = files.TypeSymbols,
            MethodSymbolsPath = files.MethodSymbols,
            NameDigestsPath = files.NameDigests,
            SymbolsInPlace = files.SymbolsInPlace,
        });
        _restarts.Report(compilation);
        return 0;
    }
}
