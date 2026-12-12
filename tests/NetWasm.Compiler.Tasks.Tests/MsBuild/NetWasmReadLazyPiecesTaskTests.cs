// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

// The deployment's pieces come from the list nwc wrote, not from the files in the output folder: another
// application's pieces beside them, or a piece an earlier build cut, are not deployed.
public sealed class NetWasmReadLazyPiecesTaskTests
{
    [Fact]
    public void ReadsTheListedPiecesWithTheNamesTheyDeployUnder()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-pieces-");
        try
        {
            var core = Path.Combine(directory.FullName, "app.core.wasm");
            File.WriteAllText(core + ".lazy-pieces.json", """
                {"schemaVersion":1,"pieces":[
                  {"name":"editor","number":0,"fileName":"app.core.editor.piece.wasm","functions":3,"keptFunctions":0},
                  {"name":"reports","number":1,"fileName":"app.core.reports.piece.wasm","functions":2,"keptFunctions":1}]}
                """);
            foreach (var file in new[] { "App.editor.lazy.wasm", "App.reports.lazy.wasm", "App.old.lazy.wasm", "App.Tools.editor.lazy.wasm" })
                File.WriteAllBytes(Path.Combine(directory.FullName, file), [0]);
            var task = CreateTask(core, Path.Combine(directory.FullName, "App.wasm"), "MyApp");

            Assert.True(task.Execute());

            Assert.Equal(
                [
                    (Path.Combine(directory.FullName, "App.editor.lazy.wasm"), "MyApp.editor.lazy.wasm"),
                    (Path.Combine(directory.FullName, "App.reports.lazy.wasm"), "MyApp.reports.lazy.wasm"),
                ],
                task.LazyPieces.Select(item => (item.ItemSpec, item.GetMetadata("RelativePath"))));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void WithoutAListThereAreNoPieces()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-pieces-");
        try
        {
            File.WriteAllBytes(Path.Combine(directory.FullName, "App.editor.lazy.wasm"), [0]);
            var task = CreateTask(Path.Combine(directory.FullName, "app.core.wasm"), Path.Combine(directory.FullName, "App.wasm"), "App");

            Assert.True(task.Execute());
            Assert.Empty(task.LazyPieces);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // A listed piece whose linked module is gone (deleted after a build that then skips the link) fails the build.
    [Fact]
    public void AListedPieceThatIsMissingFailsTheBuild()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-pieces-");
        try
        {
            var core = Path.Combine(directory.FullName, "app.core.wasm");
            File.WriteAllText(core + ".lazy-pieces.json", """
                {"schemaVersion":1,"pieces":[{"name":"editor","number":0,"fileName":"app.core.editor.piece.wasm","functions":3,"keptFunctions":0}]}
                """);
            var build = new RecordingBuildEngine();
            var task = CreateTask(core, Path.Combine(directory.FullName, "App.wasm"), "App");
            task.BuildEngine = build;

            Assert.False(task.Execute());
            Assert.Empty(task.LazyPieces);
            var error = Assert.Single(build.Errors);
            Assert.StartsWith("NWSDK114: The build lists lazily loaded piece 'editor', but its module '", error, StringComparison.Ordinal);
            Assert.EndsWith("App.editor.lazy.wasm' does not exist. Rebuild the project.", error, StringComparison.Ordinal);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void AnInvalidListFailsTheBuild()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-pieces-");
        try
        {
            var core = Path.Combine(directory.FullName, "app.core.wasm");
            File.WriteAllText(core + ".lazy-pieces.json", """{"schemaVersion":2,"pieces":[]}""");
            var build = new RecordingBuildEngine();
            var task = CreateTask(core, Path.Combine(directory.FullName, "App.wasm"), "App");
            task.BuildEngine = build;

            Assert.False(task.Execute());
            Assert.StartsWith("NWSDK114: ", Assert.Single(build.Errors), StringComparison.Ordinal);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void RejectsANullReader()
    {
        Assert.Throws<ArgumentNullException>(() => new NetWasmReadLazyPiecesTask(null!));
    }

    private static NetWasmReadLazyPiecesTask CreateTask(string core, string output, string assembly) =>
        new(new LazyPieceListReader()) { CoreModulePath = core, OutputPath = output, AssemblyName = assembly };

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Message ?? string.Empty);
        public void LogWarningEvent(BuildWarningEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => true;
    }
}
