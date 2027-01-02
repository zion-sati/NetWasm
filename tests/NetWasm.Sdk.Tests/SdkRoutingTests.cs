// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Diagnostics;
using System.Xml.Linq;

namespace NetWasm.Sdk.Tests;

public sealed class SdkRoutingTests
{
    [Theory]
    [InlineData("netwasm0.1", "", true)]
    [InlineData("netwasm0.1", "netstandard2.1", true)]
    [InlineData("netwasm0.1", "netstandard2.1;net472", false)]
    [InlineData("net10.0", "netstandard2.1", false)]
    public void StandardFallbackWarningPolicyIsScopedToTheOwnedFrameworkList(
        string framework, string fallback, bool suppressed)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>{framework}</TargetFramework>
            <NoWarn>NU1603</NoWarn>
            <AssetTargetFallback>{fallback}</AssetTargetFallback>
            """);
        var codes = project.Property("NoWarn").Split(';', StringSplitOptions.RemoveEmptyEntries);
        Assert.Contains("NU1603", codes);
        Assert.Equal(suppressed, codes.Contains("NU1701", StringComparer.Ordinal));
        Assert.DoesNotContain("NU1202", codes);
    }

    // NuGet restores a project that targets several frameworks from its outer evaluation, whose NoWarn property
    // never sees the netwasm0.1 suppression above, but it takes each package reference from that framework's own
    // evaluation. A library targeting net10.0-netwasm and netwasm0.1 with warnings as errors failed to restore a
    // .NET Standard package (NU1701) that a netwasm0.1-only one restores. The suppression is per framework: the
    // other frameworks keep NuGet's warning for their own fallbacks (net10.0-netwasm's .NET Framework ones).
    [Theory]
    [InlineData("<TargetFrameworks>net10.0-netwasm;netwasm0.1</TargetFrameworks>", "netwasm0.1", "", true)]
    [InlineData("<TargetFrameworks>net10.0-netwasm;netwasm0.1</TargetFrameworks>", "net10.0-netwasm", "", false)]
    [InlineData("<TargetFrameworks>netwasm0.1;net10.0</TargetFrameworks>", "net10.0", "", false)]
    [InlineData("<TargetFramework>netwasm0.1</TargetFramework>", null, "", true)]
    [InlineData("<TargetFramework>netwasm0.1</TargetFramework>", null, "NU1603", true)]
    [InlineData("<TargetFramework>netwasm0.1</TargetFramework><AssetTargetFallback>netstandard2.1;net472</AssetTargetFallback>", null, "", false)]
    public void StandardFallbackWarningIsSuppressedOnEachNetWasmPackageReference(
        string frameworks, string? innerFramework, string existingNoWarn, bool suppressed)
    {
        var noWarn = existingNoWarn.Length == 0 ? string.Empty : $" NoWarn=\"{existingNoWarn}\"";
        using var project = EvaluationProject.Create(
            frameworks,
            innerFramework,
            projectItems: $"<PackageReference Include=\"Example.Standard\" Version=\"1.0.0\"{noWarn} />");

        var reference = Assert.Single(project.Items("PackageReferenceNoWarn"), item => item.StartsWith("Example.Standard|", StringComparison.Ordinal));
        var codes = reference["Example.Standard|".Length..].Split(';', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(suppressed, codes.Contains("NU1701", StringComparer.Ordinal));
        if (existingNoWarn.Length > 0) Assert.Contains(existingNoWarn, codes);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void BrowserPublishUsesAnAbsoluteProjectPathAndPreservesAnExplicitDestination(
        bool absolutePublishDirectory, bool explicitBrowserDirectory)
    {
        var publishDirectory = absolutePublishDirectory
            ? Path.Combine(Path.GetTempPath(), "netwasm explicit publish")
            : "bin/Debug/netwasm0.1/publish/";
        var browserDirectory = Path.Combine(Path.GetTempPath(), "netwasm browser override");
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <PublishDir>{publishDirectory}</PublishDir>
            {(explicitBrowserDirectory ? $"<NetWasmBrowserPublishDir>{browserDirectory}</NetWasmBrowserPublishDir>" : string.Empty)}
            """);

        var actual = project.Property("NetWasmBrowserPublishDir");
        var expected = explicitBrowserDirectory ? browserDirectory
            : Path.GetFullPath(Path.Combine(project.ProjectDirectory, publishDirectory, "browser"));
        Assert.True(Path.IsPathFullyQualified(actual));
        Assert.Equal(expected, actual);
    }

    // Issue #178: a JsModule only Node.js code imports has no browser files to separate.
    [Theory]
    [InlineData("node", "")]
    [InlineData("page;node", "browser")]
    [InlineData("worker", "browser")]
    public void JsModulePublishesNodeOnlyHostsAtThePublishRoot(string hosts, string folder)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>JsModule</OutputType>
            <PublishDir>bin/publish/</PublishDir>
            <NetWasmJavaScriptHosts>{hosts}</NetWasmJavaScriptHosts>
            """);

        Assert.Equal(
            Path.GetFullPath(Path.Combine(project.ProjectDirectory, "bin/publish/", folder)),
            project.Property("NetWasmWorkerPublishDir"));
    }

    // A plain core module is a library of its own WIT world without WASI, which publishes its
    // module alone.
    [Fact]
    public void CoreModuleOutputCompilesItsOwnWorldAsALibrary()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>CoreModule</OutputType>
            <NetWasmWitPath>$(MSBuildProjectDirectory)/plugin.wit</NetWasmWitPath>
            <NetWasmWorld>example:plugin/plugin</NetWasmWorld>
            """);

        Assert.Equal("Library", project.Property("OutputType"));
        Assert.Equal("true", project.Property("_NetWasmPlainCoreModule"));
        Assert.Equal("true", project.Property("_NetWasmCompileAsLibrary"));
        Assert.Equal("true", project.Property("_NetWasmBuildsModule"));
        Assert.Empty(project.Property("_NetWasmWorkerKind"));
        Assert.NotEqual("true", project.Property("NetWasmRawWasm"));
        Assert.Equal("false", project.Property("CopyBuildOutputToPublishDirectory"));
        Assert.Equal("example:plugin/plugin", project.Property("NetWasmCompilerWitWorld"));
        Assert.EndsWith("plugin.wit", project.Property("NetWasmCompilerWitPath"), StringComparison.Ordinal);
        Assert.Equal("true", project.Property("NetWasmRequiresHostTools"));

        using var library = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Library</OutputType>
            """);
        Assert.Equal("false", library.Property("_NetWasmPlainCoreModule"));
        Assert.Equal("false", library.Property("_NetWasmBuildsModule"));
    }

    // A barebones module has no core library, so nothing that needs one applies: no package of NetWasm.App, no attributes the
    // build writes, no WIT world and no runtime module.
    [Fact]
    public void ABarebonesModuleTakesNothingThatNeedsACoreLibrary()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>CoreModule</OutputType>
            <NetWasmBarebones>true</NetWasmBarebones>
            <ImplicitUsings>enable</ImplicitUsings>
            """);

        Assert.Equal("Library", project.Property("OutputType"));
        Assert.Equal("true", project.Property("_NetWasmBarebonesModule"));
        Assert.Equal("false", project.Property("_NetWasmPlainCoreModule"));
        Assert.Equal("false", project.Property("_NetWasmBuildsModule"));
        Assert.Equal("true", project.Property("NetWasmRequiresHostTools"));
        Assert.Equal("disable", project.Property("ImplicitUsings"));
        Assert.Equal("false", project.Property("GenerateAssemblyInfo"));
        Assert.Equal("false", project.Property("GenerateTargetFrameworkAttribute"));
        Assert.DoesNotContain("NetWasm.App", project.Items("PackageReference"));
        Assert.EndsWith("/barebones/NetWasm.CoreLib.dll", project.Property("_NetWasmBarebonesLibrary"), StringComparison.Ordinal);

        using var library = EvaluationProject.Create("""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>Library</OutputType>
            <NetWasmBarebones>true</NetWasmBarebones>
            """);
        Assert.Empty(library.Property("_NetWasmBarebonesModule"));
        Assert.Empty(project.Property("_NetWasmBarebonesComponent"));
        Assert.EndsWith("netwasm/barebones/" + project.Property("AssemblyName") + ".wasm", project.Property("_NetWasmBarebonesOutputFile"), StringComparison.Ordinal);
        Assert.EndsWith("/barebones/NetWasm.CoreLib.dll", library.Property("_NetWasmBarebonesLibrary"), StringComparison.Ordinal);
    }

    // A barebones component is the barebones module, wrapped for NetWasm's command world or the one the project names.
    [Theory]
    [InlineData("", "command")]
    [InlineData("<NetWasmStructuredDiagnostics>true</NetWasmStructuredDiagnostics>", "command")]
    [InlineData("<NetWasmWorld>service</NetWasmWorld>", "service")]
    public void ABarebonesComponentIsItsModuleInAWorld(string setting, string world)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>Component</OutputType>
            <AssemblyName>Greeter</AssemblyName>
            <NetWasmBarebones>true</NetWasmBarebones>
            {setting}
            """);

        Assert.Equal("Library", project.Property("OutputType"));
        Assert.Equal("true", project.Property("_NetWasmBarebonesModule"));
        Assert.Equal("true", project.Property("_NetWasmBarebonesComponent"));
        Assert.Equal("false", project.Property("_NetWasmComponentLibrary"));
        Assert.Equal("false", project.Property("_NetWasmBuildsModule"));
        Assert.Equal(world, project.Property("NetWasmWorld"));
        Assert.EndsWith("netwasm/barebones/Greeter.component.wasm", project.Property("_NetWasmBarebonesOutputFile"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("<NetWasmBarebones>false</NetWasmBarebones>")]
    [InlineData("")]
    public void AProjectWithoutTheSwitchHasNoBarebonesStep(string barebones)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>CoreModule</OutputType>
            {barebones}
            """);

        Assert.Equal("true", project.Property("_NetWasmPlainCoreModule"));
        Assert.Empty(project.Property("_NetWasmBarebonesModule"));
        Assert.Empty(project.Property("_NetWasmBarebonesLibrary"));
    }

    [Fact]
    public void ABarebonesProjectCanSupplyItsOwnSystemLibrary()
    {
        using var named = EvaluationProject.Create("""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>CoreModule</OutputType>
            <NetWasmBarebones>true</NetWasmBarebones>
            <NetWasmBarebonesSystemLibrary>lib/Mine.dll</NetWasmBarebonesSystemLibrary>
            """);
        using var none = EvaluationProject.Create("""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>CoreModule</OutputType>
            <NetWasmBarebones>true</NetWasmBarebones>
            <NetWasmBarebonesSystemLibrary>None</NetWasmBarebonesSystemLibrary>
            """);

        Assert.EndsWith(Path.Combine("lib", "Mine.dll"), named.Property("_NetWasmBarebonesLibrary"), StringComparison.Ordinal);
        Assert.True(Path.IsPathRooted(named.Property("_NetWasmBarebonesLibrary")));
        Assert.Empty(none.Property("_NetWasmBarebonesLibrary"));
    }

    // A component compiles its world as a library and packages it with WASI; the toolchain's
    // package, which holds the command and service worlds, is its default WIT.
    [Fact]
    public void ComponentOutputCompilesItsWorldAsALibraryWithWasi()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Component</OutputType>
            <NetWasmWorld>service</NetWasmWorld>
            """);

        Assert.Equal("Library", project.Property("OutputType"));
        Assert.Equal("true", project.Property("_NetWasmComponentLibrary"));
        Assert.Equal("false", project.Property("_NetWasmPlainCoreModule"));
        Assert.Equal("true", project.Property("_NetWasmCompileAsLibrary"));
        Assert.Equal("true", project.Property("_NetWasmBuildsModule"));
        Assert.Empty(project.Property("_NetWasmWorkerKind"));
        Assert.Equal("false", project.Property("CopyBuildOutputToPublishDirectory"));
        Assert.Equal("service", project.Property("NetWasmWorld"));
        Assert.Equal("service", project.Property("NetWasmCompilerWitWorld"));
        Assert.Equal(project.Property("NetWasmWitPath"), project.Property("NetWasmCompilerWitPath"));
        Assert.Empty(project.Property("NetWasmExecutionContract"));
        Assert.Equal("true", project.Property("NetWasmRequiresHostTools"));
        Assert.Contains("NetWasm.Wit.Bindings.Tool", project.Items("PackageDownload"));

        using var own = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Component</OutputType>
            <NetWasmWitPath>$(MSBuildProjectDirectory)/plugin.wit</NetWasmWitPath>
            <NetWasmWorld>example:plugin/plugin</NetWasmWorld>
            """);
        Assert.Equal("example:plugin/plugin", own.Property("NetWasmCompilerWitWorld"));
        Assert.EndsWith("plugin.wit", own.Property("NetWasmCompilerWitPath"), StringComparison.Ordinal);

        using var unnamed = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Component</OutputType>
            """);
        Assert.Empty(unnamed.Property("NetWasmWorld"));
    }

    [Theory]
    [InlineData("WitWebWorker", "wit")]
    [InlineData("JsModule", "jsexport")]
    public void WorkerOutputCompilesAsALibraryAndRestoresHostTools(
        string outputType,
        string workerKind)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>{outputType}</OutputType>
            """);

        Assert.Equal("Library", project.Property("OutputType"));
        Assert.Equal(workerKind, project.Property("_NetWasmWorkerKind"));
        Assert.Equal("true", project.Property("_NetWasmCompileAsLibrary"));
        Assert.Equal(workerKind == "jsexport" ? "true" : "false", project.Property("NetWasmRawWasm"));
        Assert.Empty(project.Property("NetWasmExecutionContract"));
        Assert.NotEqual("true", project.Property("_IsExecutable"));
        Assert.NotEqual("true", project.Property("HasRuntimeOutput"));
        Assert.Equal("true", project.Property("NetWasmRequiresHostTools"));
        Assert.Contains(project.Items("PackageReference"),
            package => package.StartsWith("NetWasm.HostTools.", StringComparison.Ordinal));
    }

    // A module compiled as a library links its packages' assemblies, which the stock SDK resolves only when it copies
    // lock-file assemblies; a project that says otherwise keeps its choice, and an ordinary library copies none.
    [Theory]
    [InlineData("<OutputType>JsModule</OutputType>", "true")]
    [InlineData("<OutputType>WitWebWorker</OutputType>", "true")]
    [InlineData("<OutputType>CoreModule</OutputType>", "true")]
    [InlineData("<OutputType>Component</OutputType>", "true")]
    [InlineData("<OutputType>JsModule</OutputType><CopyLocalLockFileAssemblies>false</CopyLocalLockFileAssemblies>", "false")]
    [InlineData("<OutputType>Library</OutputType>", "false")]
    public void ModulesCompiledAsLibrariesCopyTheirPackageAssemblies(string output, string expected)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            {output}
            """);

        Assert.Equal(expected, project.Property("CopyLocalLockFileAssemblies"));
    }

    [Theory]
    [InlineData("", "page", "True", "False", "False", "False")]
    [InlineData("<NetWasmJavaScriptHosts>worker</NetWasmJavaScriptHosts>", "worker", "False", "True", "False", "False")]
    [InlineData("<NetWasmJavaScriptHosts> Page; Worker </NetWasmJavaScriptHosts>", " Page; Worker ", "True", "True", "False", "False")]
    [InlineData("<NetWasmJavaScriptHosts>node</NetWasmJavaScriptHosts>", "node", "False", "False", "True", "False")]
    [InlineData("<NetWasmJavaScriptHosts>page;Node</NetWasmJavaScriptHosts>", "page;Node", "True", "False", "True", "False")]
    [InlineData("<NetWasmJavaScriptHosts>custom</NetWasmJavaScriptHosts>", "custom", "False", "False", "False", "True")]
    public void JsModuleSelectsItsJavaScriptHosts(
        string hosts, string expected, string page, string worker, string node, string custom)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>JsModule</OutputType>
            {hosts}
            """);

        Assert.Equal(expected, project.Property("NetWasmJavaScriptHosts"));
        Assert.Equal(page, project.Property("_NetWasmJavaScriptPageHost"));
        Assert.Equal(worker, project.Property("_NetWasmJavaScriptWorkerHost"));
        Assert.Equal(node, project.Property("_NetWasmJavaScriptNodeHost"));
        Assert.Equal(custom, project.Property("_NetWasmJavaScriptCustomHost"));
        Assert.Equal(0, project.RunTarget("NetWasmSdkValidateJavaScriptHosts").ExitCode);
    }

    // The host reads no deployment manifest, so the property that had it checked does nothing.
    [Theory]
    [InlineData("", false)]
    [InlineData("<NetWasmValidateDeploymentManifest>false</NetWasmValidateDeploymentManifest>", true)]
    public void AskingForTheManifestCheckWarns(string property, bool warns)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>JsModule</OutputType>
            {property}
            """);
        var (exitCode, output) = project.RunTarget("NetWasmSdkValidateJavaScriptHosts");
        Assert.Equal(0, exitCode);
        Assert.Equal(warns, output.Contains("warning NWSDK134", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(";")]
    [InlineData("tab")]
    [InlineData("page;tab")]
    [InlineData("page;page")]
    [InlineData("node;Node")]
    public void JsModuleRejectsUnknownOrRepeatedHosts(string hosts)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>JsModule</OutputType>
            <NetWasmJavaScriptHosts>{hosts}</NetWasmJavaScriptHosts>
            """);

        var (exitCode, output) = project.RunTarget("NetWasmSdkValidateJavaScriptHosts");
        Assert.NotEqual(0, exitCode);
        Assert.Contains("NWSDK076", output, StringComparison.Ordinal);
    }

    // Issue #141: an item naming a missing file fails where the build reads
    // it, naming the item and the path, instead of reaching the page bundle
    // as an import of the build machine's path.
    [Fact]
    public void FileItemsThatNameMissingFilesFailNamingTheItem()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>JsModule</OutputType>
            """,
            projectItems: """
                <NetWasmJavaScriptModule Include="present.mjs" Module="app.present" />
                <NetWasmJavaScriptModule Include="missing/host.mjs" Module="app.host" />
                <NetWasmJavaScriptModule Include="generated.mjs" Module="app.generated" NetWasmGeneratedWorkerClient="true" />
                """,
            files: new Dictionary<string, string> { ["present.mjs"] = "export {};" });

        var (javaScriptExit, javaScript) = project.RunTarget("_NetWasmValidateJavaScriptItems");
        Assert.NotEqual(0, javaScriptExit);
        Assert.Contains("NWSDK093", javaScript, StringComparison.Ordinal);
        Assert.Contains("module 'app.host'", javaScript, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(project.ProjectDirectory, "missing", "host.mjs"), javaScript, StringComparison.Ordinal);
        Assert.DoesNotContain("app.present", javaScript, StringComparison.Ordinal);
        Assert.DoesNotContain("app.generated", javaScript, StringComparison.Ordinal);

        using var imports = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>WitWebWorker</OutputType>
            """,
            projectItems: """<NetWasmApplicationImport Include="imports/notify.mjs" Module="example:app/notify@1.0.0" />""");
        var (importExit, import) = imports.RunTarget("_NetWasmValidateJavaScriptItems");
        Assert.NotEqual(0, importExit);
        Assert.Contains("NWSDK095", import, StringComparison.Ordinal);
        Assert.Contains("module 'example:app/notify@1.0.0'", import, StringComparison.Ordinal);
        Assert.Contains(Path.Combine(imports.ProjectDirectory, "imports", "notify.mjs"), import, StringComparison.Ordinal);

        // WIT bindings resolve before compilation, so the project fails there.
        var wit = Assert.ThrowsAny<Exception>(() => EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>JsModule</OutputType>
            """,
            projectItems: """
                <NetWasmWit Include="wit/missing.wit" />
                <NetWasmWit Include="wit/present.wit" />
                """,
            files: new Dictionary<string, string> { ["wit/present.wit"] = "package example:app;" })).Message;
        Assert.Contains("NWSDK096", wit, StringComparison.Ordinal);
        Assert.Contains($"{Path.DirectorySeparatorChar}wit{Path.DirectorySeparatorChar}missing.wit", wit, StringComparison.Ordinal);
        Assert.DoesNotContain("present.wit", wit, StringComparison.Ordinal);
    }

    [Fact]
    public void FileItemsThatExistPassValidation()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>JsModule</OutputType>
            """,
            projectItems: """
                <NetWasmJavaScriptModule Include="host.mjs" Module="app.host" />
                <NetWasmWit Include="wit" />
                """,
            files: new Dictionary<string, string>
            {
                ["host.mjs"] = "export {};",
                ["wit/world.wit"] = "package example:app;",
            });

        var (javaScriptExit, javaScript) = project.RunTarget("_NetWasmValidateJavaScriptItems");
        Assert.True(javaScriptExit == 0, javaScript);
        var (witExit, wit) = project.RunTarget("_NetWasmValidateWitItems");
        Assert.True(witExit == 0, wit);
    }

    // A component host such as Wasmtime runs the module itself, so an application's build prepares no Node.js host:
    // dotnet run and a local publish prepare it under obj. A test project's test run executes what its build wrote, and
    // a browser application's run serves its build's site, so those prepare it in bin as they build.
    [Theory]
    [InlineData("", false)]
    [InlineData("<IsTestProject>true</IsTestProject>", true)]
    [InlineData("<IsTestingPlatformApplication>true</IsTestingPlatformApplication>", true)]
    [InlineData("<NetWasmPublishTarget>browser</NetWasmPublishTarget>", true)]
    public void OnlyTestProjectsAndBrowserApplicationsPrepareTheNodeHostAsTheyBuild(string properties, bool onBuild)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            {properties}
            """);

        Assert.Equal(onBuild ? "true" : string.Empty, project.Property("_NetWasmPrepareHostOnBuild"));
        var root = project.Property("NetWasmDeploymentRoot");
        Assert.True(Path.IsPathFullyQualified(root), root);
        var parent = Path.Combine(project.ProjectDirectory, onBuild ? "bin" : "obj") + Path.DirectorySeparatorChar;
        Assert.True(root.StartsWith(parent, StringComparison.Ordinal) && root.EndsWith(".netwasm", StringComparison.Ordinal),
            $"{root} is not a .netwasm directory under {parent}");
    }

    // The development levels keep the interpreter: their builds stay quick, and hot reload edits what they compiled.
    [Theory]
    [InlineData("", true)]
    [InlineData("<NetWasmOptimization>O1</NetWasmOptimization>", true)]
    [InlineData("<NetWasmOptimization>O3</NetWasmOptimization>", true)]
    [InlineData("<NetWasmOptimization>Oz</NetWasmOptimization>", true)]
    [InlineData("<NetWasmOptimization>O0</NetWasmOptimization>", false)]
    [InlineData("<NetWasmOptimization>None</NetWasmOptimization>", false)]
    [InlineData("<NetWasmBuildTimeRegex>false</NetWasmBuildTimeRegex>", false)]
    public void ConstantRegexPatternsCompileAtBuildTimeExceptAtDevelopmentLevels(string properties, bool compiles)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            {properties}
            """, includeCompilerTargets: true);

        Assert.Equal(compiles ? "true" : string.Empty, project.Property("_NetWasmCompilesConstantRegexes"));
    }

    // Issue #140: dotnet run computes its command with ComputeRunArguments, and
    // never runs the Run target, so a library's diagnostic is raised there.
    [Fact]
    public void RunningALibraryNamesWhatToRunInstead()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Library</OutputType>
            """);

        var (exitCode, output) = project.RunTarget("ComputeRunArguments");
        Assert.NotEqual(0, exitCode);
        Assert.Contains("NWSDK018", output, StringComparison.Ordinal);
        Assert.Contains("run an application or browser project that references the library", output, StringComparison.Ordinal);
    }

    // A component is served or loaded by a host the user runs, so dotnet run
    // says how to publish and host it instead of the library advice.
    [Theory]
    [InlineData("service", "serve Greeter.wasm with wasmtime serve -Sp3 -Scli, Spin or wasmCloud")]
    [InlineData("netwasm:command/service@1.0.0", "serve Greeter.wasm with wasmtime serve -Sp3 -Scli, Spin or wasmCloud")]
    [InlineData("example:plugin/plugin", "load Greeter.wasm in a host that implements the world example:plugin/plugin")]
    [InlineData("command", "run Greeter.wasm with wasmtime run -Sp3")]
    [InlineData("netwasm:command/command@1.0.0", "run Greeter.wasm with wasmtime run -Sp3")]
    [InlineData("", "run Greeter.wasm with wasmtime run -Sp3", true)]
    [InlineData("service", "serve Greeter.wasm with wasmtime serve -Sp3 -Scli, Spin or wasmCloud", true)]
    public void RunningAComponentSaysHowToHostIt(string world, string advice, bool barebones = false)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <NetWasmBarebones>{(barebones ? "true" : "false")}</NetWasmBarebones>
            <OutputType>Component</OutputType>
            <AssemblyName>Greeter</AssemblyName>
            <NetWasmWorld>{world}</NetWasmWorld>
            """);

        var (exitCode, output) = project.RunTarget("ComputeRunArguments");
        Assert.NotEqual(0, exitCode);
        Assert.Contains("NWSDK103", output, StringComparison.Ordinal);
        Assert.Contains(advice, output, StringComparison.Ordinal);
        Assert.DoesNotContain("NWSDK018", output, StringComparison.Ordinal);
    }

    [Fact]
    public void WitWorkerKeepsApplicationAndWorkerWorldSelectionsSeparate()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>WitWebWorker</OutputType>
            <NetWasmWitPath>/application/worker.wit.wasm</NetWasmWitPath>
            <NetWasmWorld>example:worker@1.0.0/worker</NetWasmWorld>
            <NetWasmApplicationWorld>example:worker@1.0.0/application</NetWasmApplicationWorld>
            """);

        Assert.Equal("/application/worker.wit.wasm", project.Property("NetWasmCompilerWitPath"));
        Assert.Equal("example:worker@1.0.0/worker", project.Property("NetWasmCompilerWitWorld"));
        Assert.Equal(
            "example:worker@1.0.0/application",
            project.Property("NetWasmApplicationWorld"));
        Assert.Equal(project.Property("NetWasmWitPath"), project.Property("NetWasmCompilerWitPath"));
        Assert.Empty(project.Property("NetWasmExecutionContract"));
    }

    [Fact]
    public void WitWorkerPackageIsPreparedBeforeIncrementalIdentities()
    {
        var targets = XDocument.Load(Path.Combine(
            RepositoryRoot(),
            "src/NetWasm.Sdk/Sdk/NetWasm.Toolchain.targets"));
        var target = Assert.Single(targets.Descendants(), element =>
            element.Name.LocalName == "Target"
            && (string?)element.Attribute("Name") == "NetWasmSdkPrepareWitWorkerPackage");
        var beforeTargets = ((string?)target.Attribute("BeforeTargets") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains("NetWasmWriteCompilationIdentity", beforeTargets);
        Assert.Contains("NetWasmWritePackagingIdentity", beforeTargets);
        Assert.Contains("CoreCompile", beforeTargets);
        var beforePublish = Assert.Single(targets.Descendants(), element =>
            element.Name.LocalName == "Target"
            && (string?)element.Attribute("Name") == "_NetWasmPrepareWitWorkerPackageBeforePublish");
        Assert.Equal("Publish", (string?)beforePublish.Attribute("BeforeTargets"));
        Assert.Equal("NetWasmSdkPrepareWitWorkerPackage", (string?)beforePublish.Attribute("DependsOnTargets"));
    }

    // MSBuild runs a target's BeforeTargets and AfterTargets hooks even when the
    // target's condition skips it, and Publish is skipped unless IsPublishable is
    // true. So a NetWasm target hooked to Publish, or to a NetWasm target that a
    // project that does not publish skips, runs only when the project publishes,
    // unless it checks nothing but the project's own properties and items, which a
    // valid project passes whether it publishes or not (#163).
    [Fact]
    public void PublishHooksRunOnlyForAProjectThatPublishes()
    {
        string[] propertyChecks =
        [
            "NetWasmSdkValidateSdkVersion",
            "NetWasmSdkValidateHostToolsHost",
            "NetWasmSdkValidateJavaScriptHosts",
            "NetWasmSdkValidateWorkerOutput",
            "NetWasmSdkValidateCoreModuleOutput",
            "NetWasmSdkValidateComponentOutput",
        ];
        var targets = SdkTargetFiles()
            .SelectMany(static file => XDocument.Load(file).Descendants().Where(static element => element.Name.LocalName == "Target"))
            .ToArray();
        var skipped = targets.Where(PublishesOnly).Select(Name).Append("Publish").ToHashSet(StringComparer.Ordinal);

        var unguarded = targets
            .Where(target => Hooks(target).Any(skipped.Contains) && !PublishesOnly(target) && !propertyChecks.Contains(Name(target)))
            .Select(Name)
            .ToArray();

        Assert.Empty(unguarded);
        Assert.All(propertyChecks, check => Assert.Contains(targets, target =>
            Name(target) == check && Hooks(target).Contains("Publish")));

        static string Name(XElement target) => (string)target.Attribute("Name")!;
        static bool PublishesOnly(XElement target) =>
            ((string?)target.Attribute("Condition") ?? string.Empty).Contains("'$(IsPublishable)' == 'true'", StringComparison.Ordinal);
        static IEnumerable<string> Hooks(XElement target) =>
            HookAttributes.SelectMany(attribute =>
                ((string?)target.Attribute(attribute) ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    // NetWasm publishes a referenced worker into its caller's site on purpose, so a worker
    // that sets IsPublishable=false, as one its caller publishes would, is still published
    // (#163): the caller collects the worker's site files, which no IsPublishable governs.
    [Fact]
    public void ProjectsNetWasmPublishesItselfArePublishedWhateverTheirIsPublishable()
    {
        var elements = SdkTargetFiles().SelectMany(static file => XDocument.Load(file).Descendants()).ToArray();
        static string[] Targets(XElement call) => ((string?)call.Attribute("Targets") ?? string.Empty).Split(';');
        var calls = elements.Where(static element => element.Name.LocalName == "MSBuild").ToArray();

        Assert.Contains(calls, static call => Targets(call).Contains("NetWasmCollectSiteFiles"));
        Assert.DoesNotContain(calls, static call => Targets(call).Contains("Publish"));
        var siteTargets = elements.Where(static element => element.Name.LocalName == "Target" && (string?)element.Attribute("Name") is
            "NetWasmCollectSiteFiles" or "NetWasmSdkBrowserSite" or "NetWasmSdkJsModuleSite" or "NetWasmSdkWitWorkerSite"
            or "NetWasmSdkWorkerSites").ToArray();
        Assert.Equal(5, siteTargets.Length);
        Assert.All(siteTargets, static target =>
            Assert.DoesNotContain("IsPublishable", (string?)target.Attribute("Condition") ?? string.Empty, StringComparison.Ordinal));
    }

    // A project with IsPublishable=false publishes nothing and succeeds, as any .NET
    // project does, though NetWasm's publish targets hook Publish (#163).
    [Theory]
    [InlineData("Exe")]
    [InlineData("JsModule")]
    public void PublishingAProjectThatDoesNotPublishSucceedsWithoutOutput(string outputType)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>{outputType}</OutputType>
            <IsPublishable>false</IsPublishable>
            """, includeCompilerTargets: true);

        var (exitCode, output) = project.RunTarget("Publish");

        Assert.True(exitCode == 0, output);
        Assert.DoesNotContain("NWSDK", output, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(project.ProjectDirectory, "bin")), output);
    }

    private static readonly string[] HookAttributes = ["BeforeTargets", "AfterTargets"];

    private static IEnumerable<string> SdkTargetFiles()
    {
        var source = Path.Combine(RepositoryRoot(), "src");
        return Directory.EnumerateFiles(source, "*.targets", SearchOption.AllDirectories)
            .Where(static file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Exe", false)]
    [InlineData("Exe", true)]
    [InlineData("JsModule", true)]
    [InlineData("WitWebWorker", false)]
    public void EffectiveWitPathsFollowSdkDefaultsAfterCompilerTargetsImport(
        string outputType,
        bool raw)
    {
        var authoredWit = outputType == "WitWebWorker"
            ? "<NetWasmWitPath>/application/worker.wit.wasm</NetWasmWitPath>"
            : string.Empty;
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>{outputType}</OutputType>
            <NetWasmRawWasm>{raw.ToString().ToLowerInvariant()}</NetWasmRawWasm>
            <NetWasmToolchainCompilerWitPackagePath>/toolchain/compiler.wit.wasm</NetWasmToolchainCompilerWitPackagePath>
            <NetWasmToolchainWitPackagePath>/toolchain/command.wit.wasm</NetWasmToolchainWitPackagePath>
            {authoredWit}
            """, compilerTargetsBeforeSdk: true);

        Assert.NotEmpty(project.Property("_NetWasmCompilerWitPath"));
        Assert.Equal(
            project.Property("NetWasmCompilerWitPath"),
            project.Property("_NetWasmCompilerWitPath"));
        if (outputType != "JsModule")
        {
            Assert.NotEmpty(project.Property("_NetWasmComponentWitPath"));
            Assert.Equal(
                project.Property("NetWasmWitPath"),
                project.Property("_NetWasmComponentWitPath"));
        }
    }

    [Fact]
    public void OrdinaryLibraryDoesNotRestoreWorkerHostTools()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Library</OutputType>
            """);

        Assert.Equal("Library", project.Property("OutputType"));
        Assert.Empty(project.Property("_NetWasmWorkerKind"));
        Assert.NotEqual("true", project.Property("NetWasmRequiresHostTools"));
        Assert.DoesNotContain(project.Items("PackageReference"),
            package => package.StartsWith("NetWasm.HostTools.", StringComparison.Ordinal));
    }

    // NetWasmWit items generate bindings during the build, a class library's
    // too, so they restore the bindings tool and the host tools. A package
    // directory reads every WIT file under it and keeps no trailing separator,
    // which would escape the closing quote of its argument on Windows.
    [Fact]
    public void WitItemsGenerateBindingsFromFilesAndPackageDirectories()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Library</OutputType>
            """,
            projectItems: """
            <NetWasmWit Include="host api/world.wit" World="my-world" Namespace="App.Host" Accessibility="Internal" />
            <NetWasmWit Include="wit packages/" />
            """,
            files: new Dictionary<string, string>
            {
                ["host api/world.wit"] = "package my:ns;\nworld my-world {}\n",
                ["wit packages/main.wit"] = "package my:pkg;\nworld main {}\n",
                ["wit packages/deps/dep.wit"] = "package my:dep;\ninterface api {}\n",
            });

        Assert.Contains(project.Items("PackageReference"),
            package => package.StartsWith("NetWasm.HostTools.", StringComparison.Ordinal));
        Assert.Contains("NetWasm.Wit.Bindings.Tool", project.Items("PackageDownload"));
        var bindings = project.Items("NetWasmWitBinding").Select(binding => binding.Split('|')).ToArray();
        Assert.Equal(2, bindings.Length);
        var file = Assert.Single(bindings, binding => binding[0].EndsWith("world.wit", StringComparison.Ordinal));
        Assert.EndsWith("world.wit.g.cs", file[1], StringComparison.Ordinal);
        Assert.Equal("--world \"my-world\" --namespace \"App.Host\" --accessibility internal", file[2]);
        var directory = Assert.Single(bindings, binding => binding[0].EndsWith("wit packages", StringComparison.Ordinal));
        Assert.EndsWith("wit packages.g.cs", directory[1], StringComparison.Ordinal);
        Assert.Empty(directory[2]);
        var inputs = project.Items("NetWasmWitBindingInput").Select(input => input.Replace('\\', '/')).ToArray();
        Assert.Contains(inputs, input => input.EndsWith("wit packages/main.wit", StringComparison.Ordinal));
        Assert.Contains(inputs, input => input.EndsWith("wit packages/deps/dep.wit", StringComparison.Ordinal));
        Assert.Contains(inputs, input => input.EndsWith("host api/world.wit", StringComparison.Ordinal));
        Assert.All(bindings, binding => Assert.Equal(binding[0], binding[3]));
    }

    // A WIT worker's WIT includes NetWasm's platform package, which the build
    // adds to its dependencies before compiling. The bindings generator reads
    // a package directory the same way, so the worker template's own WIT
    // generates bindings; a single WIT file has no dependencies to add.
    [Fact]
    public void WitWorkerBindingsReadPackageDirectoriesWithThePlatformPackage()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>WitWebWorker</OutputType>
            <NetWasmWitPath>$(MSBuildProjectDirectory)/wit</NetWasmWitPath>
            <NetWasmWorld>example:worker@1.0.0/worker</NetWasmWorld>
            <NetWasmApplicationWorld>example:worker@1.0.0/application</NetWasmApplicationWorld>
            """,
            projectItems: """
            <NetWasmWit Include="wit" World="example:worker@1.0.0/application" />
            <NetWasmWit Include="host.wit" />
            """,
            files: new Dictionary<string, string>
            {
                ["wit/worker.wit"] = "package example:worker@1.0.0;\nworld application {}\n",
                ["host.wit"] = "package example:host;\nworld host {}\n",
            });

        var bindings = project.Items("NetWasmWitBinding").Select(binding => binding.Split('|')).ToArray();
        var package = Assert.Single(bindings, binding => binding[0].Replace('\\', '/').EndsWith("/wit", StringComparison.Ordinal));
        Assert.EndsWith("netwasm/wit-bindings/wit.package", package[3].Replace('\\', '/'), StringComparison.Ordinal);
        var file = Assert.Single(bindings, binding => binding[0].EndsWith("host.wit", StringComparison.Ordinal));
        Assert.Equal(file[0], file[3]);
    }

    // The compilation identity lists the declared import modules, so changing
    // them recompiles; a generated worker client's reserved module is not one. The identity follows the native
    // libraries, which are collected through the project references, and resolving those reads the restore's
    // assets; this evaluation runs no restore, so it is a design-time build, which resolves no packages.
    [Fact]
    public void CompilationIdentityListsTheDeclaredImportModules()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <DesignTimeBuild>true</DesignTimeBuild>
            """,
            includeCompilerTargets: true,
            projectItems: """
            <NetWasmImportModule Include="host_gl" />
            <NetWasmJavaScriptModule Include="host-ui.mjs" Module="host_ui" />
            <NetWasmJavaScriptModule Include="worker.mjs" Module="netwasm:worker/Worker" NetWasmGeneratedWorkerClient="true" />
            """,
            probeTargets: "NetWasmWriteCompilationIdentity");

        Assert.Contains("importModules=host_gl,host_ui", project.Items("NetWasmCompilationIdentityLine"));
    }

    // The compilation identity names nwc's own files, the executable and every assembly beside it (a framework-dependent
    // nwc rebuilt in place may rewrite only the compiler's libraries), and the CoreLib; the compile also takes nwc's
    // files as inputs. So another nwc at the same version, or one built from source again in place
    // (NetWasmCompilerPath), compiles the program again rather than leaving the last module.
    [Fact]
    public void CompilationIdentityNamesTheCompilerAndTheCoreLib()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <DesignTimeBuild>true</DesignTimeBuild>
            <NetWasmCompilerPath>$(MSBuildProjectDirectory)/nwc/nwc</NetWasmCompilerPath>
            <NetWasmRuntimeCoreLibPath>$(MSBuildProjectDirectory)/corelib/NetWasm.CoreLib.dll</NetWasmRuntimeCoreLibPath>
            """,
            includeCompilerTargets: true,
            files: new Dictionary<string, string>
            {
                ["nwc/nwc"] = "",
                ["nwc/nwc.dll"] = "",
                ["nwc/NetWasm.Compiler.dll"] = "",
                ["nwc/nwc.deps.json"] = "",
            },
            probeTargets: "NetWasmWriteCompilationIdentity");
        var compiler = System.IO.Path.Combine(project.ProjectDirectory, "nwc");

        var lines = project.Items("NetWasmCompilationIdentityLine");
        Assert.Contains($"compilerInput={System.IO.Path.Combine(compiler, "nwc")}", lines);
        Assert.Contains($"compilerInput={System.IO.Path.Combine(compiler, "nwc.dll")}", lines);
        Assert.Contains($"compilerInput={System.IO.Path.Combine(compiler, "NetWasm.Compiler.dll")}", lines);
        Assert.DoesNotContain(lines, static line => line.EndsWith("nwc.deps.json", StringComparison.Ordinal));
        Assert.Contains($"coreLib={project.ProjectDirectory}/corelib/NetWasm.CoreLib.dll", lines);
        var compile = XDocument.Load(System.IO.Path.Combine(FindRepositoryRoot(),
                "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"))
            .Descendants(XName.Get("Target", "http://schemas.microsoft.com/developer/msbuild/2003"))
            .Single(target => (string?)target.Attribute("Name") == "NetWasmCompileCoreModule");
        Assert.Contains("@(_NetWasmCompilerExecutableInput)", ((string?)compile.Attribute("Inputs"))!.Split(';'));
    }

    private static string RepositoryRoot()
    {
        var root = Directory.GetCurrentDirectory();
        while (!File.Exists(Path.Combine(root, "eng/NetWasm.ReleaseVersion.txt")))
            root = Directory.GetParent(root)?.FullName ?? throw new DirectoryNotFoundException();
        return root;
    }

    [Fact]
    public async Task TaskAssemblyOutputFollowsAnExternalSdkBuildRoot()
    {
        var repositoryRoot = Directory.GetCurrentDirectory();
        while (!File.Exists(Path.Combine(repositoryRoot, "src/NetWasm.Sdk/NetWasm.Sdk.csproj")))
        {
            var parent = Directory.GetParent(repositoryRoot)?.FullName;
            Assert.NotNull(parent);
            repositoryRoot = parent!;
        }

        var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                WorkingDirectory = repositoryRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        process.StartInfo.ArgumentList.Add("msbuild");
        process.StartInfo.ArgumentList.Add(Path.Combine(repositoryRoot, "src/NetWasm.Sdk/NetWasm.Sdk.csproj"));
        process.StartInfo.ArgumentList.Add("/getProperty:NetWasmSdkPackTaskOutput");
        process.StartInfo.ArgumentList.Add("/p:BaseOutputPath=/tmp/netwasm-sdk-external");
        process.StartInfo.ArgumentList.Add("/p:Configuration=Release");
        process.StartInfo.ArgumentList.Add("/nologo");
        process.StartInfo.ArgumentList.Add("/v:minimal");

        Assert.True(process.Start());
        var outputTask = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        process.WaitForExit();
        var output = (await outputTask).Trim();
        _ = await errorTask;

        Assert.Equal(0, process.ExitCode);
        Assert.Equal(Path.Combine("/tmp/netwasm-sdk-external", "Release", "net10.0", "NetWasm.Sdk.Pack.dll"), output);
    }

    [Fact]
    public void SingleNetWasmTargetMapsTheCanonicalIdentityAndRoutesPack()
    {
        using var project = EvaluationProject.Create("<TargetFramework>netwasm0.1</TargetFramework>");

        Assert.Equal("NetWasm", project.Property("TargetFrameworkIdentifier"));
        Assert.Equal("v0.1", project.Property("TargetFrameworkVersion"));
        Assert.Equal("NetWasm,Version=v0.1", project.Property("TargetFrameworkMoniker"));
        Assert.Equal("NetWasm,Version=v0.1", project.Property("NuGetTargetMoniker"));
        Assert.Equal("true", project.Property("NetWasmSdkCustomProfileEnabled"));
        Assert.EndsWith("Sdk/NuGetBuildTasksPackTargets.targets", project.Property("NuGetBuildTasksPackTargets").Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GenerateNuspec", project.Property("PackDependsOn"));
        Assert.Equal("true", project.Property("NetWasmSdkCustomGenerateNuspecOverride"));
        Assert.Equal("true", project.Property("IsPackable"));
        Assert.Equal("true", project.Property("DisableStandardFrameworkResolution"));
        var releaseVersion = File.ReadAllText(Path.Combine(RepositoryRoot(), "eng/NetWasm.ReleaseVersion.txt")).Trim();
        Assert.Equal(releaseVersion, project.Property("NetWasmSdkPackageVersion"));
        Assert.Equal("false", project.Property("CopyBuildOutputToPublishDirectory"));
        Assert.Equal("false", project.Property("CopyOutputSymbolsToPublishDirectory"));
        Assert.Equal(["custom"], project.Items("NetWasmSdkPackRoute"));
    }

    [Fact]
    public void OuterDualTargetBuildRoutesOnceFromTheDeclaredTargetList()
    {
        using var project = EvaluationProject.Create("<TargetFrameworks>netwasm0.1;net10.0</TargetFrameworks>");

        var profile = project.Item("NetWasmSdkProfile");
        Assert.True(profile.Length == 1, string.Join(",", profile));
        Assert.Equal("netwasm0.1", profile[0].Split('|')[0]);
        Assert.Contains("NetWasm,Version=v0.1", profile[0]);
        Assert.Equal("true", project.Property("NetWasmSdkCustomProfileEnabled"));
        Assert.Equal(["custom"], project.Items("NetWasmSdkPackRoute"));
        Assert.EndsWith("Sdk/NuGetBuildTasksPackTargets.targets", project.Property("NuGetBuildTasksPackTargets").Replace('\\', '/'), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GenerateNuspec", project.Property("PackDependsOn"));
        Assert.Equal("true", project.Property("NetWasmSdkCustomGenerateNuspecOverride"));
        Assert.Equal("true", project.Property("IsPackable"));
    }

    [Fact]
    public void DesktopInnerBuildRetainsStockPackTargetWhenSiblingNetWasmTargetIsDeclared()
    {
        using var project = EvaluationProject.Create(
            "<TargetFrameworks>netwasm0.1;net10.0</TargetFrameworks>",
            "net10.0");

        Assert.Empty(project.Items("NetWasmSdkProfile"));
        Assert.Equal(string.Empty, project.Property("NetWasmSdkCustomProfileEnabled"));
        Assert.EndsWith("NuGet.Build.Tasks.Pack.targets", project.Property("NuGetBuildTasksPackTargets"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(string.Empty, project.Property("NetWasmSdkCustomGenerateNuspecOverride"));
    }

    [Fact]
    public void NetWasmInnerBuildMapsTheCanonicalIdentityIndependentlyOfSiblingTargets()
    {
        using var project = EvaluationProject.Create(
            "<TargetFrameworks>netwasm0.1;net10.0</TargetFrameworks>",
            "netwasm0.1");

        Assert.Single(project.Items("NetWasmSdkProfile"));
        Assert.Equal("NetWasm", project.Property("TargetFrameworkIdentifier"));
        Assert.Equal("v0.1", project.Property("TargetFrameworkVersion"));
        Assert.Equal("NetWasm,Version=v0.1", project.Property("NuGetTargetMoniker"));
        Assert.Equal("true", project.Property("NetWasmSdkCustomProfileEnabled"));
        Assert.Equal("true", project.Property("DisableStandardFrameworkResolution"));
    }

    [Fact]
    public void NetWasmReferenceContractUsesPackageAssetsWithoutManualAssemblyPaths()
    {
        var repositoryRoot = FindRepositoryRoot();
        var tfmProps = File.ReadAllText(Path.Combine(repositoryRoot, "src/NetWasm.Sdk/Sdk/NetWasm.Sdk.Tfm.props"));

        Assert.Contains("<PropertyGroup Condition=\"'$(TargetFramework)' == 'netwasm0.1'\">", tfmProps, StringComparison.Ordinal);
        Assert.Contains("<DisableStandardFrameworkResolution>true</DisableStandardFrameworkResolution>", tfmProps, StringComparison.Ordinal);
        Assert.Contains("<PackageReference Include=\"$(NetWasmRefPackageId)\"", tfmProps, StringComparison.Ordinal);
        Assert.Contains("IncludeAssets=\"compile;analyzers\"", tfmProps, StringComparison.Ordinal);
        Assert.Contains("PrivateAssets=\"all\"", tfmProps, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmRefPackageFolder", tfmProps, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmRefAssemblyPath", tfmProps, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmRefAssemblyDirectory", tfmProps, StringComparison.Ordinal);
        Assert.DoesNotContain("_TargetFrameworkDirectories", tfmProps, StringComparison.Ordinal);
        Assert.DoesNotContain("_FullFrameworkReferenceAssemblyPaths", tfmProps, StringComparison.Ordinal);
        Assert.DoesNotContain("<HintPath>", tfmProps, StringComparison.Ordinal);
    }

    [Fact]
    public void ReferenceContractValidationConsumesResolvedPackageCompileAssets()
    {
        var repositoryRoot = FindRepositoryRoot();
        var sdkTargets = File.ReadAllText(Path.Combine(repositoryRoot, "src/NetWasm.Sdk/Sdk/Sdk.targets"));

        Assert.Contains("DependsOnTargets=\"ResolvePackageAssets\"", sdkTargets, StringComparison.Ordinal);
        Assert.Contains("@(ResolvedCompileFileDefinitions)", sdkTargets, StringComparison.Ordinal);
        Assert.Contains("NuGetPackageId", sdkTargets, StringComparison.Ordinal);
        // NetWasm.Ref's CoreLib under ref/, from its netwasm0.1 or net10.0-netwasm folder.
        Assert.Contains("EndsWith('/NetWasm.CoreLib.dll')", sdkTargets, StringComparison.Ordinal);
        Assert.Contains("Contains('/ref/')", sdkTargets, StringComparison.Ordinal);
        Assert.Contains("Code=\"NWSDK001\"", sdkTargets, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmRefAssemblyPath", sdkTargets, StringComparison.Ordinal);
        Assert.DoesNotContain("<HintPath>", sdkTargets, StringComparison.Ordinal);
    }

    [Fact]
    public void ReferenceContractValidationRejectsMissingOrWrongResolvedCompileAsset()
    {
        var repositoryRoot = FindRepositoryRoot();
        var sdkTargets = File.ReadAllText(Path.Combine(repositoryRoot, "src/NetWasm.Sdk/Sdk/Sdk.targets"));

        Assert.Contains("'@(_NetWasmSdkResolvedReferenceContract)' == ''", sdkTargets, StringComparison.Ordinal);
        Assert.Contains("'$(NetWasmRefPackageId)'", sdkTargets, StringComparison.Ordinal);
        Assert.Contains("EndsWith('/NetWasm.CoreLib.dll')) AND", sdkTargets, StringComparison.Ordinal);
    }

    [Fact]
    public void RawWasmModeSkipsComponentizationWhileRetainingTheSdkRawBuildPipeline()
    {
        var repositoryRoot = FindRepositoryRoot();
        var sdkTargets = File.ReadAllText(Path.Combine(repositoryRoot, "src/NetWasm.Sdk/Sdk/Sdk.targets"));
        var toolchainTargets = File.ReadAllText(Path.Combine(repositoryRoot, "src/NetWasm.Sdk/Sdk/NetWasm.Toolchain.targets"));

        Assert.Contains(
            "<NetWasmRawWasm Condition=\"'$(NetWasmRawWasm)' == ''\">false</NetWasmRawWasm>",
            sdkTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "Condition=\"'$(NetWasmRawWasm)' != 'true' AND '$(NetWasmComponentizeDependsOn)' == ''\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<Target Name=\"NetWasmSdkBuildComponentDeployment\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "DependsOnTargets=\"$(NetWasmComponentizeDependsOn)\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<Target Name=\"NetWasmSdkBuildRawDeployment\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "DependsOnTargets=\"$(NetWasmRawBuildDependsOn)\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "DependsOnTargets=\"NetWasmSdkResolveBuildEnvironment;NetWasmSdkBuildComponentDeployment;NetWasmSdkBuildRawDeployment\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "'launcher-component.mjs'",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "'browser-component-bootstrap.mjs'",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "DependsOnTargets=\"NetWasmSdkResolveBuildEnvironment;$(NetWasmComponentizeDependsOn);$(NetWasmRawBuildDependsOn)\"",
            toolchainTargets,
            StringComparison.Ordinal);
        // A raw deployment reads its imports from the binding manifest the build persisted, so a no-build publish
        // gets them too.
        Assert.Contains(
            "<NetWasmReadRawBindingManifestTask Condition=\"'$(NetWasmRawWasm)' == 'true'\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Include=\"@(_NetWasmRequiredImportModule)\"", toolchainTargets, StringComparison.Ordinal);
        Assert.Contains("NWSDK115", toolchainTargets, StringComparison.Ordinal);
        // WASI 0.3 commands have one world: the WASI 0.2 reactor's HTTP variant is gone.
        Assert.DoesNotContain("async-http-command", toolchainTargets, StringComparison.Ordinal);
        Assert.DoesNotContain("async-command", toolchainTargets, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "@(_NetWasmRequiredImport->'%(Interface)')",
            toolchainTargets,
            StringComparison.Ordinal);
    }

    // NetWasmDebugInfo is on in Debug and off in Release, either way overridable, and the componentize and raw-link
    // tasks receive it with the method symbols and the project directory, from which they write a Debug build's names
    // and DWARF lines.
    [Fact]
    public void DebugInformationDefaultsToDebugAndReachesThePackagingTasks()
    {
        using var debug = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>", configuration: "Debug", includeCompilerTargets: true);
        using var release = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>", includeCompilerTargets: true);
        using var debugOptOut = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmDebugInfo>false</NetWasmDebugInfo>",
            configuration: "Debug", includeCompilerTargets: true);
        using var releaseOptIn = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmDebugInfo>true</NetWasmDebugInfo>",
            includeCompilerTargets: true);

        Assert.Equal(
            ["true", "false", "false", "true"],
            new[] { debug, release, debugOptOut, releaseOptIn }.Select(project => project.Property("NetWasmDebugInfo")));
        Assert.EndsWith(".wasm.method-symbols", debug.Property("NetWasmMethodSymbolsPath"), StringComparison.Ordinal);
        Assert.Equal(string.Empty, release.Property("NetWasmMethodSymbolsPath"));
        var targets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        foreach (var task in new[] { "NetWasmComponentizeTask", "NetWasmLinkRawModuleTask" })
        {
            var element = Assert.Single(targets.Descendants(), candidate => candidate.Name.LocalName == task);
            Assert.Equal("$(NetWasmDebugInfo)", (string?)element.Attribute("DebugInfo"));
            Assert.Equal("$(NetWasmMethodSymbolsPath)", (string?)element.Attribute("MethodSymbolsPath"));
            Assert.Equal("$(MSBuildProjectDirectory)", (string?)element.Attribute("SourceDirectory"));
        }
    }

    // Every project compiles its async methods with Roslyn's runtime-async code generation, added to the project's
    // own features; there is no property to turn it off.
    [Fact]
    public void RuntimeAsyncIsAlwaysOn()
    {
        using var standard = EvaluationProject.Create("<TargetFramework>netwasm0.1</TargetFramework>",
            includeCompilerTargets: true);
        using var withFeatures = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><Features>strict</Features>", includeCompilerTargets: true);

        Assert.Equal(["runtime-async=on"],
            standard.Property("Features").Split(';', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(["strict", "runtime-async=on"],
            withFeatures.Property("Features").Split(';', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void LocalExecutionDefaultsFollowOrdinaryDotNetExpectations()
    {
        var repositoryRoot = FindRepositoryRoot();
        var toolchainTargets = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Sdk/Sdk/NetWasm.Toolchain.targets"));
        var compilerTargets = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));

        Assert.Contains(
            "<NetWasmNetworkPolicy Condition=\"'$(NetWasmNetworkPolicy)' == ''\">allowAll</NetWasmNetworkPolicy>",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<NetWasmRandomness Condition=\"'$(NetWasmRandomness)' == ''\">true</NetWasmRandomness>",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<NetWasmClockGrant Include=\"wall;monotonic\"",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<RunWorkingDirectory Condition=\"'$(OutputType)' == 'Exe' AND '$(RunWorkingDirectory)' == ''\">$(MSBuildProjectDirectory)</RunWorkingDirectory>",
            toolchainTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<NetWasmManagedStackTrace Condition=\"'$(NetWasmManagedStackTrace)' == '' AND '$(Configuration)' == 'Debug'\">true</NetWasmManagedStackTrace>",
            compilerTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<NetWasmManagedStackTrace Condition=\"'$(NetWasmManagedStackTrace)' == ''\">false</NetWasmManagedStackTrace>",
            compilerTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<NetWasmStructuredDiagnostics Condition=\"'$(NetWasmStructuredDiagnostics)' == '' AND '$(Configuration)' == 'Debug'\">true</NetWasmStructuredDiagnostics>",
            compilerTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "<NetWasmStructuredDiagnostics Condition=\"'$(NetWasmStructuredDiagnostics)' == ''\">false</NetWasmStructuredDiagnostics>",
            compilerTargets,
            StringComparison.Ordinal);
        Assert.Contains(
            "NoLogo=\"$(NoLogo)\"",
            compilerTargets,
            StringComparison.Ordinal);

        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            """, includeCompilerTargets: true);
        Assert.Equal("allowAll", project.Property("NetWasmNetworkPolicy"));
        Assert.Equal("true", project.Property("NetWasmRandomness"));
        Assert.Equal("true", project.Property("NetWasmGrantWorkingDirectory"));
        Assert.Equal("true", project.Property("NetWasmGrantTemporaryDirectory"));
        Assert.Equal(project.ProjectDirectory, project.Property("RunWorkingDirectory"));
    }

    // NetWasmTypeNames says which type names the type-symbols sidecar holds (#390). Full, the default in every
    // configuration, and ExceptionTypeNamesOnly write it: the exception types' names, which a host reads once at
    // startup for its crash reports, and with Full every type's. None writes no file, so the build lists no artifact
    // for it, and no deployment lists, prefetches or mounts one. The value reaches nwc by name and the compilation
    // identity, so changing it compiles the program again. These are product decisions: true and false are gone.
    [Theory]
    [InlineData("", "Release", "Full", true)]
    [InlineData("", "Debug", "Full", true)]
    [InlineData("<NetWasmTypeNames>Full</NetWasmTypeNames>", "Release", "Full", true)]
    [InlineData("<NetWasmTypeNames>ExceptionTypeNamesOnly</NetWasmTypeNames>", "Release", "ExceptionTypeNamesOnly", true)]
    [InlineData("<NetWasmTypeNames>ExceptionTypeNamesOnly</NetWasmTypeNames>", "Debug", "ExceptionTypeNamesOnly", true)]
    [InlineData("<NetWasmTypeNames>None</NetWasmTypeNames>", "Release", "None", false)]
    [InlineData("<NetWasmTypeNames>None</NetWasmTypeNames>", "Debug", "None", false)]
    public void TypeNamesDecideWhetherTheTypeSymbolsSidecarIsWritten(
        string property, string configuration, string value, bool written)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <AssemblyName>Names</AssemblyName>
            <DesignTimeBuild>true</DesignTimeBuild>
            {property}
            """,
            configuration: configuration,
            includeCompilerTargets: true,
            probeTargets: "NetWasmWriteCompilationIdentity");

        Assert.Equal(value, project.Property("NetWasmTypeNames"));
        Assert.Contains($"typeNames={value}", project.Items("NetWasmCompilationIdentityLine"));
        if (written)
        {
            Assert.EndsWith("Names.wasm.type-symbols", project.Property("NetWasmTypeSymbolsPath"), StringComparison.Ordinal);
            Assert.Contains("TypeSymbols", project.Items("NetWasmArtifactKind"));
        }
        else
        {
            Assert.Equal("", project.Property("NetWasmTypeSymbolsPath"));
            Assert.DoesNotContain("TypeSymbols", project.Items("NetWasmArtifactKind"));
        }
        Assert.Contains("CoreModule", project.Items("NetWasmArtifactKind"));
    }

    // Only the three names are accepted, spelled exactly, besides the obsolete true and false below: the build stops
    // before it compiles anything (#390).
    [Theory]
    [InlineData("full")]
    [InlineData("None ")]
    [InlineData("ExceptionTypeNames")]
    public void TypeNamesTakeOnlyTheThreeValues(string value)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <NetWasmTypeNames>{value}</NetWasmTypeNames>
            """, includeCompilerTargets: true);

        var (exitCode, output) = project.RunTarget("NetWasmValidateTypeNames");
        Assert.NotEqual(0, exitCode);
        Assert.Contains("NWSDK116", output, StringComparison.Ordinal);
        Assert.Contains("it must be exactly Full, ExceptionTypeNamesOnly or None.", output, StringComparison.Ordinal);
    }

    // true and false, the values before 0.18.0, read as Full and ExceptionTypeNamesOnly with warning NWSDK118, in any
    // case as MSBuild booleans are: NetWasm.TUnit 0.14.2 to 0.17.0 set true, so their test projects keep building. The
    // build then is the one the new value gives, with the type-symbols file that value writes.
    [Theory]
    [InlineData("true", "Full")]
    [InlineData("True", "Full")]
    [InlineData("false", "ExceptionTypeNamesOnly")]
    [InlineData("FALSE", "ExceptionTypeNamesOnly")]
    public void ObsoleteTypeNamesValuesReadAsTheirReplacementWithAWarning(string value, string replacement)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <AssemblyName>Names</AssemblyName>
            <NetWasmTypeNames>{value}</NetWasmTypeNames>
            """, includeCompilerTargets: true);

        Assert.Equal(replacement, project.Property("NetWasmTypeNames"));
        Assert.EndsWith("Names.wasm.type-symbols", project.Property("NetWasmTypeSymbolsPath"), StringComparison.Ordinal);
        var (exitCode, output) = project.RunTarget("NetWasmValidateTypeNames");
        Assert.True(exitCode == 0, output);
        Assert.Contains("warning NWSDK118", output, StringComparison.Ordinal);
        Assert.Contains(
            $"NetWasmTypeNames '{value}' is obsolete and reads as {replacement}; set NetWasmTypeNames to Full, ExceptionTypeNamesOnly or None.",
            output, StringComparison.Ordinal);
        Assert.DoesNotContain("NWSDK116", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Full")]
    [InlineData("ExceptionTypeNamesOnly")]
    [InlineData("None")]
    public void EachTypeNamesValuePassesValidation(string value)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <NetWasmTypeNames>{value}</NetWasmTypeNames>
            """, includeCompilerTargets: true);

        var (exitCode, output) = project.RunTarget("NetWasmValidateTypeNames");
        Assert.True(exitCode == 0, output);
        Assert.DoesNotContain("NWSDK11", output, StringComparison.Ordinal);
    }

    // None writes no sidecar, so a path for one is a contradiction the build names rather than ignores.
    [Fact]
    public void NoTypeNamesRejectAnExplicitTypeSymbolsPath()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <NetWasmTypeNames>None</NetWasmTypeNames>
            <NetWasmTypeSymbolsPath>$(MSBuildProjectDirectory)/names.type-symbols</NetWasmTypeSymbolsPath>
            """, includeCompilerTargets: true);

        var (exitCode, output) = project.RunTarget("NetWasmValidateTypeNames");
        Assert.NotEqual(0, exitCode);
        Assert.Contains("NWSDK117", output, StringComparison.Ordinal);
    }

    // A build with None deletes the type-symbols file an earlier build in the same output wrote, so switching a
    // project from Full to None leaves nothing for a deployment to pick up (#390); a build that writes the file
    // leaves it to the compiler.
    [Theory]
    [InlineData("None", false)]
    [InlineData("ExceptionTypeNamesOnly", true)]
    [InlineData("Full", true)]
    public void AnUnwrittenTypeSymbolsFileFromAnEarlierBuildIsDeleted(string value, bool kept)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <AssemblyName>Names</AssemblyName>
            <OutputPath>$(MSBuildProjectDirectory)/out/</OutputPath>
            <AppendRuntimeIdentifierToOutputPath>false</AppendRuntimeIdentifierToOutputPath>
            <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
            <NetWasmTypeNames>{value}</NetWasmTypeNames>
            """, includeCompilerTargets: true, files: new Dictionary<string, string>
        {
            ["out/Names.wasm.type-symbols"] = "earlier build",
        });
        var earlier = System.IO.Path.Combine(project.ProjectDirectory, "out", "Names.wasm.type-symbols");
        Assert.Equal(earlier, System.IO.Path.GetFullPath(project.Property("_NetWasmDefaultTypeSymbolsPath")));
        Assert.True(File.Exists(earlier));

        var (exitCode, output) = project.RunTarget("NetWasmRemoveUnwrittenSidecars");
        Assert.True(exitCode == 0, output);
        Assert.Equal(kept, File.Exists(earlier));
    }

    [Fact]
    public void SymbolsSidecarsArePublishedForEveryDeploymentMode()
    {
        var repositoryRoot = FindRepositoryRoot();
        var toolchainTargets = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Sdk/Sdk/NetWasm.Toolchain.targets"));
        var compilerTargets = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));

        // Each sidecar sits beside the program under its name, which the program opens (#225).
        foreach (var (role, version) in new[] { ("type-symbols", 2), ("method-symbols", 1) })
        {
            var mediaType = $"application/vnd.netwasm.{role};version={version}";
            Assert.Equal(4, toolchainTargets.Split($"<Role>{role}</Role>", StringSplitOptions.None).Length - 1);
            Assert.Equal(4, toolchainTargets.Split($"<MediaType>{mediaType}</MediaType>",
                StringSplitOptions.None).Length - 1);
            Assert.Equal(4, toolchainTargets.Split($"<RelativePath>$(AssemblyName).wasm.{role}</RelativePath>",
                StringSplitOptions.None).Length - 1);
            Assert.Contains($"<MediaType>{mediaType}</MediaType>", compilerTargets, StringComparison.Ordinal);
            Assert.Contains($"$(OutputPath)$(AssemblyName).wasm.{role}", compilerTargets, StringComparison.Ordinal);
        }

        // A site whose program reads no names itself has the names as JSON in place of the sidecar.
        foreach (var (artifact, host) in new[] { ("Browser", "Command"), ("Worker", "Host") })
        {
            Assert.Contains($"<_NetWasm{artifact}DeploymentArtifact Remove=\"$(NetWasmTypeSymbolsPath)\" />", toolchainTargets, StringComparison.Ordinal);
            Assert.Contains($"<_NetWasm{artifact}DeploymentArtifact Include=\"$(_NetWasm{host}TypeNamesPath)\">", toolchainTargets, StringComparison.Ordinal);
        }

        // Each deployment mode lists the type-symbols file only where the build writes one (#390): with
        // NetWasmTypeNames=None the path is empty, and an item for it would deploy a file that is not there.
        const string listedWhenWritten =
            "Include=\"$(NetWasmTypeSymbolsPath)\" Condition=\"'$(NetWasmTypeSymbolsPath)' != ''\"";
        Assert.Equal(4, toolchainTargets.Split(listedWhenWritten, StringSplitOptions.None).Length - 1);
        Assert.Equal(4, toolchainTargets.Split("Include=\"$(NetWasmTypeSymbolsPath)\"", StringSplitOptions.None).Length - 1);
        Assert.Contains("<NetWasmArtifact " + listedWhenWritten + ">", compilerTargets, StringComparison.Ordinal);
    }

    [Fact]
    public void ExplicitLocalHostPolicyOverridesRemainAvailable()
    {
        using var project = EvaluationProject.Create("""
            <TargetFramework>netwasm0.1</TargetFramework>
            <OutputType>Exe</OutputType>
            <NetWasmNetworkPolicy>denyAll</NetWasmNetworkPolicy>
            <NetWasmRandomness>false</NetWasmRandomness>
            <NetWasmGrantWorkingDirectory>false</NetWasmGrantWorkingDirectory>
            <NetWasmGrantTemporaryDirectory>false</NetWasmGrantTemporaryDirectory>
            <RunWorkingDirectory>/deployment/work</RunWorkingDirectory>
            """);

        Assert.Equal("denyAll", project.Property("NetWasmNetworkPolicy"));
        Assert.Equal("false", project.Property("NetWasmRandomness"));
        Assert.Equal("false", project.Property("NetWasmGrantWorkingDirectory"));
        Assert.Equal("false", project.Property("NetWasmGrantTemporaryDirectory"));
        Assert.Equal("/deployment/work", project.Property("RunWorkingDirectory"));
    }

    [Fact]
    public void ManagedStackTraceDefaultsFollowConfigurationAndAllowExplicitOverrides()
    {
        using var debug = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            configuration: "Debug",
            includeCompilerTargets: true);
        using var release = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            includeCompilerTargets: true);
        using var debugOptOut = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmManagedStackTrace>false</NetWasmManagedStackTrace>",
            configuration: "Debug",
            includeCompilerTargets: true);
        using var releaseOptIn = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmManagedStackTrace>true</NetWasmManagedStackTrace>",
            includeCompilerTargets: true);

        Assert.Equal("true", debug.Property("NetWasmManagedStackTrace"));
        Assert.Equal("false", release.Property("NetWasmManagedStackTrace"));
        Assert.Equal("false", debugOptOut.Property("NetWasmManagedStackTrace"));
        Assert.Equal("true", releaseOptIn.Property("NetWasmManagedStackTrace"));
    }

    [Fact]
    public void StructuredDiagnosticsDefaultToDebugAndAllowExplicitOverrides()
    {
        using var debug = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            configuration: "Debug",
            includeCompilerTargets: true);
        using var release = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            includeCompilerTargets: true);
        using var debugOptOut = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmStructuredDiagnostics>false</NetWasmStructuredDiagnostics>",
            configuration: "Debug",
            includeCompilerTargets: true);
        using var releaseOptIn = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmStructuredDiagnostics>true</NetWasmStructuredDiagnostics>",
            includeCompilerTargets: true);

        Assert.Equal("true", debug.Property("NetWasmStructuredDiagnostics"));
        Assert.Equal("false", release.Property("NetWasmStructuredDiagnostics"));
        Assert.Equal("false", debugOptOut.Property("NetWasmStructuredDiagnostics"));
        Assert.Equal("true", releaseOptIn.Property("NetWasmStructuredDiagnostics"));
        Assert.Equal(
            "netwasm:component/diagnostic-command@1.0.0",
            debug.Property("NetWasmWorld"));
        Assert.Equal("command", release.Property("NetWasmWorld"));
    }

    // The toolchain has one WIT package with the diagnostic command and one with the command and service worlds.
    [Theory]
    [InlineData("Component", "<NetWasmWorld>service</NetWasmWorld>", "command.wit.wasm")]
    [InlineData("Exe", "<NetWasmWorld>command</NetWasmWorld>", "command.wit.wasm")]
    [InlineData("Exe", "<NetWasmWorld>netwasm:component/diagnostic-command@1.0.0</NetWasmWorld>", "diagnostic-command.wit.wasm")]
    [InlineData("Exe", "", "diagnostic-command.wit.wasm")]
    public void DebugBuildReadsTheWitPackageThatHoldsItsWorld(string outputType, string world, string package)
    {
        using var project = EvaluationProject.Create(
            $"""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>{outputType}</OutputType>
            <NetWasmToolchainPackageRoot>$(MSBuildProjectDirectory)/toolchain</NetWasmToolchainPackageRoot>
            {world}
            """,
            configuration: "Debug",
            files: new Dictionary<string, string>
            {
                ["toolchain/tools/wit-packages/command.wit.wasm"] = "package",
                ["toolchain/tools/wit-packages/diagnostic-command.wit.wasm"] = "package",
            });

        Assert.Equal("true", project.Property("NetWasmStructuredDiagnostics"));
        Assert.Equal(package, Path.GetFileName(project.Property("NetWasmWitPath")));
    }

    // net10.0-netwasm and net11.0-netwasm are .NET's own target frameworks on the netwasm platform: NuGet sees .NETCoreApp
    // 10.0 or 11.0 with platform netwasm 1.0, and the build compiles against NetWasm's framework, not
    // Microsoft.NETCore.App, as a netwasm0.1 build does. A dual-target library's desktop build stays one.
    [Theory]
    [InlineData("net10.0", "v10.0")]
    [InlineData("net11.0", "v11.0")]
    public void PlatformTargetFrameworkIsANetWasmGuestBuild(string framework, string version)
    {
        using var project = EvaluationProject.Create($"<TargetFramework>{framework}-netwasm</TargetFramework>");
        Assert.Equal("true", project.Property("NetWasmGuestFramework"));
        Assert.Equal(".NETCoreApp", project.Property("TargetFrameworkIdentifier"));
        Assert.Equal("netwasm", project.Property("TargetPlatformIdentifier"));
        Assert.Equal("1.0", project.Property("TargetPlatformVersion"));
        Assert.Equal($".NETCoreApp,Version={version}", project.Property("NuGetTargetMoniker"));
        Assert.Equal("true", project.Property("DisableImplicitFrameworkReferences"));
        Assert.Equal("false", project.Property("UseAppHost"));
        // No .NET host file reaches a build or a deployment (a netwasm0.1 build never wrote one).
        Assert.Equal("false", project.Property("GenerateDependencyFile"));
        Assert.Equal("false", project.Property("GenerateRuntimeConfigurationFiles"));
        Assert.Contains("NETWASM", project.Property("DefineConstants").Split(';'));
        Assert.Equal("wasm32", project.Property("NetWasmTarget"));

        // dotnet run starts NetWasm's launcher on Node, not the dotnet exec Microsoft.NET.Sdk picks for .NETCoreApp.
        using var executable = EvaluationProject.Create(
            $"<TargetFramework>{framework}-netwasm</TargetFramework><OutputType>Exe</OutputType>");
        Assert.NotEqual("dotnet", executable.Property("RunCommand"));
        Assert.Contains("--netwasm-execution", executable.Property("RunArguments"), StringComparison.Ordinal);
        Assert.DoesNotContain("exec ", executable.Property("RunArguments"), StringComparison.Ordinal);

        using var desktop = EvaluationProject.Create(
            $"<TargetFrameworks>{framework}-netwasm;{framework}</TargetFrameworks>", framework);
        Assert.Equal("", desktop.Property("NetWasmGuestFramework"));
        Assert.Equal("", desktop.Property("TargetPlatformIdentifier"));
        Assert.Equal("", desktop.Property("DisableImplicitFrameworkReferences"));
        Assert.Equal("true", desktop.Property("GenerateDependencyFile"));
    }

    [Fact]
    public void DebugBuildsDefaultToO0UnlessALevelIsSet()
    {
        using var debug = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            configuration: "Debug",
            includeCompilerTargets: true);
        using var debugOz = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmOptimization>Oz</NetWasmOptimization>",
            configuration: "Debug",
            includeCompilerTargets: true);
        using var release = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            includeCompilerTargets: true);

        Assert.Equal("O0", debug.Property("NetWasmOptimization"));
        Assert.Equal("O0", debug.Property("_NetWasmCanonicalOptimization"));
        Assert.Equal("Oz", debugOz.Property("NetWasmOptimization"));
        Assert.Equal("Oz", release.Property("NetWasmOptimization"));
    }

    [Fact]
    public void FinalWasmOptimizationDefaultsToOzAndAllowsExplicitNone()
    {
        using var defaultPolicy = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            includeCompilerTargets: true);
        using var noFinalOptimization = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmOptimization>None</NetWasmOptimization>",
            includeCompilerTargets: true);
        using var explicitOz = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework><NetWasmOptimization>Oz</NetWasmOptimization>",
            includeCompilerTargets: true);

        Assert.Equal("Oz", defaultPolicy.Property("NetWasmOptimization"));
        Assert.Equal("None", noFinalOptimization.Property("NetWasmOptimization"));
        Assert.Equal("Oz", explicitOz.Property("_NetWasmCanonicalOptimization"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedInliningHints"));
        // wasm-opt runs each preset once unless a project converges it.
        Assert.Equal("false", defaultPolicy.Property("NetWasmOptimizerConverge"));
        // Whether similar functions are merged is the optimization level's choice unless a project makes it.
        Assert.Empty(defaultPolicy.Property("NetWasmOptimizerMergeSimilarFunctions"));
        // Relaxed SIMD changes which engines run the program, so a project asks for it.
        Assert.Equal("false", defaultPolicy.Property("NetWasmRelaxedSimd"));
        Assert.Equal("Auto", defaultPolicy.Property(
            "NetWasmManagedLoopInvariantFieldHoisting"));
        Assert.Equal("Auto", defaultPolicy.Property(
            "NetWasmManagedStaticDataViewElimination"));
        Assert.Equal("Auto", defaultPolicy.Property(
            "NetWasmManagedBranchPrefixDuplication"));
        Assert.Equal("Auto", defaultPolicy.Property(
            "NetWasmManagedScalarCallPreservation"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedArrayBoundsCheckElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedLoopUnrolling"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedConstantArgumentPropagation"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedStaticArrayPopulationElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedConstantCallFolding"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedSwitchBitTests"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedKnownArgumentSpecialization"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedDeadLoopDeletion"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedTailRecursionElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedDeadValueElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedStaticPreinitialization"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedConstantMathFolding"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedConditionalLoopVectorization"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedUntakenBranchElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmStartupSnapshot"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedDevirtualization"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedAllocationElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedLoopRotation"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedArrayStoreCheckElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedDispatcherElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedEmptyFinallyRemoval"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedStructScalarReplacement"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedAllocationScalarReplacement"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedIdempotentLoopCollapse"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedLoopStoreForwarding"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedArrayLoopIdioms"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedLoopVectorization"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedPureCallReuse"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedFieldLoadReuse"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedConditionalStoreMerging"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedInlineArrayData"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedQuotientReuse"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedIntegerCheckElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedLoopInvariantExpressionHoisting"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedMulticastInlineDispatch"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedNewObjectNullCheckElimination"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedLoopStrengthReduction"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedRangeBranchFolding"));
        Assert.Equal("Auto", defaultPolicy.Property("NetWasmManagedUnwrittenStaticFieldFolding"));
    }

    [Theory]
    [InlineData("IgnoreAggressive")]
    [InlineData("Preserve")]
    public void RetainsExplicitManagedInliningHints(string hints)
    {
        using var project = EvaluationProject.Create(
            $"<TargetFramework>netwasm0.1</TargetFramework><NetWasmManagedInliningHints>{hints}</NetWasmManagedInliningHints>",
            includeCompilerTargets: true);
        Assert.Equal(hints, project.Property("NetWasmManagedInliningHints"));
    }

    [Theory]
    [InlineData("NetWasmManagedArrayBoundsCheckElimination")]
    [InlineData("NetWasmManagedLoopUnrolling")]
    [InlineData("NetWasmManagedConstantArgumentPropagation")]
    [InlineData("NetWasmManagedStaticArrayPopulationElimination")]
    [InlineData("NetWasmManagedConstantCallFolding")]
    [InlineData("NetWasmManagedSwitchBitTests")]
    [InlineData("NetWasmManagedKnownArgumentSpecialization")]
    [InlineData("NetWasmManagedDeadLoopDeletion")]
    [InlineData("NetWasmManagedTailRecursionElimination")]
    [InlineData("NetWasmManagedDeadValueElimination")]
    [InlineData("NetWasmManagedStaticPreinitialization")]
    [InlineData("NetWasmManagedConstantMathFolding")]
    [InlineData("NetWasmManagedConditionalLoopVectorization")]
    [InlineData("NetWasmManagedUntakenBranchElimination")]
    [InlineData("NetWasmStartupSnapshot")]
    [InlineData("NetWasmManagedDevirtualization")]
    [InlineData("NetWasmManagedAllocationElimination")]
    [InlineData("NetWasmManagedLoopRotation")]
    [InlineData("NetWasmManagedArrayStoreCheckElimination")]
    [InlineData("NetWasmManagedDispatcherElimination")]
    [InlineData("NetWasmManagedEmptyFinallyRemoval")]
    [InlineData("NetWasmManagedStructScalarReplacement")]
    [InlineData("NetWasmManagedAllocationScalarReplacement")]
    [InlineData("NetWasmManagedIdempotentLoopCollapse")]
    [InlineData("NetWasmManagedLoopStoreForwarding")]
    [InlineData("NetWasmManagedArrayLoopIdioms")]
    [InlineData("NetWasmManagedLoopVectorization")]
    [InlineData("NetWasmManagedPureCallReuse")]
    [InlineData("NetWasmManagedFieldLoadReuse")]
    [InlineData("NetWasmManagedConditionalStoreMerging")]
    [InlineData("NetWasmManagedInlineArrayData")]
    [InlineData("NetWasmManagedQuotientReuse")]
    [InlineData("NetWasmManagedIntegerCheckElimination")]
    [InlineData("NetWasmManagedLoopInvariantExpressionHoisting")]
    [InlineData("NetWasmManagedMulticastInlineDispatch")]
    [InlineData("NetWasmManagedNewObjectNullCheckElimination")]
    [InlineData("NetWasmManagedLoopStrengthReduction")]
    [InlineData("NetWasmManagedRangeBranchFolding")]
    [InlineData("NetWasmManagedUnwrittenStaticFieldFolding")]
    public void PreservesExplicitCompilerReductionSelections(string property)
    {
        using var project = EvaluationProject.Create(
            $"<TargetFramework>netwasm0.1</TargetFramework><{property}>Disabled</{property}>",
            includeCompilerTargets: true);
        Assert.Equal("Disabled", project.Property(property));
    }

    [Fact]
    public void PackagingIncrementalBoundaryTracksEveryExternalToolAndOptionIdentity()
    {
        var targetNamespace = XNamespace.Get(
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var targets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(),
            "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));

        var identity = Assert.Single(targets.Descendants(
            targetNamespace + "Target"), target =>
            (string?)target.Attribute("Name") == "NetWasmWritePackagingIdentity");
        var identityContract = identity.ToString(SaveOptions.DisableFormatting);
        var frontendIdentity = Assert.Single(targets.Descendants(targetNamespace + "Target"), target =>
            (string?)target.Attribute("Name") == "NetWasmWriteCompilationIdentity");
        var frontendIdentityContract = frontendIdentity.ToString(
            SaveOptions.DisableFormatting);
        Assert.DoesNotContain("NetWasmManagedInliningHints", frontendIdentityContract,
            StringComparison.Ordinal);
        // Structured diagnostics adds a runtime feature to the core module, so
        // switching it must recompile rather than reuse the previous module.
        foreach (var value in new[]
                 {
                     "$(_NetWasmCanonicalOptimization)",
                     "$(NetWasmStructuredDiagnostics)",
                     "$(NetWasmManagedLoopInvariantFieldHoisting)",
                     "$(NetWasmManagedStaticDataViewElimination)",
                     "$(NetWasmManagedBranchPrefixDuplication)",
                     "$(NetWasmManagedScalarCallPreservation)",
                     "$(NetWasmManagedArrayBoundsCheckElimination)",
                     "$(NetWasmManagedLoopUnrolling)",
                     "$(NetWasmManagedConstantArgumentPropagation)",
                     "$(NetWasmManagedStaticArrayPopulationElimination)",
                     "$(NetWasmManagedConstantCallFolding)",
                     "$(NetWasmManagedSwitchBitTests)",
                     "$(NetWasmManagedKnownArgumentSpecialization)",
                     "$(NetWasmManagedDeadLoopDeletion)",
                     "$(NetWasmManagedTailRecursionElimination)",
                     "$(NetWasmManagedDeadValueElimination)",
                     "$(NetWasmManagedStaticPreinitialization)",
                     "$(NetWasmManagedConstantMathFolding)",
                     "$(NetWasmManagedConditionalLoopVectorization)",
                     "$(NetWasmManagedUntakenBranchElimination)",
                     "$(NetWasmStartupSnapshot)",
                     "$(NetWasmManagedDevirtualization)",
                     "$(NetWasmManagedAllocationElimination)",
                     "$(NetWasmManagedLoopRotation)",
                     "$(NetWasmManagedArrayStoreCheckElimination)",
                     "$(NetWasmManagedDispatcherElimination)",
                     "$(NetWasmManagedEmptyFinallyRemoval)",
                     "$(NetWasmManagedStructScalarReplacement)",
                     "$(NetWasmManagedAllocationScalarReplacement)",
                     "$(NetWasmManagedIdempotentLoopCollapse)",
                     "$(NetWasmManagedLoopStoreForwarding)",
                     "$(NetWasmManagedArrayLoopIdioms)",
                     "$(NetWasmManagedLoopVectorization)",
                     "$(NetWasmManagedPureCallReuse)",
                     "$(NetWasmManagedFieldLoadReuse)",
                     "$(NetWasmManagedConditionalStoreMerging)",
                     "$(NetWasmManagedInlineArrayData)",
                     "$(NetWasmManagedQuotientReuse)",
                     "$(NetWasmManagedIntegerCheckElimination)",
                     "$(NetWasmManagedLoopInvariantExpressionHoisting)",
                     "$(NetWasmManagedMulticastInlineDispatch)",
                     "$(NetWasmManagedNewObjectNullCheckElimination)",
                     "$(NetWasmManagedLoopStrengthReduction)",
                     "$(NetWasmManagedRangeBranchFolding)",
                     "$(NetWasmManagedUnwrittenStaticFieldFolding)",
                 })
        {
            Assert.Contains(value, frontendIdentityContract, StringComparison.Ordinal);
        }
        var compilation = Assert.Single(targets.Descendants(
            targetNamespace + "NetWasmCompileTask"));
        Assert.Equal(
            "$(NetWasmManagedLoopInvariantFieldHoisting)",
            (string?)compilation.Attribute("ManagedLoopInvariantFieldHoisting"));
        Assert.Equal(
            "$(NetWasmManagedStaticDataViewElimination)",
            (string?)compilation.Attribute("ManagedStaticDataViewElimination"));
        Assert.Equal(
            "$(NetWasmManagedBranchPrefixDuplication)",
            (string?)compilation.Attribute("ManagedBranchPrefixDuplication"));
        Assert.Equal(
            "$(NetWasmManagedScalarCallPreservation)",
            (string?)compilation.Attribute("ManagedScalarCallPreservation"));
        Assert.Equal("$(NetWasmManagedArrayBoundsCheckElimination)", (string?)compilation.Attribute("ManagedArrayBoundsCheckElimination"));
        Assert.Equal("$(NetWasmManagedLoopUnrolling)", (string?)compilation.Attribute("ManagedLoopUnrolling"));
        Assert.Equal("$(NetWasmManagedConstantArgumentPropagation)", (string?)compilation.Attribute("ManagedConstantArgumentPropagation"));
        Assert.Equal("$(NetWasmManagedStaticArrayPopulationElimination)", (string?)compilation.Attribute("ManagedStaticArrayPopulationElimination"));
        Assert.Equal("$(NetWasmManagedConstantCallFolding)", (string?)compilation.Attribute("ManagedConstantCallFolding"));
        Assert.Equal("$(NetWasmManagedSwitchBitTests)", (string?)compilation.Attribute("ManagedSwitchBitTests"));
        Assert.Equal("$(NetWasmManagedKnownArgumentSpecialization)", (string?)compilation.Attribute("ManagedKnownArgumentSpecialization"));
        Assert.Equal("$(NetWasmManagedDeadLoopDeletion)", (string?)compilation.Attribute("ManagedDeadLoopDeletion"));
        Assert.Equal("$(NetWasmManagedTailRecursionElimination)", (string?)compilation.Attribute("ManagedTailRecursionElimination"));
        Assert.Equal("$(NetWasmManagedDeadValueElimination)", (string?)compilation.Attribute("ManagedDeadValueElimination"));
        Assert.Equal("$(NetWasmManagedStaticPreinitialization)", (string?)compilation.Attribute("ManagedStaticPreinitialization"));
        Assert.Equal("$(NetWasmManagedConstantMathFolding)", (string?)compilation.Attribute("ManagedConstantMathFolding"));
        Assert.Equal("$(NetWasmManagedConditionalLoopVectorization)", (string?)compilation.Attribute("ManagedConditionalLoopVectorization"));
        Assert.Equal("$(NetWasmManagedUntakenBranchElimination)", (string?)compilation.Attribute("ManagedUntakenBranchElimination"));
        Assert.Equal("$(NetWasmStartupSnapshot)", (string?)compilation.Attribute("StartupSnapshot"));
        Assert.Equal("$(NetWasmManagedDevirtualization)", (string?)compilation.Attribute("ManagedDevirtualization"));
        Assert.Equal("$(NetWasmManagedAllocationElimination)", (string?)compilation.Attribute("ManagedAllocationElimination"));
        Assert.Equal("$(NetWasmManagedLoopRotation)", (string?)compilation.Attribute("ManagedLoopRotation"));
        Assert.Equal("$(NetWasmManagedArrayStoreCheckElimination)", (string?)compilation.Attribute("ManagedArrayStoreCheckElimination"));
        Assert.Equal("$(NetWasmManagedDispatcherElimination)", (string?)compilation.Attribute("ManagedDispatcherElimination"));
        Assert.Equal("$(NetWasmManagedEmptyFinallyRemoval)", (string?)compilation.Attribute("ManagedEmptyFinallyRemoval"));
        Assert.Equal("$(NetWasmManagedStructScalarReplacement)", (string?)compilation.Attribute("ManagedStructScalarReplacement"));
        Assert.Equal("$(NetWasmManagedAllocationScalarReplacement)", (string?)compilation.Attribute("ManagedAllocationScalarReplacement"));
        Assert.Equal("$(NetWasmManagedIdempotentLoopCollapse)", (string?)compilation.Attribute("ManagedIdempotentLoopCollapse"));
        Assert.Equal("$(NetWasmManagedLoopStoreForwarding)", (string?)compilation.Attribute("ManagedLoopStoreForwarding"));
        Assert.Equal("$(NetWasmManagedArrayLoopIdioms)", (string?)compilation.Attribute("ManagedArrayLoopIdioms"));
        Assert.Equal("$(NetWasmManagedLoopVectorization)", (string?)compilation.Attribute("ManagedLoopVectorization"));
        Assert.Equal("$(NetWasmManagedPureCallReuse)", (string?)compilation.Attribute("ManagedPureCallReuse"));
        Assert.Equal("$(NetWasmManagedFieldLoadReuse)", (string?)compilation.Attribute("ManagedFieldLoadReuse"));
        Assert.Equal("$(NetWasmManagedConditionalStoreMerging)", (string?)compilation.Attribute("ManagedConditionalStoreMerging"));
        Assert.Equal("$(NetWasmManagedInlineArrayData)", (string?)compilation.Attribute("ManagedInlineArrayData"));
        Assert.Equal("$(NetWasmManagedQuotientReuse)", (string?)compilation.Attribute("ManagedQuotientReuse"));
        Assert.Equal("$(NetWasmManagedIntegerCheckElimination)", (string?)compilation.Attribute("ManagedIntegerCheckElimination"));
        Assert.Equal("$(NetWasmManagedLoopInvariantExpressionHoisting)",
            (string?)compilation.Attribute("ManagedLoopInvariantExpressionHoisting"));
        Assert.Equal("$(NetWasmManagedMulticastInlineDispatch)",
            (string?)compilation.Attribute("ManagedMulticastInlineDispatch"));
        Assert.Equal("$(NetWasmManagedNewObjectNullCheckElimination)",
            (string?)compilation.Attribute("ManagedNewObjectNullCheckElimination"));
        Assert.Equal("$(NetWasmManagedLoopStrengthReduction)",
            (string?)compilation.Attribute("ManagedLoopStrengthReduction"));
        Assert.Equal("$(NetWasmManagedRangeBranchFolding)",
            (string?)compilation.Attribute("ManagedRangeBranchFolding"));
        Assert.Equal("$(NetWasmMaxCpuCount)", (string?)compilation.Attribute("MaxCpuCount"));
        Assert.Equal("$(NetWasmManagedUnwrittenStaticFieldFolding)",
            (string?)compilation.Attribute("ManagedUnwrittenStaticFieldFolding"));
        foreach (var value in new[]
                 {
                     "$(_NetWasmCanonicalOptimization)",
                     "packagingPolicyRevision=4",
                     "$(NetWasmManagedInliningHints)",
                     "$(NetWasmOptimizerConverge)",
                     "$(NetWasmOptimizerMergeSimilarFunctions)",
                     "$(NetWasmOptimizerLowMemoryUnused)",
                     "relaxedSimd=true",
                     "$(NetWasmTarget)",
                     "$(NetWasmWorld)",
                     "$(_NetWasmComponentWitPath)",
                     "$(NetWasmApplicationWorld)",
                     "$(NetWasmJcoVersion)",
                     "$(NetWasmPreview3ShimVersion)",
                     "$(NetWasmNodePath)",
                     "$(NetWasmWasmToolsCommandPath)",
                     "$(NetWasmWasmToolsModulePath)",
                     "$(NetWasmBinaryenWasmOptPath)",
                     "$(NetWasmBinaryenWasmMergePath)",
                     "$(NetWasmBinaryenWasmCtorEvalPath)",
                     "%(NetWasmComponentRuntime.FullPath)",
                     "%(NetWasmComponentWitVariant.FullPath)",
                 })
        {
            Assert.Contains(value, identityContract, StringComparison.Ordinal);
        }

        foreach (var targetName in new[]
                 {
                     "NetWasmCompilerTasksComponentize",
                     "NetWasmCompilerTasksLinkRawModule",
                 })
        {
            var packaging = Assert.Single(targets.Descendants(
                targetNamespace + "Target"), target =>
                (string?)target.Attribute("Name") == targetName);
            var inputs = (string?)packaging.Attribute("Inputs");
            Assert.Contains("$(NetWasmNodePath)", inputs, StringComparison.Ordinal);
            Assert.Contains("$(NetWasmWasmToolsCommandPath)", inputs, StringComparison.Ordinal);
            Assert.Contains("$(NetWasmWasmToolsModulePath)", inputs, StringComparison.Ordinal);
            Assert.Contains("$(NetWasmBinaryenWasmOptPath)", inputs, StringComparison.Ordinal);
            Assert.Contains("$(NetWasmBinaryenWasmMergePath)", inputs, StringComparison.Ordinal);
            Assert.Contains("$(NetWasmBinaryenWasmCtorEvalPath)", inputs, StringComparison.Ordinal);
            Assert.Contains("$(NetWasmPackagingIdentityPath)", inputs, StringComparison.Ordinal);
            var task = Assert.Single(packaging.Elements(), element => element.Name.LocalName is
                "NetWasmComponentizeTask" or "NetWasmLinkRawModuleTask");
            Assert.Equal("$(NetWasmManagedInliningHints)", (string?)task.Attribute("ManagedInliningHints"));
        }
    }

    [Fact]
    public void InnerCollectionReturnsTheEvaluatedPackageReferenceContract()
    {
        using var project = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            "netwasm0.1",
            includePackageReference: true);

        Assert.Contains(
            "Example.Package|netwasm0.1|NetWasm,Version=v0.1|[1.0.0]|compile|runtime|all",
            project.Items("NetWasmSdkInnerPackageDependency"));
        Assert.Contains(
            $"NetWasm.Ref|netwasm0.1|NetWasm,Version=v0.1|{project.Property("NetWasmRefPackageVersion")}|compile;analyzers|none|all",
            project.Items("NetWasmSdkInnerPackageDependency"));
    }

    // A netwasm0.1 build references NetWasm.App's two packs privately, at the SDK's version: the reference
    // pack for C# (compile assets and its generators) and the implementations for the NetWasm compiler.
    // DisableImplicitNetWasmAppReference compiles against CoreLib alone.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReferencesNetWasmAppUnlessDisabled(bool disabled)
    {
        using var project = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>" +
            (disabled ? "<DisableImplicitNetWasmAppReference>true</DisableImplicitNetWasmAppReference>" : ""),
            "netwasm0.1",
            includePackageReference: true);
        var references = project.Items("NetWasmSdkInnerPackageDependency");
        var appRef = $"NetWasm.App.Ref|netwasm0.1|NetWasm,Version=v0.1|{project.Property("NetWasmAppRefPackageVersion")}|compile;analyzers|none|all";
        var appRuntime = $"NetWasm.App.Runtime|netwasm0.1|NetWasm,Version=v0.1|{project.Property("NetWasmAppRuntimePackageVersion")}|all|none|all";

        Assert.Equal(project.Property("NetWasmRefPackageVersion"), project.Property("NetWasmAppRefPackageVersion"));
        Assert.Equal(project.Property("NetWasmRefPackageVersion"), project.Property("NetWasmAppRuntimePackageVersion"));
        Assert.Equal(!disabled, references.Contains(appRef));
        Assert.Equal(!disabled, references.Contains(appRuntime));
        Assert.Contains(
            $"NetWasm.Ref|netwasm0.1|NetWasm,Version=v0.1|{project.Property("NetWasmRefPackageVersion")}|compile;analyzers|none|all",
            references);
    }

    // A netwasm0.1 restore prunes the packages NetWasm.App provides, as the .NET SDK prunes those the shared
    // framework provides: Microsoft's, up to the version Microsoft.NETCore.App.Ref 11.0.1 lists, for its libraries and
    // its framework facades, and the retired NetWasm.System.* in-box packages. Compiling against CoreLib alone prunes
    // nothing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PrunesThePackagesNetWasmAppProvides(bool disabled)
    {
        using var project = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>" +
            (disabled ? "<DisableImplicitNetWasmAppReference>true</DisableImplicitNetWasmAppReference>" : ""),
            "netwasm0.1");
        var pruned = project.Items("PrunePackageReference");

        Assert.Equal(!disabled, pruned.Contains("System.Text.Json|11.0.1"));
        Assert.Equal(!disabled, pruned.Contains("System.Collections|4.3.0"));
        Assert.Equal(!disabled, pruned.Contains("NetWasm.System.Linq|" + project.Property("NetWasmSdkPackageVersion")));
        Assert.Equal(!disabled, pruned.Contains("System.Buffers|5.0.0"));
        Assert.Equal(!disabled, pruned.Contains("System.Runtime|4.3.1"));
        Assert.Equal(!disabled, pruned.Contains("System.Threading.Channels|11.0.1"));
        Assert.Equal(!disabled, pruned.Contains("System.Threading.Tasks.Dataflow|11.0.1"));
        Assert.Equal(!disabled, pruned.Contains("System.Formats.Tar|11.0.1"));
        Assert.Equal(!disabled, pruned.Contains("System.Net.ServerSentEvents|11.0.1"));
        Assert.Equal(!disabled, pruned.Contains("System.Text.Encoding.CodePages|11.0.1"));
        Assert.DoesNotContain(pruned, item => item.StartsWith("System.Drawing.Common|", StringComparison.Ordinal));
        if (!disabled)
        {
            Assert.Equal("true", project.Property("RestoreEnablePackagePruning"));
            Assert.Equal(131, pruned.Count(item => item.StartsWith("System.", StringComparison.Ordinal) ||
                item.StartsWith("NetWasm.System.", StringComparison.Ordinal)));
        }
    }

    // Every optimization preset takes the LINQ iterators desktop .NET uses by default, so a query behaves the same at all of
    // them, and a project's own setting wins.
    [Theory]
    [InlineData("", "false", "Debug")]
    [InlineData("", "false")]
    [InlineData("<NetWasmOptimization>Oz</NetWasmOptimization>", "false", "Debug")]
    [InlineData("<NetWasmOptimization>Oz</NetWasmOptimization>", "false")]
    [InlineData("<NetWasmOptimization>Os</NetWasmOptimization>", "false")]
    [InlineData("<NetWasmOptimization>None</NetWasmOptimization>", "false")]
    [InlineData("<NetWasmOptimization>O0</NetWasmOptimization>", "false")]
    [InlineData("<NetWasmOptimization>O1</NetWasmOptimization>", "false")]
    [InlineData("<NetWasmOptimization>O2</NetWasmOptimization>", "false")]
    [InlineData("<NetWasmOptimization>O3</NetWasmOptimization>", "false")]
    [InlineData("<NetWasmOptimization>O3</NetWasmOptimization><UseSizeOptimizedLinq>true</UseSizeOptimizedLinq>", "true")]
    [InlineData("<NetWasmOptimization>O0</NetWasmOptimization><UseSizeOptimizedLinq>true</UseSizeOptimizedLinq>", "true")]
    public void LinqIsDesktopsDefaultAtEveryOptimizationPreset(string properties, string expected, string configuration = "Release")
    {
        using var project = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>" + properties,
            "netwasm0.1",
            configuration: configuration);

        Assert.Equal(expected, project.Property("UseSizeOptimizedLinq"));
    }

    // dotnet watch would wait for the program to connect to it as a .NET process does, and ask before each restart. For a
    // project of .NET 11 and later it waits unless both properties are false, and a Debug build of the .NET SDK makes the
    // second one true. No other build says anything of them, and a project's own setting wins.
    [Theory]
    [InlineData("net10.0-netwasm", "", "/sdk/DotnetTools/dotnet-watch/11.0.101/tools/net11.0/any/../../../../../../MSBuild.dll", "false", "false", "true")]
    [InlineData("net11.0-netwasm", "", "/sdk/DotnetTools/dotnet-watch/11.0.101/tools/net11.0/any/../../../../../../MSBuild.dll", "false", "false", "true")]
    [InlineData("net11.0-netwasm", "<HotReloadAutoRestart>false</HotReloadAutoRestart><StartupHookSupport>true</StartupHookSupport>" +
        "<EnableHotReloadInRuntimeConfigDevFile>true</EnableHotReloadInRuntimeConfigDevFile>", "/sdk/dotnet-watch/MSBuild.dll", "true", "true", "false")]
    [InlineData("net10.0-netwasm", "", "/sdk/MSBuild.dll", "", "", "")]
    [InlineData("net11.0-netwasm", "", "", "", "", "")]
    public void AWatchedProjectIsBuiltAndRunAgainAfterEachEdit(
        string framework, string properties, string msbuild, string startupHooks, string runtimeHotReload, string restarts)
    {
        using var project = EvaluationProject.Create(
            $"<TargetFramework>{framework}</TargetFramework>" + properties, framework,
            configuration: msbuild.Contains("dotnet-watch", StringComparison.Ordinal) ? "Debug" : "Release",
            globalProperty: "_NetWasmMSBuildPath=" + msbuild);

        Assert.Equal(startupHooks, project.Property("StartupHookSupport"));
        Assert.Equal(runtimeHotReload, project.Property("EnableHotReloadInRuntimeConfigDevFile"));
        Assert.Equal(restarts, project.Property("HotReloadAutoRestart"));
    }

    // Without hot reload dotnet watch ends with an error if a file that it is to watch has no folder. It asks for the files before the
    // first build, and for those of each framework. The target is the one of dotnet watch that lists them.
    [Theory]
    [InlineData("net10.0-netwasm", true)]
    [InlineData("net11.0-netwasm", true)]
    [InlineData("net10.0", false)]
    public void TheFileThatAsksDotnetWatchForABuildHasAFolderBeforeTheFirstBuild(string framework, bool isOurs)
    {
        using var project = EvaluationProject.Create(
            $"<TargetFramework>{framework}</TargetFramework></PropertyGroup><Target Name=\"_CoreCollectWatchItems\" /><PropertyGroup>", framework,
            configuration: "Debug", probeTargets: "_CoreCollectWatchItems");

        Assert.Equal(isOurs, project.Property("NetWasmSiteMap") is { Length: > 0 } map && Directory.Exists(Path.GetDirectoryName(map)));
    }

    // A build that asks for hot reload and cannot have it goes on without and says why; a Debug build's pages still reload.
    [Theory]
    [InlineData("", "", "")]
    [InlineData("", "<NetWasmClockGrant Include=\"monotonic;wall\" />", "")]
    [InlineData("", "<NetWasmClockGrant Include=\"wall\" />", "it needs both clocks and random numbers, which the project denies with NetWasmClockGrant or NetWasmRandomness.")]
    [InlineData("", "<NetWasmClockGrant Include=\"monotonic\" />", "it needs both clocks and random numbers, which the project denies with NetWasmClockGrant or NetWasmRandomness.")]
    [InlineData("<NetWasmRandomness>false</NetWasmRandomness>", "", "it needs both clocks and random numbers, which the project denies with NetWasmClockGrant or NetWasmRandomness.")]
    [InlineData("<NetWasmCodeSplitting>true</NetWasmCodeSplitting>", "", "it does not work with code splitting. Set NetWasmCodeSplitting to false while you develop.")]
    [InlineData("<NetWasmOptimization>Oz</NetWasmOptimization>", "", "it needs NetWasmOptimization O0, and this build uses Oz.")]
    [InlineData("<NetWasmRawWasm>false</NetWasmRawWasm>", "", "it works in browser pages and their module workers only.")]
    [InlineData("<NetWasmBarebones>true</NetWasmBarebones>", "", "a barebones module has no hot reload.")]
    [InlineData("", "", "it needs a Debug build, and this one is Staging.", "Staging")]
    public void ABuildSaysWhyItHasNoHotReload(string properties, string items, string obstacle, string configuration = "Debug")
    {
        using var project = EvaluationProject.Create(
            "<TargetFramework>net10.0-netwasm</TargetFramework><NetWasmRawWasm Condition=\"'$(NetWasmRawWasm)' == ''\">true</NetWasmRawWasm>" + properties,
            "net10.0-netwasm", configuration: configuration, includeCompilerTargets: true,
            projectItems: items, probeTargets: "_NetWasmDecideHotReload", globalProperty: "NetWasmHotReload=true");

        Assert.Equal(obstacle, project.Property("_NetWasmHotReloadObstacle"));
        Assert.Equal(obstacle.Length == 0 ? "true" : "false", project.Property("NetWasmHotReload"));
        Assert.Equal(configuration == "Debug" ? "true" : "", project.Property("_NetWasmHotReloadSite"));
    }

    // The wasi:http service bridge is the SDK's, for a netwasm0.1 build with NetWasm.App (it compiles against
    // System.Net.Http), after the toolchain targets that give the service world's WIT path; the serverless
    // template therefore needs no package.
    [Fact]
    public void HttpServiceSupportIsTheSdksAndTheServerlessTemplateNeedsNoPackage()
    {
        var root = FindRepositoryRoot();
        var sdkTargets = File.ReadAllText(Path.Combine(root, "src/NetWasm.Sdk/Sdk/Sdk.targets"));
        var service = File.ReadAllText(Path.Combine(root, "src/NetWasm.Sdk/Sdk/NetWasm.HttpService.targets"));
        var sdkProject = File.ReadAllText(Path.Combine(root, "src/NetWasm.Sdk/NetWasm.Sdk.csproj"));
        var template = XDocument.Load(Path.Combine(root, "src/NetWasm.Templates/content/NetWasm.Serverless/NetWasmService.csproj"));

        var toolchain = sdkTargets.IndexOf("NetWasm.Toolchain.targets\"", StringComparison.Ordinal);
        var import = sdkTargets.IndexOf("NetWasm.HttpService.targets\"", StringComparison.Ordinal);
        Assert.True(toolchain >= 0 && import > toolchain);
        Assert.Contains("'$(DisableImplicitNetWasmAppReference)' != 'true'", sdkTargets[import..sdkTargets.IndexOf("/>", import, StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("$(MSBuildThisFileDirectory)HttpServiceExports.cs.template", service, StringComparison.Ordinal);
        Assert.Contains("PackagePath=\"Sdk/NetWasm.HttpService.targets\"", sdkProject, StringComparison.Ordinal);
        Assert.Contains("PackagePath=\"Sdk/HttpServiceExports.cs.template\"", sdkProject, StringComparison.Ordinal);
        Assert.Empty(template.Descendants("PackageReference"));
        Assert.False(File.Exists(Path.Combine(root, "src/libraries/System.Net.Http/buildTransitive/NetWasm.System.Net.Http.targets")));
    }

    [Fact]
    public void OuterPackEvidenceCollectsDirectReferencesFromEveryInnerTarget()
    {
        using var project = EvaluationProject.Create(
            "<TargetFrameworks>netwasm0.1;net10.0</TargetFrameworks>",
            includePackageReference: true,
            collectPackEvidence: true);

        Assert.Contains(
            "Example.Package|netwasm0.1|NetWasm,Version=v0.1|[1.0.0]|compile|runtime|all",
            project.Items("NetWasmSdkInnerPackageDependency"));
        Assert.Contains(
            $"NetWasm.Ref|netwasm0.1|NetWasm,Version=v0.1|{project.Property("NetWasmRefPackageVersion")}|compile;analyzers|none|all",
            project.Items("NetWasmSdkInnerPackageDependency"));
        Assert.Contains(
            "Example.Package|net10.0|net10.0|[1.0.0]|compile|runtime|all",
            project.Items("NetWasmSdkInnerPackageDependency"));
    }

    [Fact]
    public void OuterPackEvidenceCollectsProjectReferencePackageIdentityAndPackMetadata()
    {
        using var project = EvaluationProject.Create(
            "<TargetFrameworks>netwasm0.1;net10.0</TargetFrameworks>",
            includeProjectReference: true,
            collectPackEvidence: true);

        Assert.Contains(
            "Example.Project|Referenced.csproj|netwasm0.1|NetWasm,Version=v0.1|2.0.0|compile|runtime|all",
            project.Items("NetWasmSdkInnerProjectDependency"));
        Assert.Contains(
            "Example.Project|Referenced.csproj|net10.0|net10.0|2.0.0|compile|runtime|all",
            project.Items("NetWasmSdkInnerProjectDependency"));
    }

    [Fact]
    public void StockSdkProjectReferencePreservesUnresolvedIdentityEvidence()
    {
        using var project = EvaluationProject.Create(
            "<TargetFramework>netwasm0.1</TargetFramework>",
            includeStockProjectReference: true,
            collectPackEvidence: true);

        Assert.Contains(
            "unresolved|Referenced.csproj|netwasm0.1|netwasm0.1|NetWasm,Version=v0.1|Release|AnyCPU|test-rid|all",
            project.Items("NetWasmSdkInnerProjectDependencyResolution"));
    }

    [Fact]
    public void DesktopOnlyProjectRetainsStockPackTargetAndConstructionBoundary()
    {
        using var project = EvaluationProject.Create("<TargetFramework>net10.0</TargetFramework>");

        Assert.Empty(project.Items("NetWasmSdkProfile"));
        Assert.Equal(string.Empty, project.Property("NetWasmSdkCustomProfileEnabled"));
        Assert.EndsWith("NuGet.Build.Tasks.Pack.targets", project.Property("NuGetBuildTasksPackTargets"), StringComparison.OrdinalIgnoreCase);
        Assert.Contains("GenerateNuspec", project.Property("PackDependsOn"));
        Assert.Equal(string.Empty, project.Property("NetWasmSdkCustomGenerateNuspecOverride"));
        Assert.Equal("true", project.Property("IsPackable"));
    }

    [Theory]
    [InlineData("<TargetFramework>netwasm0.10</TargetFramework>")]
    [InlineData("<TargetFramework>netwasm0.1-preview</TargetFramework>")]
    [InlineData("<TargetFramework>xnetwasm0.1</TargetFramework>")]
    [InlineData("<TargetFramework>netwasm0.1x</TargetFramework>")]
    [InlineData("<TargetFramework> netwasm0.1 </TargetFramework>")]
    [InlineData("<TargetFramework>NETWASM0.1</TargetFramework>")]
    [InlineData("<TargetFrameworks>net10.0;netwasm0.10</TargetFrameworks>")]
    public void SimilarAliasesDoNotActivateTheCustomProfile(string targetFrameworkProperty)
    {
        using var project = EvaluationProject.Create(targetFrameworkProperty);

        Assert.Empty(project.Items("NetWasmSdkProfile"));
        Assert.Equal(string.Empty, project.Property("NetWasmSdkCustomProfileEnabled"));
        Assert.EndsWith("NuGet.Build.Tasks.Pack.targets", project.Property("NuGetBuildTasksPackTargets"), StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "src/NetWasm.Sdk/Sdk/Sdk.props")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("The NetWasm repository root was not found.");
    }

    // DefaultValueAttribute's string conversion is off by default, as in a trimmed Blazor WebAssembly app, and a
    // project turns it on the same way; either way the compiler gets a folded switch.
    [Theory]
    [InlineData("", "false")]
    [InlineData("<_DefaultValueAttributeSupport>true</_DefaultValueAttributeSupport>", "true")]
    public void DefaultValueAttributeConversionIsAFoldedSwitchOffByDefault(string setting, string expected)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>Exe</OutputType>
            {setting}
            """);

        Assert.Equal(expected, project.Property("_DefaultValueAttributeSupport"));
        Assert.Contains($"System.ComponentModel.DefaultValueAttribute.IsSupported={expected}/true",
            project.Items("RuntimeHostConfigurationOption"));
    }

    // TLS is on unless a project for a host without wasi:tls turns it off; either way the compiler gets a folded
    // switch, and a desktop target gets none.
    [Theory]
    [InlineData("", "true")]
    [InlineData("<NetWasmTlsSupport>false</NetWasmTlsSupport>", "false")]
    public void TlsSupportIsAFoldedSwitch(string setting, string expected)
    {
        using var project = EvaluationProject.Create($"""
            <TargetFramework>net10.0-netwasm</TargetFramework>
            <OutputType>Exe</OutputType>
            {setting}
            """);

        Assert.Equal(expected, project.Property("NetWasmTlsSupport"));
        Assert.Contains($"NetWasm.Net.Security.TlsSupport={expected}/true", project.Items("RuntimeHostConfigurationOption"));

        using var desktop = EvaluationProject.Create("""
            <TargetFramework>net10.0</TargetFramework>
            <OutputType>Exe</OutputType>
            """);

        Assert.DoesNotContain(desktop.Items("RuntimeHostConfigurationOption"), option => option.StartsWith("NetWasm.", StringComparison.Ordinal));
    }

    private sealed class EvaluationProject : IDisposable
    {
        private const string ItemSeparator = "||#||";
        private readonly string root;
        private readonly Dictionary<string, string> properties;
        private readonly Dictionary<string, string[]> items;

        private EvaluationProject(string root, Dictionary<string, string> properties, Dictionary<string, string[]> items)
        {
            this.root = root;
            this.properties = properties;
            this.items = items;
        }

        public static EvaluationProject Create(
            string targetFrameworkProperty,
            string? innerTargetFramework = null,
            bool includePackageReference = false,
            bool includeProjectReference = false,
            bool collectPackEvidence = false,
            bool includeStockProjectReference = false,
            string configuration = "Release",
            bool includeCompilerTargets = false,
            bool compilerTargetsBeforeSdk = false,
            string projectItems = "",
            IReadOnlyDictionary<string, string>? files = null,
            string probeTargets = "",
            string? globalProperty = null)
        {
            var root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "netwasm-sdk-evaluation", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            foreach (var (relativePath, contents) in files ?? new Dictionary<string, string>())
            {
                var path = System.IO.Path.Combine(root, relativePath);
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
                File.WriteAllText(path, contents);
            }
            var repositoryRoot = FindRepositoryRoot();
            var sdkRoot = System.IO.Path.Combine(repositoryRoot, "src/NetWasm.Sdk/Sdk");
            var compilerTargetsPath = System.IO.Path.Combine(
                repositoryRoot,
                "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets");
            var packageVersionsPath = System.IO.Path.Combine(repositoryRoot, "eng/NetWasm.PackageVersions.props");
            var projectPath = System.IO.Path.Combine(root, "Routing.csproj");
            if (includeProjectReference || includeStockProjectReference)
            {
                var referencedProject = includeStockProjectReference
                    ? """
                      <Project Sdk="Microsoft.NET.Sdk">
                        <PropertyGroup>
                          <TargetFramework>net10.0</TargetFramework>
                          <PackageId>Example.StockProject</PackageId>
                          <PackageVersion>2.0.0</PackageVersion>
                        </PropertyGroup>
                      </Project>
                      """
                    : $"""
                      <Project>
                        <Import Project="{Escape(packageVersionsPath)}" />
                        <Import Project="{Escape(sdkRoot)}/Sdk.props" />
                        <PropertyGroup>
                          <TargetFrameworks>netwasm0.1;net10.0</TargetFrameworks>
                          <PackageId>Example.Project</PackageId>
                          <PackageVersion>2.0.0</PackageVersion>
                        </PropertyGroup>
                        <Import Project="{Escape(sdkRoot)}/Sdk.targets" />
                      </Project>
                      """;
                File.WriteAllText(System.IO.Path.Combine(root, "Referenced.csproj"), referencedProject);
            }

            File.WriteAllText(
                projectPath,
                $"""
                <Project>
                  <Import Project="{Escape(packageVersionsPath)}" />
                  <Import Project="{Escape(sdkRoot)}/Sdk.props" />
                  <PropertyGroup>
                    {targetFrameworkProperty}
                    <Configuration>{configuration}</Configuration>
                    <Platform>AnyCPU</Platform>
                    <RuntimeIdentifier>test-rid</RuntimeIdentifier>
                  </PropertyGroup>
                  {(projectItems.Length == 0 ? string.Empty : $"<ItemGroup>{projectItems}</ItemGroup>")}
                  {(includePackageReference ? "<ItemGroup><PackageReference Include=\"Example.Package\" Version=\"[1.0.0]\" PrivateAssets=\"all\" IncludeAssets=\"compile\" ExcludeAssets=\"runtime\" /></ItemGroup>" : string.Empty)}
                  {(includeProjectReference || includeStockProjectReference ? "<ItemGroup><ProjectReference Include=\"Referenced.csproj\" PrivateAssets=\"all\" IncludeAssets=\"compile\" ExcludeAssets=\"runtime\" /></ItemGroup>" : string.Empty)}
                  {(compilerTargetsBeforeSdk ? $"<Import Project=\"{Escape(compilerTargetsPath)}\" />" : string.Empty)}
                  <Import Project="{Escape(sdkRoot)}/Sdk.targets" />
                  {(includeCompilerTargets ? $"<Import Project=\"{Escape(compilerTargetsPath)}\" />" : string.Empty)}
                  <Target Name="PrintNetWasmRouting" DependsOnTargets="$(NetWasmSdkPackRouteProbeDependsOn);NetWasmSdkCollectInnerPackageReferences;_NetWasmResolveWitBindings{(probeTargets.Length == 0 ? string.Empty : ";" + probeTargets)}{(collectPackEvidence ? ";NetWasmCollectPackEvidence" : string.Empty)}">
                    <Message Importance="High" Text="__NETWASM_PROP__OutputType=$(OutputType)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmJavaScriptHosts=$(NetWasmJavaScriptHosts)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmJavaScriptPageHost=$(_NetWasmJavaScriptPageHost)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmJavaScriptWorkerHost=$(_NetWasmJavaScriptWorkerHost)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmJavaScriptNodeHost=$(_NetWasmJavaScriptNodeHost)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmJavaScriptCustomHost=$(_NetWasmJavaScriptCustomHost)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmWorkerKind=$(_NetWasmWorkerKind)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmCompilesConstantRegexes=$(_NetWasmCompilesConstantRegexes)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmCompileAsLibrary=$(_NetWasmCompileAsLibrary)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmPlainCoreModule=$(_NetWasmPlainCoreModule)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmBarebonesModule=$(_NetWasmBarebonesModule)" />
                    <Message Importance="High" Text="__NETWASM_PROP__AssemblyName=$(AssemblyName)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmBarebonesComponent=$(_NetWasmBarebonesComponent)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmBarebonesOutputFile=$(_NetWasmBarebonesOutputFile)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmBarebonesLibrary=$(_NetWasmBarebonesLibrary)" />
                    <Message Importance="High" Text="__NETWASM_PROP__ImplicitUsings=$(ImplicitUsings)" />
                    <Message Importance="High" Text="__NETWASM_PROP__GenerateAssemblyInfo=$(GenerateAssemblyInfo)" />
                    <Message Importance="High" Text="__NETWASM_PROP__GenerateTargetFrameworkAttribute=$(GenerateTargetFrameworkAttribute)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmComponentLibrary=$(_NetWasmComponentLibrary)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmBuildsModule=$(_NetWasmBuildsModule)" />
                    <Message Importance="High" Text="__NETWASM_PROP__CopyBuildOutputToPublishDirectory=$(CopyBuildOutputToPublishDirectory)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmRawWasm=$(NetWasmRawWasm)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmExecutionContract=$(NetWasmExecutionContract)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmCompilerWitPath=$(NetWasmCompilerWitPath)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmCompilerWitPath=$(_NetWasmCompilerWitPath)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmCompilerWitWorld=$(NetWasmCompilerWitWorld)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmWitPath=$(NetWasmWitPath)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmComponentWitPath=$(_NetWasmComponentWitPath)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmWorld=$(NetWasmWorld)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmApplicationWorld=$(NetWasmApplicationWorld)" />
                    <Message Importance="High" Text="__NETWASM_PROP___IsExecutable=$(_IsExecutable)" />
                    <Message Importance="High" Text="__NETWASM_PROP__HasRuntimeOutput=$(HasRuntimeOutput)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmRequiresHostTools=$(NetWasmRequiresHostTools)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmBrowserPublishDir=$(NetWasmBrowserPublishDir)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmDeploymentRoot=$(NetWasmDeploymentRoot)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmPrepareHostOnBuild=$(_NetWasmPrepareHostOnBuild)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmWorkerPublishDir=$(NetWasmWorkerPublishDir)" />
                    <Message Importance="High" Text="__NETWASM_ITEM__PackageReference=@(PackageReference, '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__PackageReferenceNoWarn=@(PackageReference->'%(Identity)|%(NoWarn)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__PackageDownload=@(PackageDownload, '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmTlsSupport=$(NetWasmTlsSupport)" />
                    <Message Importance="High" Text="__NETWASM_PROP___DefaultValueAttributeSupport=$(_DefaultValueAttributeSupport)" />
                    <Message Importance="High" Text="__NETWASM_PROP__CopyLocalLockFileAssemblies=$(CopyLocalLockFileAssemblies)" />
                    <Message Importance="High" Text="__NETWASM_ITEM__RuntimeHostConfigurationOption=@(RuntimeHostConfigurationOption->'%(Identity)=%(Value)/%(Trim)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmWitBinding=@(_NetWasmWitBinding->'%(Identity)|%(BindingPath)|%(Arguments)|%(GeneratorInput)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmWitBindingInput=@(_NetWasmWitBindingInput, '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmCompilationIdentityLine=@(_NetWasmCompilationIdentityLine, '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_PROP__TargetFrameworkIdentifier=$(TargetFrameworkIdentifier)" />
                    <Message Importance="High" Text="__NETWASM_PROP__TargetFrameworkVersion=$(TargetFrameworkVersion)" />
                    <Message Importance="High" Text="__NETWASM_PROP__TargetFrameworkMoniker=$(TargetFrameworkMoniker)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NuGetTargetMoniker=$(NuGetTargetMoniker)" />
                    <Message Importance="High" Text="__NETWASM_PROP__RunArguments=$(RunArguments)" />
                    <Message Importance="High" Text="__NETWASM_PROP__RunCommand=$(RunCommand)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmTarget=$(NetWasmTarget)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmGuestFramework=$(NetWasmGuestFramework)" />
                    <Message Importance="High" Text="__NETWASM_PROP__TargetPlatformIdentifier=$(TargetPlatformIdentifier)" />
                    <Message Importance="High" Text="__NETWASM_PROP__TargetPlatformVersion=$(TargetPlatformVersion)" />
                    <Message Importance="High" Text="__NETWASM_PROP__DisableImplicitFrameworkReferences=$(DisableImplicitFrameworkReferences)" />
                    <Message Importance="High" Text="__NETWASM_PROP__UseAppHost=$(UseAppHost)" />
                    <Message Importance="High" Text="__NETWASM_PROP__GenerateDependencyFile=$(GenerateDependencyFile)" />
                    <Message Importance="High" Text="__NETWASM_PROP__GenerateRuntimeConfigurationFiles=$(GenerateRuntimeConfigurationFiles)" />
                    <Message Importance="High" Text="__NETWASM_PROP__DefineConstants=$(DefineConstants)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmSdkCustomProfileEnabled=$(NetWasmSdkCustomProfileEnabled)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NuGetBuildTasksPackTargets=$(NuGetBuildTasksPackTargets)" />
                    <Message Importance="High" Text="__NETWASM_PROP__PackDependsOn=$(PackDependsOn)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmSdkCustomGenerateNuspecOverride=$(NetWasmSdkCustomGenerateNuspecOverride)" />
                    <Message Importance="High" Text="__NETWASM_PROP__IsPackable=$(IsPackable)" />
                    <Message Importance="High" Text="__NETWASM_PROP__DisableStandardFrameworkResolution=$(DisableStandardFrameworkResolution)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmSdkPackageVersion=$(NetWasmSdkPackageVersion)" />
                    <Message Importance="High" Text="__NETWASM_PROP__CopyBuildOutputToPublishDirectory=$(CopyBuildOutputToPublishDirectory)" />
                    <Message Importance="High" Text="__NETWASM_PROP__CopyOutputSymbolsToPublishDirectory=$(CopyOutputSymbolsToPublishDirectory)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmNetworkPolicy=$(NetWasmNetworkPolicy)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmRandomness=$(NetWasmRandomness)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmGrantWorkingDirectory=$(NetWasmGrantWorkingDirectory)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmGrantTemporaryDirectory=$(NetWasmGrantTemporaryDirectory)" />
                    <Message Importance="High" Text="__NETWASM_PROP__RunWorkingDirectory=$(RunWorkingDirectory)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedStackTrace=$(NetWasmManagedStackTrace)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmStructuredDiagnostics=$(NetWasmStructuredDiagnostics)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmDebugInfo=$(NetWasmDebugInfo)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmMethodSymbolsPath=$(NetWasmMethodSymbolsPath)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmTypeNames=$(NetWasmTypeNames)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmTypeSymbolsPath=$(NetWasmTypeSymbolsPath)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmDefaultTypeSymbolsPath=$(_NetWasmDefaultTypeSymbolsPath)" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmArtifactKind=@(NetWasmArtifact->'%(Kind)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_PROP__Features=$(Features)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmOptimization=$(NetWasmOptimization)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedInliningHints=$(NetWasmManagedInliningHints)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmOptimizerConverge=$(NetWasmOptimizerConverge)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmOptimizerMergeSimilarFunctions=$(NetWasmOptimizerMergeSimilarFunctions)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmRelaxedSimd=$(NetWasmRelaxedSimd)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedLoopInvariantFieldHoisting=$(NetWasmManagedLoopInvariantFieldHoisting)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedStaticDataViewElimination=$(NetWasmManagedStaticDataViewElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedBranchPrefixDuplication=$(NetWasmManagedBranchPrefixDuplication)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedScalarCallPreservation=$(NetWasmManagedScalarCallPreservation)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedArrayBoundsCheckElimination=$(NetWasmManagedArrayBoundsCheckElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedLoopUnrolling=$(NetWasmManagedLoopUnrolling)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedConstantArgumentPropagation=$(NetWasmManagedConstantArgumentPropagation)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedStaticArrayPopulationElimination=$(NetWasmManagedStaticArrayPopulationElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedConstantCallFolding=$(NetWasmManagedConstantCallFolding)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedSwitchBitTests=$(NetWasmManagedSwitchBitTests)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedKnownArgumentSpecialization=$(NetWasmManagedKnownArgumentSpecialization)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedDeadLoopDeletion=$(NetWasmManagedDeadLoopDeletion)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedTailRecursionElimination=$(NetWasmManagedTailRecursionElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedDeadValueElimination=$(NetWasmManagedDeadValueElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedStaticPreinitialization=$(NetWasmManagedStaticPreinitialization)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedConstantMathFolding=$(NetWasmManagedConstantMathFolding)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedConditionalLoopVectorization=$(NetWasmManagedConditionalLoopVectorization)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedUntakenBranchElimination=$(NetWasmManagedUntakenBranchElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmStartupSnapshot=$(NetWasmStartupSnapshot)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedDevirtualization=$(NetWasmManagedDevirtualization)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedAllocationElimination=$(NetWasmManagedAllocationElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedLoopRotation=$(NetWasmManagedLoopRotation)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedArrayStoreCheckElimination=$(NetWasmManagedArrayStoreCheckElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedDispatcherElimination=$(NetWasmManagedDispatcherElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedEmptyFinallyRemoval=$(NetWasmManagedEmptyFinallyRemoval)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedStructScalarReplacement=$(NetWasmManagedStructScalarReplacement)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedAllocationScalarReplacement=$(NetWasmManagedAllocationScalarReplacement)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedIdempotentLoopCollapse=$(NetWasmManagedIdempotentLoopCollapse)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedLoopStoreForwarding=$(NetWasmManagedLoopStoreForwarding)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedArrayLoopIdioms=$(NetWasmManagedArrayLoopIdioms)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedLoopVectorization=$(NetWasmManagedLoopVectorization)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedPureCallReuse=$(NetWasmManagedPureCallReuse)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedFieldLoadReuse=$(NetWasmManagedFieldLoadReuse)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedConditionalStoreMerging=$(NetWasmManagedConditionalStoreMerging)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedInlineArrayData=$(NetWasmManagedInlineArrayData)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedQuotientReuse=$(NetWasmManagedQuotientReuse)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedIntegerCheckElimination=$(NetWasmManagedIntegerCheckElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedLoopInvariantExpressionHoisting=$(NetWasmManagedLoopInvariantExpressionHoisting)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedMulticastInlineDispatch=$(NetWasmManagedMulticastInlineDispatch)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedNewObjectNullCheckElimination=$(NetWasmManagedNewObjectNullCheckElimination)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedLoopStrengthReduction=$(NetWasmManagedLoopStrengthReduction)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedRangeBranchFolding=$(NetWasmManagedRangeBranchFolding)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmManagedUnwrittenStaticFieldFolding=$(NetWasmManagedUnwrittenStaticFieldFolding)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmCanonicalOptimization=$(_NetWasmCanonicalOptimization)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmRefPackageVersion=$(NetWasmRefPackageVersion)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmAppRefPackageVersion=$(NetWasmAppRefPackageVersion)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmAppRuntimePackageVersion=$(NetWasmAppRuntimePackageVersion)" />
                    <Message Importance="High" Text="__NETWASM_PROP__RestoreEnablePackagePruning=$(RestoreEnablePackagePruning)" />
                    <Message Importance="High" Text="__NETWASM_PROP__StartupHookSupport=$(StartupHookSupport)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmSiteMap=$(NetWasmSiteMap)" />
                    <Message Importance="High" Text="__NETWASM_PROP__EnableHotReloadInRuntimeConfigDevFile=$(EnableHotReloadInRuntimeConfigDevFile)" />
                    <Message Importance="High" Text="__NETWASM_PROP__HotReloadAutoRestart=$(HotReloadAutoRestart)" />
                    <Message Importance="High" Text="__NETWASM_PROP__NetWasmHotReload=$(NetWasmHotReload)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmHotReloadObstacle=$(_NetWasmHotReloadObstacle)" />
                    <Message Importance="High" Text="__NETWASM_PROP___NetWasmHotReloadSite=$(_NetWasmHotReloadSite)" />
                    <Message Importance="High" Text="__NETWASM_PROP__UseSizeOptimizedLinq=$(UseSizeOptimizedLinq)" />
                    <Message Importance="High" Text="__NETWASM_ITEM__PrunePackageReference=@(PrunePackageReference->'%(Identity)|%(Version)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_PROP__NoWarn=$(NoWarn)" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmSdkProfile=@(NetWasmSdkProfile->'%(Identity)|%(CanonicalFolder)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmSdkPackRoute=@(NetWasmSdkPackRoute, '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmSdkInnerPackageDependency=@(_NetWasmSdkInnerPackageDependency->'%(Identity)|%(TargetFrameworkAlias)|%(TargetFramework)|%(Version)|%(IncludeAssets)|%(ExcludeAssets)|%(PrivateAssets)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmSdkInnerProjectDependency=@(_NetWasmSdkInnerProjectDependency->'%(Identity)|%(ProjectPath)|%(TargetFrameworkAlias)|%(TargetFramework)|%(Version)|%(IncludeAssets)|%(ExcludeAssets)|%(PrivateAssets)', '{ItemSeparator}')" />
                    <Message Importance="High" Text="__NETWASM_ITEM__NetWasmSdkInnerProjectDependencyResolution=@(_NetWasmSdkInnerProjectDependency->'%(ProjectReferenceResolution)|%(ProjectPath)|%(ProjectReferenceTargetFramework)|%(TargetFrameworkAlias)|%(TargetFramework)|%(Configuration)|%(Platform)|%(RuntimeIdentifier)|%(PrivateAssets)', '{ItemSeparator}')" />
                  </Target>
                </Project>
                """);

            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    WorkingDirectory = repositoryRoot,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            process.StartInfo.ArgumentList.Add("msbuild");
            process.StartInfo.ArgumentList.Add(projectPath);
            process.StartInfo.ArgumentList.Add("/t:PrintNetWasmRouting");
            process.StartInfo.ArgumentList.Add("/nologo");
            process.StartInfo.ArgumentList.Add("/v:minimal");
            process.StartInfo.ArgumentList.Add("/m:1");
            process.StartInfo.ArgumentList.Add("/nr:false");
            if (globalProperty is not null)
            {
                process.StartInfo.ArgumentList.Add("/p:" + globalProperty);
            }
            if (innerTargetFramework is not null)
            {
                process.StartInfo.ArgumentList.Add($"/p:TargetFramework={innerTargetFramework}");
            }
            else if (targetFrameworkProperty.Contains("TargetFrameworks", StringComparison.Ordinal))
            {
                process.StartInfo.ArgumentList.Add("/p:TargetFramework=");
            }
            process.Start();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            var output = outputTask.GetAwaiter().GetResult();
            var error = errorTask.GetAwaiter().GetResult();
            Assert.True(
                process.ExitCode == 0,
                $"MSBuild routing evaluation failed.\n{output}\n{error}");

            var parsedProperties = new Dictionary<string, string>(StringComparer.Ordinal);
            var parsedItems = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var line in output.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Select(static line => line.TrimStart()))
            {
                if (line.StartsWith("__NETWASM_PROP__", StringComparison.Ordinal))
                {
                    var separator = line.IndexOf('=', "__NETWASM_PROP__".Length);
                    if (separator >= 0)
                    {
                        parsedProperties[line["__NETWASM_PROP__".Length..separator]] = line[(separator + 1)..];
                    }
                }
                else if (line.StartsWith("__NETWASM_ITEM__", StringComparison.Ordinal))
                {
                    var separator = line.IndexOf('=', "__NETWASM_ITEM__".Length);
                    if (separator >= 0)
                    {
                        var value = line[(separator + 1)..];
                        parsedItems[line["__NETWASM_ITEM__".Length..separator]] = string.IsNullOrEmpty(value)
                            ? []
                            : value.Split(ItemSeparator, StringSplitOptions.RemoveEmptyEntries);
                    }
                }
            }

            return new EvaluationProject(root, parsedProperties, parsedItems);
        }

        // A name the probe doesn't print is a mistake in the test, not an empty property.
        public string Property(string name) => properties.TryGetValue(name, out var value)
            ? value
            : throw new ArgumentException($"The probe does not print the property '{name}'.", nameof(name));

        // Runs one SDK target against the same project and returns MSBuild's
        // exit code with its combined output, for diagnostics the probe cannot print.
        public (int ExitCode, string Output) RunTarget(string target)
        {
            using var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    WorkingDirectory = FindRepositoryRoot(),
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            foreach (var argument in new[]
                     {
                         "msbuild", System.IO.Path.Combine(root, "Routing.csproj"), $"/t:{target}",
                         "/nologo", "/v:minimal", "/m:1", "/nr:false"
                     })
            {
                process.StartInfo.ArgumentList.Add(argument);
            }
            process.Start();
            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            process.WaitForExit();
            return (process.ExitCode, outputTask.GetAwaiter().GetResult() + errorTask.GetAwaiter().GetResult());
        }

        public string ProjectDirectory => root;

        public string[] Items(string name) => items.GetValueOrDefault(name, []);

        public string[] Item(string name) => Items(name);

        public void Dispose()
        {
            try
            {
                Directory.Delete(root, recursive: true);
            }
            catch (IOException)
            {
                // Keep all diagnostic state local if an SDK process still has a
                // temporary import open; no repository artifact is retained.
            }
        }

        private static string Escape(string value) => value.Replace("&", "&amp;", StringComparison.Ordinal).Replace("\"", "&quot;", StringComparison.Ordinal);

    }
}
