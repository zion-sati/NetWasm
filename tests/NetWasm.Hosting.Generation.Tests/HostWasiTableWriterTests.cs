// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class HostWasiTableWriterTests
{
    private const string Preopens = "cm32p2|wasi:filesystem/preopens@0.3";
    private const string Files = "wasi:filesystem/types@0.3.2";

    [Theory]
    [InlineData("$root", "[thread-yield]", "() => 0", null)]
    [InlineData("cm32p2|wasi:cli/environment@0.3", "get-environment", "getEnvironment(canonical, wasi.environment)", null)]
    [InlineData("cm32p2|wasi:cli/environment@0.3", "get-initial-cwd", "getNoDirectory(canonical)", null)]
    [InlineData("cm32p2|wasi:cli/terminal-stdin@0.3", "get-terminal-stdin", "getNoTerminal(canonical)", null)]
    [InlineData("cm32p2|wasi:cli/terminal-stdout@0.3", "get-terminal-stdout", "getNoTerminal(canonical)", null)]
    [InlineData("cm64p2|wasi:cli/terminal-stderr@0.3", "get-terminal-stderr", "getNoTerminal(canonical)", null)]
    [InlineData("cm32p2|wasi:cli/terminal-input@0.3", "terminal-input_drop", "() => {}", null)]
    [InlineData("cm32p2|wasi:cli/terminal-output@0.3", "terminal-output_drop", "() => {}", null)]
    [InlineData("wasi:cli/stdin@0.3.2", "read-via-stream", "stdin.open", "stdin")]
    [InlineData("wasi:cli/stdin@0.3.2", "[async-lower][future-read-1]read-via-stream", "stdin.readResult", "stdin")]
    [InlineData("cm64p2|wasi:cli/exit@0.3", "exit-with-code", "exitWithCode(host.halt)", null)]
    [InlineData("cm32p2|wasi:clocks/monotonic-clock@0.3", "now", "monotonicNow", null)]
    [InlineData("cm32p2|wasi:random/random@0.3", "get-random-u64", "getRandomU64(wasi.random)", null)]
    [InlineData("wasi:cli/stdout@0.3.2", "[async-lower][stream-write-0]write-via-stream", "stdout.write", "stdout")]
    [InlineData("cm32p2|wasi:cli/stderr@0.3", "write-via-stream", "stderr.start", "stderr")]
    [InlineData(Files, "[async-lower][method]descriptor.open-at", "files.openAt", "files")]
    public void ServesACallThatCompletesAtOnce(string module, string name, string code, string? state)
    {
        var function = new HostWasiFunctionWriter().Write(Request([]), new(module, name));
        Assert.Equal(code, function?.Code.Code);
        Assert.Equal(state, function?.State?.Variable);
    }

    [Theory]
    [InlineData("wasi:clocks/monotonic-clock@0.3.2", "[async-lower]wait-for")]
    [InlineData("wasi:http/client@0.3.2", "[async-lower]send")]
    [InlineData("cm32p2|wasi:cli/exit@0.30", "exit")]
    [InlineData("cm32p2|wasi:cli/exit@0.2.8", "exit")]
    [InlineData("wasi:cli/exit", "exit")]
    [InlineData("app", "exit")]
    [InlineData("$root", "[error-context-new]")]
    public void LeavesEveryOtherImport(string module, string name) =>
        Assert.Null(new HostWasiFunctionWriter().Write(Request([]), new(module, name)));

    [Fact]
    public void WritesTheImportsByModuleWithTheirStateOnce()
    {
        var table = Write(new(Files, "[method]descriptor.read-via-stream"), new("app", "f"), new("$root", "[thread-yield]"),
            new(Preopens, "get-directories"), new(Files, "[async-lower][method]descriptor.open-at"));
        Assert.Equal("""
            (host, wasi) {
                const canonical = createCanonicalMemory32(host);
                const files = createProgramFiles(canonical, wasi.files);
                return {
                ["$root"]: {
                  ["[thread-yield]"]: () => 0,
                },
                ["cm32p2|wasi:filesystem/preopens@0.3"]: {
                  ["get-directories"]: files.getDirectories,
                },
                ["wasi:filesystem/types@0.3.2"]: {
                  ["[method]descriptor.read-via-stream"]: files.read,
                  ["[async-lower][method]descriptor.open-at"]: files.openAt,
                },
                };
              }
            """.ReplaceLineEndings("\n"), table.Code);
        Assert.Equal(["createProgramFiles", "createCanonicalMemory32"], table.Helpers.Select(helper => helper.Name));
    }

    [Fact]
    public void WritesNothingButAnEmptyTableForAProgramWithoutWasi() =>
        ExpressionAssert.Equal("(host, wasi) {\n    return {\n    };\n  }", [], Write(new WasmFunctionImport("app", "f")));

    [Fact]
    public void NamesAnImportNoTableHas()
    {
        var finder = new UnsupportedModuleImportFinder(new HostWasiFunctionWriter());
        Assert.Null(finder.Find(Request([new("app", "f"), new("netwasm.host.v1", "raise_terminal_exception"), new("netwasm.host.v1", "interop_release_subscription"), new("$root", "[thread-yield]")])));
        foreach (var (module, name) in new[] { ("app", "g"), ("netwasm.host.v1", "subscribe"), ("wasi:clocks/monotonic-clock@0.3.2", "[async-lower]wait-for") })
        {
            Assert.Equal($"it imports {name} from {module}, which the host does not supply", finder.Find(Request([new("app", "f"), new(module, name)])));
        }
        var request = Request([new("app", "g"), new("other", "h")]);
        Assert.Equal("it imports h from other, which the host does not supply", finder.Find(request with { Interop = request.Interop with { ImportModules = ["app"] } }));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var functions = new HostWasiFunctionWriter();
        Assert.Throws<ArgumentNullException>(() => functions.Write(Request([]), null!));
        Assert.Throws<ArgumentNullException>(() => new HostWasiTableWriter(null!));
        Assert.Throws<ArgumentNullException>(() => new HostWasiTableWriter(functions).Write(null!));
        Assert.Throws<ArgumentNullException>(() => new UnsupportedModuleImportFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new UnsupportedModuleImportFinder(functions).Find(null!));
    }

    private static HostExpression Write(params WasmFunctionImport[] imports) =>
        new HostWasiTableWriter(new HostWasiFunctionWriter()).Write(Request(imports));

    private static JavaScriptHostRequest Request(WasmFunctionImport[] imports) => new(
        new(2, "wasm32", new(0, 1, 0), new(4, 4, 8, 4, 8, 0, 4), [new("app", "f", [], "void")], []), [.. imports], "");
}
