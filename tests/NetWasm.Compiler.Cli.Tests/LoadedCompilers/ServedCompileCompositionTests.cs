// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Cli.LoadedCompilers;
using NetWasm.Compiler.Cli.Tests.TestSupport;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Cli.Tests.LoadedCompilers;

public sealed class ServedCompileCompositionTests : IDisposable
{
    private static readonly Regex InFolder = new("^(|-[a-z]+:)(bin|obj)/");
    private readonly TestAssets _assets = TestAssets.Create();

    // Nothing may come after the project stopped being its own, neither a file of the build nor one kept for the next.
    [Fact]
    public void WritesNothingInAProjectThatIsNotItsOwnAnyMore()
    {
        using var project = new WatchedProject(_assets, "wasm32", loads: false, "watched");
        project.Edit(Compile("first"));
        using (var services = new ServiceCollection().AddNetWasmCompiler().AddNetWasmCompilerCli(new RecordingConsole()).BuildServiceProvider())
            Assert.Equal(0, services.GetRequiredService<ICompilerCli>().Run(Arguments(project)));
        project.Edit(Compile("second"));
        var before = project.Files();
        var work = new WorkAfterAnswer();

        Assert.Throws<LoadedCompilerReplacedException>(() => ServedCompileComposition.Run(Arguments(project), new RecordingConsole(), new Gone(), new ServedCompile(null, new(), work)));

        Assert.Equal(before, project.Files());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnEditPrintsNoProgress(bool reportsProgress)
    {
        using var project = new WatchedProject(_assets, "wasm32", loads: false, "watched");
        project.Edit(Compile("first"));
        using (var services = new ServiceCollection().AddNetWasmCompiler().AddNetWasmCompilerCli(new RecordingConsole()).BuildServiceProvider())
            Assert.Equal(0, services.GetRequiredService<ICompilerCli>().Run(Arguments(project)));
        project.Edit(Compile("second"));
        var console = new RecordingConsole();

        Assert.Equal(0, ServedCompileComposition.Run(["-nologo", .. Arguments(project)], console, new Own(), new ServedCompile(null, new(), new(), reportsProgress)));

        Assert.Equal(reportsProgress, console.Lines.Any(static line => line.Contains("elapsed", StringComparison.Ordinal)));
        if (!reportsProgress) Assert.Empty(console.Lines);
    }

    public void Dispose() => _assets.Dispose();

    private string Compile(string text) => _assets.CompileSource("App", $$"""
        namespace Watched;
        public static class Program
        {
            [System.Runtime.InteropServices.JavaScript.JSExport("run")]
            public static int Run(int value) => Text(value).Length;
            private static string Text(int value) => "{{text}}" + value;
        }
        """);

    // This process works in another folder than an nwc of the project.
    private static string[] Arguments(WatchedProject project) => [.. project.Arguments.Select(argument => InFolder.Replace(argument, $"$1{project.Folder}/$2/"))];

    private sealed class Own : IProjectFilesGuard
    {
        public void Check()
        {
        }
    }

    private sealed class Gone : IProjectFilesGuard
    {
        public void Check() => throw new LoadedCompilerReplacedException();
    }
}
