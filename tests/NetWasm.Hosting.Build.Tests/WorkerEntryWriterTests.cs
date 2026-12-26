// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class WorkerEntryWriterTests
{
    private static readonly ImmutableArray<PageHostFile> Files = [new("App.wasm", "program", "aa", 1)];

    // The client of a worker whose program uses files declares its mounts (#142).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyAWorkerThatUsesFilesDeclaresMounts(bool files)
    {
        using var directory = TemporaryDirectory.Create();
        var declarations = Path.Combine(directory.Path, "client.d.mts");
        new WorkerEntryWriter().WriteClient(new(directory.Path, "app.worker.mjs", Path.Combine(directory.Path, "client.mjs"),
            declarations, [new("add", ["i32", "i32"], "i32", null)], Files)
        { FileMounts = files });
        var text = File.ReadAllText(declarations);
        Assert.Equal(files, text.Contains("export declare function unmount(guestPath: string): Promise<void>;", StringComparison.Ordinal));
        Assert.Equal(files, text.Contains("source: FileSystemFileHandle, options: { readonly inPlace?: boolean }", StringComparison.Ordinal));
    }

    [Fact]
    public void WritesAHostWithTheAppsModules()
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "worker.mjs");

        new WorkerEntryWriter().WriteHost(new(directory.Path, output, [new("app:clock", Path.Combine(directory.Path, "clock.mjs"))],
            ["app"], [new("MODE", "test")], Path.Combine(directory.Path, "program.mjs")));

        Assert.Contains("\"app:clock\": consumer0", File.ReadAllText(output), StringComparison.Ordinal);
    }

    [Fact]
    public void WritesANamedClientAndTypeScriptDeclarations()
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "calculator.worker-client.mjs");
        var declarations = Path.Combine(directory.Path, "calculator.worker-client.d.mts");
        new WorkerEntryWriter().WriteClient(new(
            directory.Path,
            "calculator.worker.mjs",
            output,
            declarations,
            [
                new("add", ["i32", "i32"], "i32", null),
                new("read", [], "i64", "task"),
                new("echo", ["string", "char"], "string", null) { ParameterNames = ["session", "title"] },
                new("greet", ["string", "string", "f64[]"], "string", null)
                {
                    ParameterNames = ["name", "title", "values"],
                    NonNullableParameters = [true, false, true],
                    NonNullableResult = true,
                },
                new("echo_bytes", ["bytes"], "bytes", null),
            ],
            Files));

        Assert.Contains("new URL(\"./calculator.worker.mjs\", import.meta.url)", File.ReadAllText(output), StringComparison.Ordinal);
        var declaration = File.ReadAllText(declarations);
        Assert.Contains("\"echo\"(argument0: string | null, title: string, options?: NetWasmWorkerCallOptions)",
            declaration, StringComparison.Ordinal);
        // Non-nullable C# references drop | null.
        Assert.Contains(
            "\"greet\"(name: string, title: string | null, values: Float64Array, options?: NetWasmWorkerCallOptions): Promise<string>;",
            declaration, StringComparison.Ordinal);
        Assert.Contains("export interface NetWasmWorkerCallOptions", declaration,
            StringComparison.Ordinal);
        Assert.Contains("signal?: AbortSignal", declaration, StringComparison.Ordinal);
        // A deadline is an AbortSignal.timeout(); there is no separate option.
        Assert.DoesNotContain("timeoutMilliseconds", declaration, StringComparison.Ordinal);
        Assert.Contains("environment?: Record<string, string>; stdout?: (line: string) => void;", declaration,
            StringComparison.Ordinal);
        Assert.Contains(
            "\"add\"(argument0: number, argument1: number, options?: NetWasmWorkerCallOptions): Promise<number>",
            declaration, StringComparison.Ordinal);
        Assert.Contains(
            "\"read\"(options?: NetWasmWorkerCallOptions): Promise<bigint>",
            declaration, StringComparison.Ordinal);
        Assert.Contains(
            "\"echo\"(argument0: string | null, title: string, options?: NetWasmWorkerCallOptions): Promise<string | null>",
            declaration,
            StringComparison.Ordinal);
        Assert.Contains(
            "\"echo_bytes\"(argument0: Uint8Array | null, options?: NetWasmWorkerCallOptions): Promise<Uint8Array | null>",
            declaration,
            StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsReservedAndUncloneablePublicContracts()
    {
        using var directory = TemporaryDirectory.Create();
        var valid = new WorkerClientEntryRequest(
            directory.Path,
            "app.worker.mjs",
            Path.Combine(directory.Path, "client.mjs"),
            Path.Combine(directory.Path, "client.d.mts"),
            [new("add", ["i32", "i32"], "i32", null)], Files);

        Assert.Throws<InvalidTaskInputException>(() => new WorkerEntryWriter().WriteClient(
            valid with { Exports = [new("then", [], "void", null)] }));
        Assert.Throws<JavaScriptExportRealmException>(() => new WorkerEntryWriter().WriteClient(
            valid with { Exports = [new("read", [], "object", null)] }));
    }
}
