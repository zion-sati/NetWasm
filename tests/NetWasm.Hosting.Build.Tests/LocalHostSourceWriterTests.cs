// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class LocalHostSourceWriterTests
{
    [Fact]
    public void TheLauncherRunsTheProgramItWasGeneratedFor()
    {
        var source = new LocalHostSourceWriter().Write(Request("App.local-program.mjs"));
        Assert.Equal($$"""
            #!/usr/bin/env node
            import { createLocalGeneratedNetWasmExecution } from {{Url("hosting/local-generated-execution-root.mjs")}};
            import { program } from {{Url("App.local-program.mjs")}};

            import { fileURLToPath } from "node:url";
            import { runLocalNetWasmLauncher } from {{Url("hosting/local-launcher-bootstrap.mjs")}};
            await runLocalNetWasmLauncher(createLocalGeneratedNetWasmExecution(program), fileURLToPath(import.meta.url));

            """.ReplaceLineEndings("\n"), source.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void TheLauncherImportsTheProjectsModulesAsItRuns()
    {
        var source = new LocalHostSourceWriter().Write(
            Request("App.local-program.mjs") with { Modules = [new("b", "/modules/b.mjs"), new("a", "/modules/a.mjs")] });
        Assert.Contains($$"""
            await runLocalNetWasmLauncher(createLocalModulesNetWasmExecution(program, {
              "a": () => import({{Url("/modules/a.mjs")}}),
              "b": () => import({{Url("/modules/b.mjs")}}),
            }), fileURLToPath(import.meta.url));

            """.ReplaceLineEndings("\n"), source.ReplaceLineEndings("\n"));
        Assert.Contains($"{{ createLocalModulesNetWasmExecution }} from {Url("hosting/local-modules-execution-root.mjs")}", source);
    }

    [Fact]
    public void NeedsAProgram()
    {
        Assert.Throws<ArgumentNullException>("request", () => new LocalHostSourceWriter().Write(null!));
        Assert.Throws<ArgumentNullException>(() => new LocalHostSourceWriter().Write(Request(null)));
    }

    private static string Url(string path) => $"\"{new Uri(Path.GetFullPath(path)).AbsoluteUri}\"";

    private static PageHostEntryRequest Request(string? program) =>
        new("hosting", "entry.mjs", [], [], [], [], "denyAll", false, [], false, PageHostPlatform.Local) { ProgramPath = program };
}
