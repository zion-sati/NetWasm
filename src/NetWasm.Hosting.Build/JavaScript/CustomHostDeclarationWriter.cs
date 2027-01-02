// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// An app declares <c>readFile</c> only if it has files to read, and requires it only if it cannot run without one: time
/// zone data. Names in stack traces can be missing.
/// </summary>
internal sealed class CustomHostDeclarationWriter : ICustomHostDeclarationWriter
{
    private const string RequiredKind = "time-zones";

    private readonly IJavaScriptAppDeclarationWriter _app;

    public CustomHostDeclarationWriter(IJavaScriptAppDeclarationWriter app) =>
        _app = app ?? throw new ArgumentNullException(nameof(app));

    public string Write(IReadOnlyList<WorkerJavaScriptExport> exports, IReadOnlyList<PageHostFile> files, bool fileMounts)
    {
        ArgumentNullException.ThrowIfNull(exports);
        ArgumentNullException.ThrowIfNull(files);
        var split = files.Any(file => file.Kind == PageHostFile.LazyPiece);
        var startsFromFiles = files.Any(file => file.Kind != PageHostFile.LazyPiece);
        var timeZones = files.Any(file => file.Kind == RequiredKind);
        var source = new StringBuilder(_app.Write(exports));
        source.AppendLine("/** A published file of the app. `size` is in bytes; `sha256` is of those bytes, in hex. */");
        source.AppendLine("export interface NetWasmHostFile {");
        source.AppendLine("  readonly name: string;");
        source.AppendLine("  readonly kind: \"type-names\" | \"stack-trace-names\" | \"time-zones\" | \"lazy-piece\";");
        source.AppendLine("  readonly size: number;");
        source.AppendLine("  readonly sha256: string;");
        source.AppendLine("}");
        source.AppendLine("export interface NetWasmHostOptions extends NetWasmPageOpenOptions {");
        if (startsFromFiles)
        {
            source.AppendLine("  /** Returns the file's bytes. createHost() calls it once for each of `files` that is no lazy piece, before the app starts. */");
            source.Append("  readFile").Append(timeZones ? "" : "?")
                .AppendLine(": (file: NetWasmHostFile) => Uint8Array | ArrayBuffer | undefined | Promise<Uint8Array | ArrayBuffer | undefined>;");
        }
        if (split)
        {
            source.AppendLine("  /** Returns the compiled module of a lazy piece. The app calls it when it first needs the piece, and again after a failure. */");
            source.AppendLine("  loadPiece: (piece: NetWasmHostFile) => WebAssembly.Module | Promise<WebAssembly.Module>;");
        }
        source.AppendLine("}");
        source.AppendLine("/** Every file the app may ask for. */");
        source.AppendLine("export declare const files: readonly NetWasmHostFile[];");
        source.AppendLine("/** Starts the app from its compiled module. It fetches nothing and checks no digests. */");
        source.Append("export declare function createHost(module: WebAssembly.Module, options").Append(timeZones || split ? "" : "?")
            .AppendLine(": NetWasmHostOptions): Promise<NetWasmPageModule>;");
        if (fileMounts) source.AppendLine(PageFileMountDeclarations.Text);
        return source.ToString();
    }
}
