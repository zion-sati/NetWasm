// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class LocalHostSourceWriterTests
{
    [Fact]
    public void TheLauncherRunsTheProgramItWasGeneratedFor()
    {
        static string Url(string path) => $"\"{new Uri(Path.GetFullPath(path)).AbsoluteUri}\"";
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
    public void NeedsAProgram()
    {
        Assert.Throws<ArgumentNullException>("request", () => new LocalHostSourceWriter().Write(null!));
        Assert.Throws<ArgumentNullException>(() => new LocalHostSourceWriter().Write(Request(null)));
    }

    private static PageHostEntryRequest Request(string? program) =>
        new("hosting", "entry.mjs", [], [], [], [], "denyAll", false, [], false, PageHostPlatform.Local) { ProgramPath = program };
}
