// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace NetWasm.Sdk.Pack.Tests;

public sealed partial class SdkToolchainContractTests
{
    private static readonly string[] RuntimeTargets = ["wasm32", "wasm64"];

    // Each is one failure that several tasks can find. A new failure takes a new code, not a place in this list.
    private static readonly string[] SharedCodes =
    [
        "NWSDK060", "NWSDK109",
    ];

    [Fact]
    public void CompilerTaskCarriesPathMapIntoStackTraceIdentity()
    {
        var targetNamespace = XNamespace.Get(
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var document = XDocument.Load(Path.Combine(
            FindRepositoryRoot(),
            "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        var compile = Assert.Single(document.Descendants(
            targetNamespace + "NetWasmCompileTask"));
        Assert.Equal("$(PathMap)", (string?)compile.Attribute("PathMap"));
        Assert.Contains(document.Descendants(
                targetNamespace + "_NetWasmCompilationIdentityLine"),
            line => (string?)line.Attribute("Include") == "pathMap=$(PathMap)");
    }

    [Fact]
    public void CompileTargetRunsTheRestoredNwcThenRecordsItsArtifacts()
    {
        var targetNamespace = XNamespace.Get(
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var tasks = XDocument.Load(Path.Combine(
            FindRepositoryRoot(),
            "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        var compile = Assert.Single(tasks.Descendants(targetNamespace + "NetWasmCompileTask"));
        var manifest = Assert.Single(tasks.Descendants(
            targetNamespace + "NetWasmWriteCompileArtifactManifestTask"));
        var missing = Assert.Single(compile.ElementsBeforeSelf(targetNamespace + "Error"),
            error => (string?)error.Attribute("Code") == "NWSDK092");
        var toolchain = LoadSdkTarget("NetWasm.Toolchain.targets");
        var resolved = Assert.Single(toolchain.Descendants(targetNamespace + "Output"),
            output => (string?)output.Attribute("TaskParameter") == "CompilerPath");
        var compilerPath = Assert.Single(toolchain.Descendants(targetNamespace + "NetWasmCompilerPath"));

        Assert.Equal("$(NetWasmCompilerPath)", (string?)compile.Attribute("CompilerPath"));
        Assert.Equal("$(NetWasmIntermediateOutputPath)", (string?)compile.Attribute("IntermediateDirectory"));
        // What the last step of a build under dotnet watch says if there are no fast edits. All else is a file.
        var failure = Assert.Single(compile.Elements());
        Assert.Equal((targetNamespace + "Output", "EditArgumentsFailure"), (failure.Name, (string?)failure.Attribute("TaskParameter")));
        Assert.Contains("$(NetWasmCompilerPath)", (string?)missing.Attribute("Condition"), StringComparison.Ordinal);
        Assert.Same(compile.Parent, manifest.Parent);
        Assert.True(compile.IsBefore(manifest));
        Assert.Equal("$(NetWasmNativeCallbackObjectPath)", (string?)manifest.Attribute("NativeCallbackObjectPath"));
        Assert.Equal("$(NetWasmArtifactManifestPath)", (string?)manifest.Attribute("ArtifactManifestPath"));
        // The manifest records every input the next build's validation recomputes: the compile's references and
        // its metadata facades (NetWasm.App.Ref's netstandard.dll), or the second build reports it stale.
        var validate = Assert.Single(tasks.Descendants(targetNamespace + "NetWasmValidateArtifactTask"));
        foreach (var input in new[] { "MetadataReferences", "Sources", "WitInputs", "CompilationIdentityPath" })
        {
            Assert.Equal((string?)validate.Attribute(input), (string?)manifest.Attribute(input));
            Assert.Equal((string?)compile.Attribute(input) ?? (string?)validate.Attribute(input), (string?)manifest.Attribute(input));
        }
        Assert.Equal(
            ["ResolvedArtifacts", "SemanticBuildId"],
            manifest.Elements(targetNamespace + "Output").Select(output => (string?)output.Attribute("TaskParameter")));
        Assert.Equal("_NetWasmResolvedCompilerPath", (string?)resolved.Attribute("PropertyName"));
        Assert.Equal("'$(NetWasmCompilerPath)' == ''", (string?)compilerPath.Attribute("Condition"));
        Assert.Equal("$(_NetWasmResolvedCompilerPath)", compilerPath.Value);
    }

    [Fact]
    public void ToolchainTargetExposesThePinnedComponentLifecycleSeams()
    {
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        var targetNames = document
            .Descendants(XName.Get("Target", "http://schemas.microsoft.com/developer/msbuild/2003"))
            .Select(target => (string?)target.Attribute("Name"))
            .Where(name => name is not null)
            .ToArray();
        var source = document.ToString(SaveOptions.DisableFormatting);

        Assert.Contains("NetWasmSdkComponentize", targetNames);
        Assert.Contains("NetWasmSdkPublishPortable", targetNames);
        Assert.Contains("NetWasmSdkBrowserSite", targetNames);
        Assert.Contains("NetWasmSdkJsModuleSite", targetNames);
        Assert.Contains("NetWasmSdkWitWorkerSite", targetNames);
        Assert.Contains("NetWasmCollectSiteFiles", targetNames);
        Assert.Contains("NetWasmResolveSiteFiles", targetNames);
        Assert.Contains("NetWasmSdkWriteSite", targetNames);
        Assert.Contains("NetWasmSdkComputeRunArguments", targetNames);
        Assert.DoesNotContain("NetWasmSdkRejectWorkerRun", targetNames);
        Assert.DoesNotContain("NetWasmSdkRejectLibraryLifecycle", targetNames);
        Assert.Contains("NetWasmComponentInput", source, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmComponentRuntime", source, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmRuntimeModulePath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmComponentizeDependsOn", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmWitPath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmCompilerWitPath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmCompilerWitWorld", source, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmWasmtimePath", source, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmWasmToolsPath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmWasmToolsCommandPath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmWasmToolsModulePath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmBinaryenWasmOptPath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmBinaryenWasmMergePath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmBinaryenWasmCtorEvalPath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmJcoPath", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmNodePath", source, StringComparison.Ordinal);
        Assert.Contains("$(NETWASM_NODE_PATH)", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmHostToolsPackageRoot", source, StringComparison.Ordinal);
        Assert.DoesNotContain("$(EMSDK_NODE)", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmTranspileComponentTask", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmReadHostInteropManifestTask", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmReadRawBindingManifestTask", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmWriteWorkerHostEntryTask", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmWriteWitWorkerHostEntryTask", source, StringComparison.Ordinal);
        Assert.Contains("NetWasmWriteWorkerClientEntryTask", source, StringComparison.Ordinal);
        Assert.Contains(".worker-client.d.mts", source, StringComparison.Ordinal);
        Assert.Contains("type-symbols", source, StringComparison.Ordinal);
        Assert.Contains("application/vnd.netwasm.type-symbols;version=2", source,
            StringComparison.Ordinal);
        Assert.Contains("MSBuildProjectDirectory", source, StringComparison.Ordinal);
    }

    [Fact]
    public void ToolchainTargetDoesNotIntroduceAmbientToolDiscoveryOrDownloads()
    {
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        var commands = document
            .Descendants(XName.Get("Exec", "http://schemas.microsoft.com/developer/msbuild/2003"))
            .Select(element => (string?)element.Attribute("Command"))
            .Where(command => command is not null)
            .ToArray();

        Assert.DoesNotContain(commands, command => command!.Contains("npx", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(commands, command => command!.Contains("npm install", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(commands, command => command!.Contains("curl ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(commands, command => command!.Contains("wget ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(commands, command => command!.Contains("PATH", StringComparison.Ordinal));
    }

    [Fact]
    public void RunCommandUsesTheRestoredHostPackageWhenNoOverrideIsSet()
    {
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        var commands = document
            .Descendants(XName.Get(
                "NetWasmRunNodeCommand",
                "http://schemas.microsoft.com/developer/msbuild/2003"))
            .Select(element => (
                Value: element.Value,
                Condition: (string?)element.Attribute("Condition")))
            .ToArray();

        Assert.Collection(
            commands,
            command =>
            {
                Assert.Equal("$(NetWasmNodePath)", command.Value);
                Assert.Contains("$(NetWasmNodePath)", command.Condition, StringComparison.Ordinal);
            },
            command =>
            {
                Assert.Equal("$(NETWASM_NODE_PATH)", command.Value);
                Assert.Contains("$(NETWASM_NODE_PATH)", command.Condition, StringComparison.Ordinal);
            },
            command =>
            {
                Assert.Contains("NetWasmHostToolsPackageRoot", command.Value, StringComparison.Ordinal);
                Assert.Contains("win-arm64", command.Condition, StringComparison.Ordinal);
            },
            command =>
            {
                Assert.Contains("NetWasmHostToolsPackageRoot", command.Value, StringComparison.Ordinal);
                Assert.Contains("NetWasmHostToolsPackageRoot", command.Condition, StringComparison.Ordinal);
            });
    }

    [Fact]
    public void RunArgumentsForwardTheStructuredCommandResultToTheOuterProcess()
    {
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        var runArguments = document
            .Descendants(XName.Get(
                "RunArguments",
                "http://schemas.microsoft.com/developer/msbuild/2003"))
            .ToArray();
        var local = Assert.Single(runArguments, element => element.Value.Contains("NetWasmLocalLauncherPath", StringComparison.Ordinal));

        // The internal channels follow the option that tells the launcher they are there.
        Assert.Contains("\"$(NetWasmLocalLauncherPath)\" --netwasm-execution --forward-command-result", local.Value, StringComparison.Ordinal);
        Assert.Contains("--result", local.Value, StringComparison.Ordinal);
        Assert.Contains("--replace-result", local.Value, StringComparison.Ordinal);
        // Issue #140: a browser project serves the site its staged publish writes.
        var browser = Assert.Single(runArguments, element => element.Value.Contains("netwasm-serve.mjs", StringComparison.Ordinal));
        Assert.Contains("--site", browser.Value, StringComparison.Ordinal);
        Assert.Contains("$(NetWasmSiteMap)", browser.Value, StringComparison.Ordinal);
        Assert.Equal(2, runArguments.Length);
    }

    [Theory]
    [InlineData("Application")]
    [InlineData("Application With Spaces")]
    [InlineData("Application;With;Separators")]
    [InlineData("Application'With'Quotes")]
    public void ExecutionArgumentsPreserveOneProgramNameBeforeConfiguredValues(string applicationName)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        var resolution = Assert.Single(document.Descendants(ns + "Target"),
            target => (string?)target.Attribute("Name") == "NetWasmSdkResolveExecutionArguments");
        var projectDocument = new XDocument(new XElement(ns + "Project",
            new XElement(ns + "PropertyGroup", new XElement(ns + "AssemblyName", applicationName)),
            new XElement(ns + "ItemGroup",
                new XElement(ns + "NetWasmArgument", new XAttribute("Include", "configured value")),
                new XElement(ns + "NetWasmArgument", new XAttribute("Include", "semi%3Bcolon"))),
            new XElement(resolution)));
        using var reader = projectDocument.CreateReader();
        using var projects = new Microsoft.Build.Evaluation.ProjectCollection();
        var project = new Microsoft.Build.Evaluation.Project(reader, null, null, projects);
        var instance = project.CreateProjectInstance();
        Assert.True(instance.Build("NetWasmSdkResolveExecutionArguments",
            Array.Empty<Microsoft.Build.Framework.ILogger>()));
        Assert.Equal([applicationName, "configured value", "semi;colon"],
            instance.GetItems("_NetWasmExecutionArgument").Select(item => item.EvaluatedInclude));
    }

    // Each generated host checks its id against its module's, and a raw program always has one: its local launcher.
    [Theory]
    [InlineData("Exe", "true", "", "", "7")]
    [InlineData("Exe", "false", "", "", "")]
    [InlineData("Library", "true", "jsexport", "true", "7")]
    [InlineData("Library", "true", "jsexport", "", "")]
    public void AModuleWithAGeneratedHostGetsItsInterfaceId(
        string outputType, string raw, string workerKind, string generatedHost, string expected)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var versions = LoadSdkTarget("NetWasm.Toolchain.targets").Descendants(ns + "_NetWasmModuleHostVersion");
        var project = new XDocument(new XElement(ns + "Project", new XElement(ns + "PropertyGroup",
            new XElement(ns + "OutputType", outputType),
            new XElement(ns + "NetWasmRawWasm", raw),
            new XElement(ns + "_NetWasmWorkerKind", workerKind),
            new XElement(ns + "_NetWasmJavaScriptGeneratedHost", generatedHost),
            new XElement(ns + "NetWasmHostingPackageVersion", "7"),
            versions.Select(version => new XElement(version)))));
        using var reader = project.CreateReader();
        using var projects = new Microsoft.Build.Evaluation.ProjectCollection();
        Assert.Equal(expected, new Microsoft.Build.Evaluation.Project(reader, null, null, projects)
            .GetPropertyValue("_NetWasmModuleHostVersion"));
    }

    // A deployment carries the Node.js network providers its wasi:http and wasi:sockets imports
    // need, their shared files once; a program that imports neither carries none and still
    // publishes (an empty provider list once failed the build, #220).
    [Theory]
    [InlineData("", "")]
    [InlineData("wasi:http/client@0.3.2", "http.js=node-http-provider;shared.js;lib/http-only.js")]
    [InlineData("wasi:sockets/types@0.3.2;wasi:sockets/ip-name-lookup@0.3.2",
        "sockets.js=node-sockets-provider;shared.js;workers/tcp.js")]
    [InlineData("wasi:http/client@0.3.2;wasi:sockets/types@0.3.2",
        "http.js=node-http-provider;sockets.js=node-sockets-provider;shared.js;lib/http-only.js;workers/tcp.js")]
    public void DeploymentCarriesTheNodeNetworkProvidersItsImportsNeed(string imports, string expected)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var deployment = Assert.Single(LoadSdkTarget("NetWasm.Toolchain.targets").Descendants(ns + "Target"),
            target => (string?)target.Attribute("Name") == "NetWasmSdkPrepareLocalDeployment");
        string[] networkItems =
        [
            "_NetWasmDeploymentHttpClientImport", "_NetWasmDeploymentSocketsImport", "_NetWasmNodeNetworkProviderFile",
        ];
        var groups = deployment.Elements(ns + "ItemGroup")
            .Where(group => group.Elements().Any(item => networkItems.Contains(item.Name.LocalName) ||
                (string?)item.Attribute("Include") == "@(_NetWasmNodeNetworkProviderFile)"))
            .ToArray();
        Assert.Equal(4, groups.Length);

        var root = Path.Combine(Path.GetTempPath(), "netwasm-node-providers");
        string File(string name) => Path.Combine(root, name);
        var project = new XDocument(new XElement(ns + "Project",
            new XElement(ns + "PropertyGroup",
                new XElement(ns + "_NetWasmNodeHttpProviderRoot", root),
                new XElement(ns + "_NetWasmNodeHttpProviderEntryPath", File("http.js")),
                new XElement(ns + "_NetWasmNodeHttpProviderFiles", $"{File("shared.js")};{File("lib/http-only.js")}"),
                new XElement(ns + "_NetWasmNodeSocketsProviderRoot", root),
                new XElement(ns + "_NetWasmNodeSocketsProviderEntryPath", File("sockets.js")),
                new XElement(ns + "_NetWasmNodeSocketsProviderFiles", $"{File("shared.js")};{File("workers/tcp.js")}")),
            new XElement(ns + "ItemGroup", imports.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(module => new XElement(ns + "_NetWasmDeploymentRequiredImportModule", new XAttribute("Include", module)))),
            new XElement(ns + "Target", new XAttribute("Name", "Network"), groups.Select(group => new XElement(group)))));
        using var reader = project.CreateReader();
        using var projects = new Microsoft.Build.Evaluation.ProjectCollection();
        var instance = new Microsoft.Build.Evaluation.Project(reader, null, null, projects).CreateProjectInstance();

        Assert.True(instance.Build("Network", Array.Empty<Microsoft.Build.Framework.ILogger>()));
        var artifacts = instance.GetItems("_NetWasmDeploymentArtifact")
            .Select(item => (Path: item.GetMetadataValue("RelativePath"), Role: item.GetMetadataValue("Role")))
            .OrderBy(item => item.Path, StringComparer.Ordinal)
            .ToArray();
        var wanted = expected.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.Split('='))
            .Select(parts => (Path: parts[0], Role: parts.Length > 1 ? parts[1] : "node-network-provider-file"))
            .OrderBy(item => item.Path, StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(wanted, artifacts);
    }

    [Theory]
    [InlineData("NetWasmSdkPrepareLocalDeployment", "NetWasmWriteExecutionRequestTask")]
    [InlineData("NetWasmSdkJsModuleSite", "NetWasmWritePageHostEntryTask")]
    [InlineData("NetWasmSdkJsModuleSite", "NetWasmWriteWorkerHostEntryTask")]
    [InlineData("NetWasmSdkWitWorkerSite", "NetWasmWriteWitWorkerHostEntryTask")]
    public void ExecutionConsumersShareTheCompleteArgumentVector(string targetName, string taskName)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        var target = Assert.Single(document.Descendants(ns + "Target"),
            element => (string?)element.Attribute("Name") == targetName);
        Assert.Contains("NetWasmSdkResolveExecutionArguments",
            ((string?)target.Attribute("DependsOnTargets"))!.Split(';'));
        // A JsModule writes a page host for the browser and one for Node.js.
        var tasks = target.Elements(ns + taskName).ToArray();
        Assert.NotEmpty(tasks);
        Assert.All(tasks, task => Assert.Equal("@(_NetWasmExecutionArgument)", (string?)task.Attribute("Arguments")));
    }

    // A distribution-built SDK reports its distribution's RID (arch-x64,
    // fedora.42-arm64, rhel.9-x64); the host tools and the host-qualified lock
    // file follow the portable RID every SDK reports beside it, and a musl host
    // stays unsupported.
    [Theory]
    [InlineData("arch-x64", "linux-x64", "linux-x64")]
    [InlineData("fedora.42-arm64", "linux-arm64", "linux-arm64")]
    [InlineData("rhel.9-x64", "linux-x64", "linux-x64")]
    [InlineData("ubuntu.24.04-x64", "linux-x64", "linux-x64")]
    [InlineData("osx-arm64", "osx-arm64", "osx-arm64")]
    [InlineData("win-arm64", "", "win-arm64")]
    [InlineData("alpine.3.22-x64", "linux-musl-x64", null)]
    [InlineData("linux-musl-arm64", "linux-musl-arm64", null)]
    public void HostToolsFollowThePortableSdkRuntimeIdentifier(
        string sdkRid, string portableRid, string? hostRid)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var props = LoadSdkTarget("NetWasm.Sdk.Tfm.props");
        var group = Assert.Single(props.Root!.Elements(ns + "PropertyGroup"),
            element => (string?)element.Attribute("Condition") == "'$(NetWasmGuestFramework)' == 'true'");
        var projectDocument = new XDocument(new XElement(ns + "Project",
            new XElement(ns + "PropertyGroup",
                new XElement(ns + "TargetFramework", "netwasm0.1"),
                new XElement(ns + "NetWasmGuestFramework", "true"),
                new XElement(ns + "OutputType", "Exe"),
                new XElement(ns + "RestorePackagesWithLockFile", "true"),
                new XElement(ns + "NETCoreSdkRuntimeIdentifier", sdkRid),
                new XElement(ns + "NETCoreSdkPortableRuntimeIdentifier", portableRid)),
            new XElement(group)));
        using var reader = projectDocument.CreateReader();
        using var projects = new Microsoft.Build.Evaluation.ProjectCollection();
        var project = new Microsoft.Build.Evaluation.Project(reader, null, null, projects);

        Assert.Equal(hostRid is null ? "" : $"NetWasm.HostTools.{hostRid}",
            project.GetPropertyValue("NetWasmHostToolsPackageId"));
        Assert.Equal(hostRid is null ? "" : $"packages.{hostRid}.lock.json",
            project.GetPropertyValue("NuGetLockFilePath"));
    }

    // The 10.0.1xx SDK, the only band Linux distributions package, cannot build a
    // netwasm0.1 project; such a build stops before restore and says which SDK
    // to install, naming distribution packages when the SDK reports a
    // distribution RID.
    [Theory]
    [InlineData("10.0.113", "arch-x64", "linux-x64", "Linux distribution packages")]
    [InlineData("10.0.112", "fedora.43-arm64", "linux-arm64", "Linux distribution packages")]
    [InlineData("10.0.112", "linux-x64", "linux-x64", "dotnet.microsoft.com/download")]
    [InlineData("10.0.302", "osx-arm64", "osx-arm64", "dotnet.microsoft.com/download")]
    [InlineData("10.0.300-preview.7.25380.1", "win-x64", "win-x64", "dotnet.microsoft.com/download")]
    [InlineData("10.0.303", "linux-x64", "linux-x64", null)]
    [InlineData("10.0.403", "rhel.9-x64", "linux-x64", null)]
    [InlineData("11.0.101", "osx-arm64", "osx-arm64", null)]
    public void SdkVersionValidationStopsSdksThatCannotRestoreTheFramework(
        string sdkVersion, string sdkRid, string portableRid, string? advice)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var props = LoadSdkTarget("NetWasm.Sdk.Tfm.props");
        var group = Assert.Single(props.Root!.Elements(ns + "PropertyGroup"),
            element => (string?)element.Attribute("Condition") == "'$(NetWasmGuestFramework)' == 'true'");
        var validation = Assert.Single(LoadSdkTarget("NetWasm.Toolchain.targets").Descendants(ns + "Target"),
            target => (string?)target.Attribute("Name") == "NetWasmSdkValidateSdkVersion");
        var projectDocument = new XDocument(new XElement(ns + "Project",
            new XElement(ns + "UsingTask", new XAttribute("TaskName", "Error"),
                new XAttribute("AssemblyFile", typeof(Microsoft.Build.Tasks.Error).Assembly.Location)),
            new XElement(ns + "PropertyGroup",
                new XElement(ns + "TargetFramework", "netwasm0.1"),
                new XElement(ns + "NetWasmGuestFramework", "true"),
                new XElement(ns + "NETCoreSdkVersion", sdkVersion),
                new XElement(ns + "NETCoreSdkRuntimeIdentifier", sdkRid),
                new XElement(ns + "NETCoreSdkPortableRuntimeIdentifier", portableRid)),
            new XElement(group),
            new XElement(validation)));
        using var reader = projectDocument.CreateReader();
        using var projects = new Microsoft.Build.Evaluation.ProjectCollection();
        var project = new Microsoft.Build.Evaluation.Project(reader, null, null, projects);
        var logger = new ValidationErrorLogger();

        var succeeded = project.CreateProjectInstance().Build("NetWasmSdkValidateSdkVersion", [logger]);

        Assert.Equal(advice is null, succeeded);
        if (advice is not null)
        {
            Assert.Equal(["NWSDK086"], logger.Codes);
            var message = Assert.Single(logger.Messages);
            Assert.Contains($"this build uses {sdkVersion} ({sdkRid})", message, StringComparison.Ordinal);
            Assert.Contains(advice, message, StringComparison.Ordinal);
        }
    }

    // Templates leave SDK selection to the user's dotnet; the SDK itself rejects
    // an SDK older than its minimum.
    [Fact]
    public void TheSdkValidatesTheMinimumSdkVersionThatTemplatesNoLongerPin()
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        Assert.Equal("10.0.303", (string?)LoadSdkTarget("NetWasm.Sdk.Tfm.props")
            .Descendants(ns + "_NetWasmMinimumSdkVersion").Single());
        Assert.Contains(LoadSdkTarget("NetWasm.Toolchain.targets").Descendants(ns + "Target"),
            target => (string?)target.Attribute("Name") == "NetWasmSdkValidateSdkVersion");
        var templates = Path.Combine(FindRepositoryRoot(), "src", "NetWasm.Templates", "content");
        Assert.Empty(Directory.EnumerateFiles(templates, "global.json", SearchOption.AllDirectories));
    }

    // Only the SDK version check reads the SDK's own RID, to name a
    // distribution-built SDK; every host decision uses the resolved host RID.
    [Fact]
    public void ToolchainTargetsDecideTheHostByTheResolvedHostRid()
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        document.Descendants(ns + "Target")
            .Single(target => (string?)target.Attribute("Name") == "NetWasmSdkValidateSdkVersion").Remove();
        var targets = document.ToString();

        Assert.DoesNotContain("NETCoreSdkRuntimeIdentifier", targets, StringComparison.Ordinal);
        Assert.Contains("HostRid=\"$(_NetWasmHostRid)\"", targets, StringComparison.Ordinal);
        Assert.Contains("development host ($(_NetWasmHostRid))", targets, StringComparison.Ordinal);
    }

    [Fact]
    public void SdkDiagnosticsUseUniqueCodesAcrossComposedTargets()
    {
        var repositoryRoot = FindRepositoryRoot();
        var targetFiles = new[]
        {
            FindSdkFile("Sdk.targets"),
            FindSdkFile("NetWasm.Toolchain.targets"),
            FindSdkFile("NetWasm.Barebones.targets"),
            FindSdkFile("NetWasm.BarebonesPackages.targets"),
            Path.Combine(
                repositoryRoot,
                "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"),
            Path.Combine(
                repositoryRoot,
                "src/NetWasm.Runtime.Pack/buildTransitive/NetWasm.Runtime.Pack.targets"),
        };
        var errorName = XName.Get(
            "Error",
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var codes = targetFiles
            .SelectMany(file => XDocument.Load(file).Descendants(errorName))
            .Select(error => (string?)error.Attribute("Code"))
            .Where(code => code is not null)
            .ToArray();

        Assert.Contains("NWSDK037", codes);
        Assert.Contains("NWSDK038", codes);
        Assert.Contains("NWSDK039", codes);
        Assert.Contains("NWSDK139", codes);
        Assert.DoesNotContain(codes
            .GroupBy(code => code, StringComparer.Ordinal)
, group => group.Count() > 1);
    }

    // The build tasks' codes and the targets' warnings too, which features written side by side can give the same number.
    [Fact]
    public void ABuildTaskAndTheTargetsShareNoNewDiagnosticCode()
    {
        var source = Path.Combine(FindRepositoryRoot(), "src");
        string[] projects = ["NetWasm.Sdk", "NetWasm.Compiler.Tasks", "NetWasm.Hosting.Build", "NetWasm.Runtime.Pack"];
        var uses = projects
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(source, project), "*", SearchOption.AllDirectories))
            .Where(static file => Path.GetExtension(file) is ".cs" or ".targets" &&
                !file.Split(Path.DirectorySeparatorChar).Any(static part => part is "obj" or "bin"))
            .SelectMany(static file => Regex
                .Matches(File.ReadAllText(file), Path.GetExtension(file) == ".cs" ? "\"(NWSDK[0-9]{3})" : " Code=\"(NWSDK[0-9]{3})\"")
                .Select(match => (Code: match.Groups[1].Value, File: Path.GetFileName(file))))
            .Distinct();

        Assert.Equal(
            SharedCodes,
            uses.GroupBy(static use => use.Code, StringComparer.Ordinal)
                .Where(static group => group.Count() > 1)
                .Select(static group => group.Key)
                .Order(StringComparer.Ordinal));
    }

    // The package carries the barebones System library where the SDK looks for it, and its own path runs nwc and Node.js only.
    [Fact]
    public void BarebonesProjectsCompileAgainstThePackagesOwnSystemLibrary()
    {
        var root = FindRepositoryRoot();
        var package = XDocument.Load(Path.Combine(root, "src/NetWasm.Sdk/NetWasm.Sdk.csproj"));
        var targets = XDocument.Load(FindSdkFile("NetWasm.Barebones.targets"));
        var ns = targets.Root!.Name.Namespace;

        Assert.Contains(package.Descendants("None"), item => (string?)item.Attribute("PackagePath") == "barebones/NetWasm.CoreLib.dll");
        Assert.Contains(package.Descendants("None"), item => (string?)item.Attribute("PackagePath") == "Sdk/NetWasm.Barebones.targets");
        Assert.Contains(targets.Descendants(ns + "_NetWasmBarebonesLibrary"),
            library => library.Value == "$(NetWasmSdkPackageRoot)/barebones/NetWasm.CoreLib.dll");
        var compile = Assert.Single(targets.Descendants(ns + "NetWasmCompileTask"));
        Assert.Equal("true", (string?)compile.Attribute("Barebones"));
        Assert.Equal("true", (string?)compile.Attribute("CompileAsLibrary"));
        Assert.Null(compile.Attribute("WitPath"));
        // The program's archives, with those of the projects it references and the package's own, are linked into its module and rebuild it.
        Assert.Contains(targets.Descendants(ns + "_NetWasmBarebonesNativeLibrary"),
            library => (string?)library.Attribute("Include") == "@(NativeLibrary)" && library.Attribute("Condition") is null);
        Assert.Equal("@(_NetWasmBarebonesNativeLibrary)", (string?)compile.Attribute("NativeLibraries"));
        Assert.Contains("@(_NetWasmBarebonesNativeLibrary)", (string?)compile.Parent!.Attribute("Inputs"), StringComparison.Ordinal);
        Assert.Contains(targets.Descendants(ns + "Target"), target => (string?)target.Attribute("DependsOnTargets") == "NetWasmGetNativeLibraries"
            && target.Elements(ns + "Error").Any(error => (string?)error.Attribute("Code") == "NWSDK122"));
        // A component is that module wrapped, without a runtime module, and wrapped again when its world changes.
        var wrap = Assert.Single(targets.Descendants(ns + "NetWasmComponentizeTask"));
        Assert.Equal("true", (string?)wrap.Attribute("Barebones"));
        Assert.Null(wrap.Attribute("RuntimeModulePath"));
        Assert.Equal((string?)compile.Attribute("CoreModulePath"), (string?)wrap.Attribute("CoreModulePath"));
        Assert.Contains("@(_NetWasmBarebonesWitFile)", (string?)wrap.Parent!.Attribute("Inputs"), StringComparison.Ordinal);
        Assert.Equal("$(NetWasmNodePath)", Assert.Single(targets.Descendants(ns + "RunCommand")).Value);
    }

    // A package's barebones folder takes the place of its lib, one without it is an error, and a barebones library packs into that folder.
    [Fact]
    public void BarebonesProjectsTakeAndMakePackagesWithABarebonesFolder()
    {
        var package = XDocument.Load(Path.Combine(FindRepositoryRoot(), "src/NetWasm.Sdk/NetWasm.Sdk.csproj"));
        var targets = XDocument.Load(FindSdkFile("NetWasm.BarebonesPackages.targets"));
        var ns = targets.Root!.Name.Namespace;
        var import = Assert.Single(XDocument.Load(FindSdkFile("Sdk.targets")).Descendants(ns + "Import"),
            static item => ((string?)item.Attribute("Project"))!.EndsWith("NetWasm.BarebonesPackages.targets", StringComparison.Ordinal));

        Assert.Contains(package.Descendants("None"), item => (string?)item.Attribute("PackagePath") == "Sdk/NetWasm.BarebonesPackages.targets");
        Assert.Equal("'$(_NetWasmBarebones)' == 'true'", (string?)import.Attribute("Condition"));
        Assert.Equal("NWSDK130", (string?)Assert.Single(targets.Descendants(ns + "Error")).Attribute("Code"));
        foreach (string item in (string[])["ReferencePath", "ReferencePathWithRefAssemblies"])
        {
            Assert.Equal(["@(_NetWasmPackageAssembly)", "@(_NetWasmBarebonesPackageAssembly)"],
                targets.Descendants(ns + item).Select(static change => (string?)change.Attribute("Remove") ?? (string?)change.Attribute("Include")));
        }

        Assert.All(targets.Descendants(ns + "TfmSpecificPackageFile"), static file => Assert.Equal("barebones", (string?)file.Attribute("PackagePath")));
        Assert.Equal("false", Assert.Single(targets.Descendants(ns + "IncludeBuildOutput")).Value);
    }

    [Fact]
    public void RuntimePackDefersOutputPathsAndAlwaysRunsContentValidation()
    {
        var repositoryRoot = FindRepositoryRoot();
        var targetNamespace = XNamespace.Get(
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var props = XDocument.Load(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Runtime.Pack/buildTransitive/NetWasm.Runtime.Pack.props"));
        var targets = XDocument.Load(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Runtime.Pack/buildTransitive/NetWasm.Runtime.Pack.targets"));

        Assert.Empty(props.Descendants(
            targetNamespace + "NetWasmRuntimePackMaterializedPath"));
        Assert.Empty(props.Descendants(
            targetNamespace + "NetWasmRuntimePackLogDirectory"));
        Assert.Empty(props.Descendants(
            targetNamespace + "NetWasmRuntimePackMaterializationIdentityPath"));

        var resolver = Assert.Single(targets.Descendants(
            targetNamespace + "Target"), target =>
            (string?)target.Attribute("Name") == "NetWasmRuntimePackResolveOutputPaths");
        Assert.Contains("$(NetWasmIntermediateOutputPath)",
            resolver.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);

        Assert.Contains("NetWasmRuntimePackMaterializationIdentityPath",
            resolver.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);

        var identity = Assert.Single(targets.Descendants(
            targetNamespace + "Target"), candidate =>
            (string?)candidate.Attribute("Name") ==
            "NetWasmRuntimePackWriteMaterializationIdentity");
        Assert.Contains("NetWasmRuntimePackResolveOutputPaths",
            (string?)identity.Attribute("DependsOnTargets"),
            StringComparison.Ordinal);
        var identityWriter = Assert.Single(identity.Descendants(
            targetNamespace + "WriteLinesToFile"));
        Assert.Equal("true", (string?)identityWriter.Attribute("WriteOnlyWhenDifferent"));
        Assert.Contains("garbageCollector=$(NetWasmGarbageCollector)",
            (string?)identityWriter.Attribute("Lines"), StringComparison.Ordinal);

        var materialize = Assert.Single(targets.Descendants(
            targetNamespace + "Target"), candidate =>
            (string?)candidate.Attribute("Name") == "NetWasmRuntimePackMaterialize");
        Assert.Contains("NetWasmRuntimePackWriteMaterializationIdentity",
            (string?)materialize.Attribute("DependsOnTargets"),
            StringComparison.Ordinal);
        Assert.Null(materialize.Attribute("Inputs"));
        Assert.Null(materialize.Attribute("Outputs"));
        var materializer = Assert.Single(materialize.Descendants(
            targetNamespace + "RuntimeMaterializationTask"));
        Assert.Equal("$(NetWasmGarbageCollector)", (string?)materializer.Attribute("GarbageCollector"));
        var materializerOutput = Assert.Single(materializer.Elements(
            targetNamespace + "Output"));
        Assert.Equal("RuntimeModules",
            (string?)materializerOutput.Attribute("TaskParameter"));
        Assert.Equal("_NetWasmRuntimePackMaterialization",
            (string?)materializerOutput.Attribute("ItemName"));

        var clean = Assert.Single(targets.Descendants(
            targetNamespace + "Target"), candidate =>
            (string?)candidate.Attribute("Name") ==
            "NetWasmRuntimePackCleanMaterializedRuntime");
        Assert.Contains("NetWasmRuntimePackResolveOutputPaths",
            (string?)clean.Attribute("DependsOnTargets"),
            StringComparison.Ordinal);
        Assert.Contains("$(NetWasmRuntimePackMaterializationIdentityPath)",
            clean.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);
    }

    // MSBuild on .NET runs NetWasm's .NET tasks in its own process: a
    // task host of their own for each task cost a process start, many times in every build. MSBuild
    // on .NET Framework (Visual Studio's) cannot load them, so it, or a build that asks, keeps the
    // .NET task host.
    [Theory]
    [InlineData("src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets")]
    [InlineData("src/NetWasm.Runtime.Pack/buildTransitive/NetWasm.Runtime.Pack.targets")]
    [InlineData("src/NetWasm.Hosting.Build/buildTransitive/NetWasm.Hosting.Build.targets")]
    [InlineData("src/NetWasm.Sdk/Sdk/Sdk.targets")]
    public void BuildTasksRunInMsBuildOnDotNetAndInATaskHostElsewhere(string path)
    {
        var targetNamespace = XNamespace.Get(
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var targets = XDocument.Load(Path.Combine(FindRepositoryRoot(), path));
        var factory = Assert.Single(targets.Root!.Elements(targetNamespace + "PropertyGroup")
            .Elements(targetNamespace + "_NetWasmBuildTaskFactory"));
        Assert.Equal("TaskHostFactory", factory.Value);
        Assert.Equal("'$(MSBuildRuntimeType)' != 'Core' OR '$(NetWasmIsolateBuildTasks)' == 'true'",
            (string?)factory.Attribute("Condition"));
    }

    // An IDE's or dotnet watch's design-time build runs Compile to read the compiler's command
    // line; it resolves no build environment, so it compiles no module and materializes no runtime.
    [Theory]
    [InlineData("src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets", "NetWasmCompileCoreModule")]
    [InlineData("src/NetWasm.Runtime.Pack/buildTransitive/NetWasm.Runtime.Pack.targets", "NetWasmRuntimePackMaterialize")]
    [InlineData("src/NetWasm.Sdk/Sdk/NetWasm.Toolchain.targets", "NetWasmSdkResolveBuildEnvironment")]
    [InlineData("src/NetWasm.Sdk/Sdk/NetWasm.Toolchain.targets", "NetWasmSdkComponentize")]
    public void DesignTimeBuildsCompileNoModule(string path, string targetName)
    {
        var targetNamespace = XNamespace.Get(
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var targets = XDocument.Load(Path.Combine(FindRepositoryRoot(), path));
        var target = Assert.Single(targets.Descendants(targetNamespace + "Target"),
            candidate => (string?)candidate.Attribute("Name") == targetName);
        Assert.Contains("'$(DesignTimeBuild)' != 'true'", (string?)target.Attribute("Condition"),
            StringComparison.Ordinal);
    }

    // A project, or the environment, says where the runtimes that projects share are kept, and whether any are.
    [Fact]
    public void TheRuntimeBuildTakesTheSharedCachesFolder()
    {
        var targets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src/NetWasm.Runtime.Pack/buildTransitive/NetWasm.Runtime.Pack.targets"));
        var task = Assert.Single(targets.Descendants(
            XName.Get("RuntimeMaterializationTask", "http://schemas.microsoft.com/developer/msbuild/2003")));

        Assert.Equal("$(NetWasmRuntimeSharedCacheDirectory)", (string?)task.Attribute("SharedCacheDirectory"));
        Assert.Equal("$(MSBuildProjectDirectory)", (string?)task.Attribute("ProjectDirectory"));
    }

    // The compiler gets the NetWasm.App implementations the program's assemblies reach, both when it compiles
    // and when the build validates its artifacts, and a change to them recompiles the module.
    [Fact]
    public void CompilerGetsTheFrameworkAssembliesTheProgramReaches()
    {
        var targetNamespace = XNamespace.Get("http://schemas.microsoft.com/developer/msbuild/2003");
        var compilerTargets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        XElement Target(string name) => Assert.Single(compilerTargets.Descendants(targetNamespace + "Target"),
            target => (string?)target.Attribute("Name") == name);
        var selection = Target("NetWasmSelectFrameworkAssemblies");
        var task = Assert.Single(selection.Descendants(targetNamespace + "NetWasmSelectFrameworkAssembliesTask"));
        var compilation = Target("NetWasmCompileCoreModule");
        var validation = Target("NetWasmValidateCompilerArtifacts");

        Assert.Equal("@(NetWasmFrameworkAssembly)", (string?)task.Attribute("FrameworkAssemblies"));
        Assert.Equal("@(_NetWasmProgramAssembly)", (string?)task.Attribute("ProgramAssemblies"));
        // A netstandard package reaches the owners netstandard.dll forwards to.
        Assert.Equal("@(_NetWasmMetadataFacadeReference)", (string?)task.Attribute("Facades"));
        Assert.Contains("NetWasmWriteCompilationIdentity", ((string?)selection.Attribute("DependsOnTargets"))!.Split(';'));
        Assert.Contains(compilerTargets.Descendants(targetNamespace + "UsingTask"), usingTask =>
            (string?)usingTask.Attribute("TaskName") == "NetWasm.Compiler.Tasks.MsBuild.NetWasmSelectFrameworkAssembliesTask");
        foreach (var dependent in new[] { compilation, validation })
        {
            Assert.Contains("NetWasmSelectFrameworkAssemblies",
                ((string?)dependent.Attribute("DependsOnTargets"))!.Split(';'));
        }
        Assert.Contains("@(_NetWasmFrameworkLinkReference)", (string?)compilation.Attribute("Inputs"), StringComparison.Ordinal);
        Assert.Contains(compilation.Descendants(targetNamespace + "_NetWasmManagedLinkReference"), item =>
            (string?)item.Attribute("Include") == "@(_NetWasmFrameworkLinkReference)");
        Assert.Contains(validation.Descendants(targetNamespace + "_NetWasmValidationManagedLinkReference"), item =>
            (string?)item.Attribute("Include") == "@(_NetWasmFrameworkLinkReference)");
        // A package's copy of a framework assembly that the framework's version replaces leaves both link sets.
        Assert.Contains(task.Elements(targetNamespace + "Output"), output =>
            (string?)output.Attribute("TaskParameter") == "DisplacedAssemblies" &&
            (string?)output.Attribute("ItemName") == "_NetWasmDisplacedProgramAssembly");
        Assert.Contains(compilation.Descendants(targetNamespace + "_NetWasmManagedLinkReference"), item =>
            (string?)item.Attribute("Remove") == "@(_NetWasmDisplacedProgramAssembly)");
        Assert.Contains(validation.Descendants(targetNamespace + "_NetWasmValidationManagedLinkReference"), item =>
            (string?)item.Attribute("Remove") == "@(_NetWasmDisplacedProgramAssembly)");
    }

    // A running app holds objects of an assembly after the edit that removes its last use, so hot-reload builds select what
    // the build before selected as well.
    [Fact]
    public void HotReloadBuildsKeepTheFrameworkAssembliesOfTheBuildBefore()
    {
        var targetNamespace = XNamespace.Get("http://schemas.microsoft.com/developer/msbuild/2003");
        var selection = Assert.Single(XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"))
            .Descendants(targetNamespace + "Target"), target => (string?)target.Attribute("Name") == "NetWasmSelectFrameworkAssemblies");
        var steps = selection.Elements().ToList();
        XElement Step(string name) => Assert.Single(steps, step => step.Name.LocalName == name);
        var (read, select, write) = (Step("ReadLinesFromFile"), Step("NetWasmSelectFrameworkAssembliesTask"), Step("WriteLinesToFile"));

        Assert.Equal((string?)read.Attribute("File"), (string?)write.Attribute("File"));
        Assert.Equal("@(_NetWasmKeptFrameworkAssembly)", (string?)select.Attribute("KeptAssemblies"));
        Assert.Equal("_NetWasmKeptFrameworkAssembly", (string?)Assert.Single(read.Elements()).Attribute("ItemName"));
        Assert.Equal("@(_NetWasmFrameworkLinkReference->'%(Filename)')", (string?)write.Attribute("Lines"));
        Assert.All(new[] { read, write }, step => Assert.Equal("'$(NetWasmHotReload)' == 'true'", (string?)step.Attribute("Condition")));
        Assert.True(steps.IndexOf(read) < steps.IndexOf(select) && steps.IndexOf(select) < steps.IndexOf(write));
    }

    // Constant regex patterns become an assembly of generated code and a list of calls that use it, at O1 to Oz and unless
    // the project says NetWasmBuildTimeRegex=false. Both reach the compile and its up-to-date check, and the compilation's
    // identity says so; a program without such a pattern builds as it does without the step.
    [Fact]
    public void CompilerGetsTheCodeOfConstantRegexPatterns()
    {
        var targetNamespace = XNamespace.Get("http://schemas.microsoft.com/developer/msbuild/2003");
        var compilerTargets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        XElement Target(string name) => Assert.Single(compilerTargets.Descendants(targetNamespace + "Target"),
            target => (string?)target.Attribute("Name") == name);
        string[] Dependencies(string name) => ((string?)Target(name).Attribute("DependsOnTargets"))!.Split(';');
        XElement Property(string name) => Assert.Single(compilerTargets.Descendants(targetNamespace + name));

        Assert.Equal(("true", "'$(NetWasmBuildTimeRegex)' == ''"),
            (Property("NetWasmBuildTimeRegex").Value, (string?)Property("NetWasmBuildTimeRegex").Attribute("Condition")));
        Assert.Equal("'$(NetWasmBuildTimeRegex)' == 'true' AND '$(_NetWasmCanonicalOptimization)' != 'O0' AND '$(_NetWasmCanonicalOptimization)' != 'None'",
            (string?)Property("_NetWasmCompilesConstantRegexes").Attribute("Condition"));
        var generate = Target("NetWasmGenerateConstantRegexes");
        Assert.Contains("'$(_NetWasmCompilesConstantRegexes)' == 'true'", (string?)generate.Attribute("Condition"), StringComparison.Ordinal);
        Assert.Contains("'$(DesignTimeBuild)' != 'true'", (string?)generate.Attribute("Condition"), StringComparison.Ordinal);
        Assert.Equal(["NetWasmWriteConstantRegexDeclarations", "NetWasmCompileConstantRegexes"], Dependencies("NetWasmGenerateConstantRegexes"));
        Assert.Contains("NetWasmGenerateConstantRegexes", Dependencies("NetWasmWriteCompilationIdentity"));
        Assert.Contains("NetWasmWriteRegexCallReplacements", Dependencies("NetWasmCompileCoreModule"));
        Assert.Contains(compilerTargets.Descendants(targetNamespace + "_NetWasmCompilationIdentityLine"), line =>
            (string?)line.Attribute("Include") == "callReplacements=$(_NetWasmRegexCallReplacements)" &&
            (string?)line.Attribute("Condition") == "'$(_NetWasmRegexCallReplacements)' != ''");
        Assert.Contains("$(_NetWasmRegexAssembly);$(_NetWasmRegexCallReplacements)",
            (string?)Target("NetWasmCompileCoreModule").Attribute("Inputs"), StringComparison.Ordinal);
        Assert.Equal("$(_NetWasmRegexCallReplacements)",
            (string?)Assert.Single(compilerTargets.Descendants(targetNamespace + "NetWasmCompileTask")).Attribute("CallReplacementsPath"));
        foreach (var item in new[] { "_NetWasmManagedLinkReference", "_NetWasmValidationManagedLinkReference", "_NetWasmProgramAssembly" })
            Assert.Contains(compilerTargets.Descendants(targetNamespace + item),
                reference => (string?)reference.Attribute("Include") == "$(_NetWasmRegexAssembly)");
        // A package's copy of a framework assembly that the framework's version replaces is not in the program.
        Assert.Contains(Target("NetWasmWriteRegexCallReplacements").Descendants(targetNamespace + "_NetWasmRegexCaller"), item =>
            (string?)item.Attribute("Remove") == "$(_NetWasmRegexAssembly);@(_NetWasmDisplacedProgramAssembly)");
        // .NET's own generator, from the framework reference pack, and the project's compiler.
        var compiler = Assert.Single(Target("NetWasmCompileConstantRegexes").Descendants(targetNamespace + "Csc"));
        Assert.Equal("@(_NetWasmRegexGenerator)", (string?)compiler.Attribute("Analyzers"));
        Assert.Equal("$(CscToolPath)", (string?)compiler.Attribute("ToolPath"));
        Assert.Equal("true", (string?)compiler.Attribute("Deterministic"));
        foreach (var task in new[] { "NetWasmWriteConstantRegexDeclarationsTask", "NetWasmWriteRegexCallReplacementsTask" })
            Assert.Contains(compilerTargets.Descendants(targetNamespace + "UsingTask"),
                usingTask => (string?)usingTask.Attribute("TaskName") == "NetWasm.Compiler.Tasks.MsBuild." + task);
    }

    // The compiler's metadata facades are the framework reference views and NetWasm.App.Ref's facades: its assemblies
    // with no NetWasm.App implementation (netstandard.dll, System.Runtime.dll), which forward each type to CoreLib or
    // the NetWasm.App library that owns it.
    [Fact]
    public void CompilerTakesNetWasmAppRefsFacades()
    {
        var targetNamespace = XNamespace.Get("http://schemas.microsoft.com/developer/msbuild/2003");
        var compilerTargets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        var views = Assert.Single(compilerTargets.Descendants(targetNamespace + "_NetWasmMetadataFacadeReference"),
            item => (string?)item.Attribute("Include") == "@(ReferencePath)");
        Assert.Equal("'%(ReferencePath.NetWasmMetadataReference)' == 'true'", (string?)views.Attribute("Condition"));
        var appRef = Assert.Single(compilerTargets.Descendants(targetNamespace + "_NetWasmAppRefFacade"),
            item => (string?)item.Attribute("Include") == "@(ReferencePath)");
        Assert.Equal("'%(ReferencePath.NuGetPackageId)' == 'NetWasm.App.Ref'", (string?)appRef.Attribute("Condition"));
        var implemented = Assert.Single(compilerTargets.Descendants(targetNamespace + "_NetWasmAppRefFacade"),
            item => item.Attribute("Remove") is not null && (string?)item.Attribute("MatchOnMetadata") == "NetWasmAssemblyName");
        Assert.Equal("@(_NetWasmImplementedAssembly)", (string?)implemented.Attribute("Remove"));
        Assert.Contains(compilerTargets.Descendants(targetNamespace + "_NetWasmMetadataFacadeReference"),
            item => (string?)item.Attribute("Include") == "@(_NetWasmAppRefFacade)");
    }

    // A package's satellite resource assemblies share an identity (ca/Hangfire.Core.resources.dll and its siblings)
    // and NetWasm's invariant globalization never loads them, so no copy-local compiler input includes them.
    [Fact]
    public void CompilerInputsLeaveOutSatelliteResourceAssemblies()
    {
        var targetNamespace = XNamespace.Get("http://schemas.microsoft.com/developer/msbuild/2003");
        var compilerTargets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(), "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        var inputs = compilerTargets.Descendants()
            .Where(item => item.Name.Namespace == targetNamespace && (string?)item.Attribute("Include") == "@(ReferenceCopyLocalPaths)" &&
                ((string?)item.Attribute("Condition") ?? "").Contains("'.dll'", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(3, inputs.Length);
        Assert.All(inputs, item => Assert.Contains("'%(ReferenceCopyLocalPaths.Culture)' == ''",
            (string?)item.Attribute("Condition"), StringComparison.Ordinal));
    }

    [Fact]
    public void PublishRehydratesVerifiedCompilerArtifactState()
    {
        var targetNamespace = XNamespace.Get(
            "http://schemas.microsoft.com/developer/msbuild/2003");
        var compilerTargets = XDocument.Load(Path.Combine(
            FindRepositoryRoot(),
            "src/NetWasm.Compiler.Tasks/buildTransitive/NetWasm.Compiler.Tasks.targets"));
        var compilation = Assert.Single(compilerTargets.Descendants(
            targetNamespace + "Target"), target =>
            (string?)target.Attribute("Name") == "NetWasmCompileCoreModule");
        var compilationReplacement = Assert.Single(compilation.Descendants(
            targetNamespace + "ItemGroup"), group =>
            group.Elements(targetNamespace + "NetWasmArtifact")
                .Any(item => item.Attribute("Remove") is not null));
        Assert.Contains("_NetWasmResolvedArtifact",
            (string?)compilationReplacement.Attribute("Condition"),
            StringComparison.Ordinal);

        var validation = Assert.Single(compilerTargets.Descendants(
            targetNamespace + "Target"), target =>
            (string?)target.Attribute("Name") == "NetWasmValidateCompilerArtifacts");

        Assert.DoesNotContain("NoBuild", (string?)validation.Attribute("Condition"),
            StringComparison.Ordinal);
        Assert.Contains("'$(NetWasmSemanticBuildId)' == ''",
            (string?)validation.Attribute("Condition"),
            StringComparison.Ordinal);
        Assert.Single(validation.Descendants(
            targetNamespace + "NetWasmValidateArtifactTask"));
        Assert.Contains("SemanticBuildId",
            validation.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);
        Assert.Contains("_NetWasmValidationManagedLinkReference",
            validation.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);
        Assert.DoesNotContain("References=\"@(_NetWasmManagedLinkReference)\"",
            validation.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);
        Assert.Contains("_NetWasmValidatedArtifact",
            validation.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);
        var validationReplacement = Assert.Single(validation.Descendants(
            targetNamespace + "ItemGroup"), group =>
            group.Elements(targetNamespace + "NetWasmArtifact")
                .Any(item => item.Attribute("Remove") is not null));
        Assert.Contains("_NetWasmValidatedArtifact",
            (string?)validationReplacement.Attribute("Condition"),
            StringComparison.Ordinal);

        var sdkTargets = LoadSdkTarget("NetWasm.Toolchain.targets");
        var preparation = Assert.Single(sdkTargets.Descendants(
            targetNamespace + "Target"), target =>
            (string?)target.Attribute("Name") == "NetWasmSdkPrepareLocalDeployment");
        Assert.Contains("NetWasmValidateCompilerArtifacts",
            (string?)preparation.Attribute("DependsOnTargets"),
            StringComparison.Ordinal);
    }

    // A plain build of an application prepares no Node.js host; dotnet run prepares it in the call that computes its
    // command, resolving references first without building referenced projects, and a test project or browser
    // application prepares it as it builds. Every path resolves the build environment before the no-build check.
    [Fact]
    public void TheNodeHostIsPreparedForRunTestAndPublishNotForEveryBuild()
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var targets = LoadSdkTarget("NetWasm.Toolchain.targets").Descendants(ns + "Target").ToArray();
        XElement Target(string name) => Assert.Single(targets, target => (string?)target.Attribute("Name") == name);
        string[] DependsOn(XElement target) => ((string?)target.Attribute("DependsOnTargets") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries);

        var preparation = Target("NetWasmSdkPrepareLocalDeployment");
        Assert.Null(preparation.Attribute("AfterTargets"));
        Assert.Equal(["NetWasmSdkResolveBuildEnvironment", "NetWasmSdkValidateFinalArtifactForNoBuild"],
            DependsOn(preparation).Take(2));

        var inBuild = Target("_NetWasmPrepareHostInBuild");
        Assert.Equal("NetWasmSdkComponentize", (string?)inBuild.Attribute("AfterTargets"));
        Assert.Equal(["NetWasmSdkPrepareLocalDeployment"], DependsOn(inBuild));
        Assert.Contains("'$(_NetWasmPrepareHostOnBuild)' == 'true'", (string?)inBuild.Attribute("Condition"),
            StringComparison.Ordinal);
        Assert.Contains("'$(NoBuild)' != 'true'", (string?)inBuild.Attribute("Condition"), StringComparison.Ordinal);

        var forRun = Target("_NetWasmPrepareHostForRun");
        Assert.Equal("ComputeRunArguments", (string?)forRun.Attribute("BeforeTargets"));
        // References resolve as a no-build publish resolves them: as a build, without building referenced projects.
        Assert.Equal(["BuildOnlySettings", "_PreventProjectReferencesFromBuilding", "ResolveReferences",
            "NetWasmSdkPrepareLocalDeployment"], DependsOn(forRun));
        Assert.Contains("'$(_NetWasmPrepareHostOnBuild)' != 'true'", (string?)forRun.Attribute("Condition"),
            StringComparison.Ordinal);

        var publish = Target("NetWasmSdkPublishPortable");
        Assert.Contains("NetWasmSdkPrepareLocalDeployment", DependsOn(publish));
    }

    // A no-build publish prepares the deployment where it asks for it, and componentizes inside that preparation: the
    // build's hook, which prepares the deployment after componentizing, stands aside then (MSB4006 otherwise). In a
    // build the hook prepares it. Either way it is prepared once. The wiring is the SDK's; the targets do nothing else.
    [Theory]
    [InlineData("NetWasmSdkPrepareLocalDeployment", true)]
    [InlineData("NetWasmSdkComponentize", false)]
    public void TheDeploymentIsPreparedOnceByABuildOrANoBuildPublish(string entry, bool noBuild)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var targets = LoadSdkTarget("NetWasm.Toolchain.targets").Descendants(ns + "Target").ToArray();
        XElement Wiring(string name) => new(ns + "Target",
            Assert.Single(targets, target => (string?)target.Attribute("Name") == name).Attributes());
        var preparation = Wiring("NetWasmSdkPrepareLocalDeployment");
        preparation.Add(new XElement(ns + "ItemGroup", new XElement(ns + "_Prepared", new XAttribute("Include", "once"))));
        var dependencies = ((string?)preparation.Attribute("DependsOnTargets") ?? string.Empty)
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(name => new XElement(ns + "Target", new XAttribute("Name", name)));
        var project = new XDocument(new XElement(ns + "Project",
            new XElement(ns + "PropertyGroup",
                new XElement(ns + "NetWasmGuestFramework", "true"),
                new XElement(ns + "OutputType", "Exe"),
                new XElement(ns + "_NetWasmPrepareHostOnBuild", "true")),
            preparation,
            Wiring("_NetWasmPrepareHostInBuild"),
            dependencies));
        using var reader = project.CreateReader();
        using var projects = new Microsoft.Build.Evaluation.ProjectCollection(
            noBuild ? new Dictionary<string, string> { ["NoBuild"] = "true" } : null);
        var instance = new Microsoft.Build.Evaluation.Project(reader, null, null, projects).CreateProjectInstance();
        var logger = new ValidationErrorLogger();

        Assert.True(instance.Build(entry, [logger]), string.Join(Environment.NewLine, logger.Messages));
        Assert.Empty(logger.Codes);
        Assert.Single(instance.GetItems("_Prepared"));
    }

    // A command's asynchronous Main needs no contract setting: the toolchain packages every
    // command with its command world (netwasm:command, wasi:cli's command with wasi:http's
    // client) and compiles it against the platform world.
    [Fact]
    public void ToolchainTargetBuildsEveryCommandWithOneWorld()
    {
        var document = LoadSdkTarget("NetWasm.Toolchain.targets");
        var source = document.ToString(SaveOptions.DisableFormatting);

        Assert.Contains("wit-packages", source, StringComparison.Ordinal);
        Assert.Contains("command.wit.wasm", source, StringComparison.Ordinal);
        Assert.Contains("compiler.wit.wasm", source, StringComparison.Ordinal);
        Assert.DoesNotContain("async-command", source, StringComparison.Ordinal);
        Assert.DoesNotContain("async-http-command", source, StringComparison.Ordinal);
        Assert.DoesNotContain("async-platform", source, StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmToolchainWitRoot", source, StringComparison.Ordinal);
        var compilerWorlds = document.Descendants(XName.Get("NetWasmCompilerWitWorld",
            "http://schemas.microsoft.com/developer/msbuild/2003")).ToArray();
        Assert.Contains(compilerWorlds, world => world.Value == "netwasm:platform@1.0.0/platform");
        Assert.DoesNotContain("NetWasmComponentContract", source, StringComparison.Ordinal);
    }

    [Fact]
    public void CompilerPlatformWorldsDescribeRandomnessWithoutASeparateCapabilityMode()
    {
        var repositoryRoot = FindRepositoryRoot();
        var world = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "wit/netwasm-platform-1.0.0/world.wit"));

        // One platform world, on WASI 0.3.2.
        Assert.Equal(1, world.Split(
            "import wasi:random/random@0.3.2;",
            StringSplitOptions.None).Length - 1);
        Assert.DoesNotContain("cryptographic-platform", world,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TargetFrameworkContractSuppressesOnlyTheIncompatibleCharacterLookupAnalyzer()
    {
        var document = LoadSdkTarget("NetWasm.Sdk.Tfm.props");
        var source = document.ToString(SaveOptions.DisableFormatting);
        var analyzerConfiguration = File.ReadAllText(FindSdkFile("NetWasm.Sdk.Analyzers.globalconfig"));

        Assert.Contains("NetWasm.Sdk.Analyzers.globalconfig", source, StringComparison.Ordinal);
        Assert.DoesNotContain("<NoWarn>", source, StringComparison.Ordinal);
        Assert.Contains("dotnet_diagnostic.CA1847.severity = none", analyzerConfiguration, StringComparison.Ordinal);
        Assert.Contains("dotnet_diagnostic.CA1865.severity = none", analyzerConfiguration, StringComparison.Ordinal);
        Assert.Contains("dotnet_diagnostic.CA1866.severity = none", analyzerConfiguration, StringComparison.Ordinal);
        Assert.Contains("dotnet_diagnostic.CA1867.severity = none", analyzerConfiguration, StringComparison.Ordinal);
    }

    [Fact]
    public void InfrastructurePackageTargetsHonorNoBuildWithoutInvokingBuildTargets()
    {
        var repositoryRoot = FindRepositoryRoot();
        var guardedTargets = new (string Path, string Target)[]
        {
            ("eng/NetWasm.DeterministicPackageArchive.targets",
                "ResolveNetWasmDeterministicPackageArchiveTask"),
            ("src/NetWasm.Compiler.Tasks/NetWasm.Compiler.Tasks.csproj",
                "ResolveNetWasmCompilerTasksPackTask"),
            ("src/NetWasm.Hosting/NetWasm.Hosting.csproj",
                "ResolveNetWasmHostingPackTask"),
            ("src/NetWasm.Hosting.Build/NetWasm.Hosting.Build.csproj",
                "ResolveNetWasmHostingBuildPackTask"),
            ("src/NetWasm.Templates/NetWasm.Templates.csproj",
                "ResolveNetWasmTemplatesPackTask"),
            ("src/NetWasm.Toolchain/NetWasm.Toolchain.csproj",
                "ResolveNetWasmToolchainPackTask"),
        };

        foreach (var (path, targetName) in guardedTargets)
        {
            var document = XDocument.Load(Path.Combine(repositoryRoot, path));
            var target = Assert.Single(document.Descendants("Target"), candidate =>
                (string?)candidate.Attribute("Name") == targetName);
            Assert.Contains("'$(NoBuild)' != 'true'",
                (string?)target.Attribute("Condition"), StringComparison.Ordinal);
        }

        var referenceProject = XDocument.Load(Path.Combine(
            repositoryRoot, "src/NetWasm.Ref/NetWasm.Ref.csproj"));
        var referenceBuilds = referenceProject.Descendants("MSBuild")
            .Where(task => (string?)task.Attribute("Targets") == "Build")
            .ToArray();
        // The CoreLib contract, the pack task and the JSImport generator.
        Assert.Equal(3, referenceBuilds.Length);
        Assert.All(referenceBuilds, task => Assert.Contains(
            "'$(NoBuild)' != 'true'", (string?)task.Attribute("Condition"),
            StringComparison.Ordinal));

        foreach (var path in new[]
                 {
                     "Directory.Build.props",
                     "src/NetWasm.Sdk/Sdk/NetWasm.Sdk.Tfm.props",
                 })
        {
            var document = XDocument.Load(Path.Combine(repositoryRoot, path));
            var property = Assert.Single(document.Descendants(), element =>
                element.Name.LocalName == "BuildProjectReferences");
            Assert.Equal("false", property.Value);
            Assert.Contains("'$(NoBuild)' == 'true'",
                (string?)property.Attribute("Condition"), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void RepositoryBuildDefaultsCanonicalizeSourcePathsForProjectReferences()
    {
        var repositoryRoot = FindRepositoryRoot();
        var document = XDocument.Load(Path.Combine(repositoryRoot, "Directory.Build.props"));
        var sourceRoot = Assert.Single(document.Descendants(), element =>
            element.Name.LocalName == "NetWasmRepositorySourceRoot");
        var sourcePathMap = Assert.Single(document.Descendants(), element =>
            element.Name.LocalName == "PathMap" &&
            element.Value == "$(NetWasmRepositorySourceRoot)=/_/");
        var packageCachePathMap = Assert.Single(document.Descendants(), element =>
            element.Name.LocalName == "PathMap" &&
            element.Value == "$(PathMap),$(NetWasmPackageCacheRoot)=/_/nuget");

        Assert.Contains("NormalizeDirectory", sourceRoot.Value, StringComparison.Ordinal);
        Assert.Contains("$(MSBuildThisFileDirectory)", sourceRoot.Value, StringComparison.Ordinal);
        Assert.Equal("'$(PathMap)' == ''", (string?)sourcePathMap.Attribute("Condition"));
        Assert.Equal(
            "'$(NetWasmPackageCacheRoot)' != ''",
            (string?)packageCachePathMap.Attribute("Condition"));
    }

    [Fact]
    public void RepositoryBuildCanonicalizesSourceLinkRepositoryMetadata()
    {
        var repositoryRoot = FindRepositoryRoot();
        var document = XDocument.Load(Path.Combine(repositoryRoot, "Directory.Build.targets"));
        var target = Assert.Single(document.Descendants("Target"), element =>
            (string?)element.Attribute("Name") == "UseCanonicalNetWasmSourceLinkRepository");
        var repositoryUrl = Assert.Single(target.Descendants("ScmRepositoryUrl"));
        var sourceRoot = Assert.Single(target.Descendants("SourceRoot"));

        Assert.Equal("$(RepositoryUrl)", repositoryUrl.Value);
        Assert.Equal("$(RepositoryUrl)", (string?)sourceRoot.Attribute("RepositoryUrl"));
        Assert.Equal("$(RepositoryUrl)", (string?)sourceRoot.Attribute("ScmRepositoryUrl"));
        Assert.Contains(
            "InitializeSourceControlInformationFromSourceControlManager",
            (string?)target.Attribute("AfterTargets"),
            StringComparison.Ordinal);
        Assert.Contains(
            "TranslateGitHubUrlsInSourceControlInformation",
            (string?)target.Attribute("BeforeTargets"),
            StringComparison.Ordinal);
    }

    [Fact]
    public void PackageBuildCanonicalizesTemporaryRootBeforeDerivingSourceRoot()
    {
        var repositoryRoot = FindRepositoryRoot();
        var script = File.ReadAllText(Path.Combine(repositoryRoot, "eng/build-packages.sh"));
        var temporaryRootIndex = script.IndexOf(
            "build_root=\"$(mktemp -d ",
            StringComparison.Ordinal);
        var canonicalRootIndex = script.IndexOf(
            "build_root=\"$(cd \"${build_root}\" && pwd -P)\"",
            StringComparison.Ordinal);
        var sourceRootIndex = script.IndexOf(
            "source_root=\"${build_root}/source\"",
            StringComparison.Ordinal);

        Assert.True(temporaryRootIndex >= 0);
        Assert.True(canonicalRootIndex > temporaryRootIndex);
        Assert.True(sourceRootIndex > canonicalRootIndex);
    }

    [Fact]
    public void PackageBuildRegeneratesTheRuntimePackFromSource()
    {
        var repositoryRoot = FindRepositoryRoot();
        var script = File.ReadAllText(Path.Combine(repositoryRoot, "eng/build-packages.sh"));

        Assert.Contains("regenerate-runtime-pack.sh", script, StringComparison.Ordinal);
        Assert.Contains("--allow-emscripten", script, StringComparison.Ordinal);
        Assert.Contains(
            "src/NetWasm.Runtime.Pack/NetWasm.Runtime.Pack.csproj",
            script,
            StringComparison.Ordinal);
    }

    [Fact]
    public void PackageBuildProjectsTheVersionBeforeGeneratingRuntimeArtifacts()
    {
        var repositoryRoot = FindRepositoryRoot();
        var script = File.ReadAllText(Path.Combine(repositoryRoot, "eng/build-packages.sh"));
        var versionProjectionIndex = script.IndexOf(
            "project-release-version.py",
            StringComparison.Ordinal);
        var runtimeRegenerationIndex = script.IndexOf(
            "regenerate-runtime-pack.sh",
            StringComparison.Ordinal);

        Assert.True(versionProjectionIndex >= 0);
        Assert.True(runtimeRegenerationIndex > versionProjectionIndex);
    }

    [Fact]
    public void RuntimePackRegenerationBuildsAndStagesTheEffectiveLtoSystemLibraries()
    {
        var repositoryRoot = FindRepositoryRoot();
        var regenerationScript = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Runtime.Pack/tools/regenerate-runtime-pack.sh"));
        var preparationScript = File.ReadAllText(Path.Combine(
            repositoryRoot,
            "eng/prepare-emscripten-system-libraries.sh"));

        Assert.Contains("arguments=(--lto)", preparationScript, StringComparison.Ordinal);
        Assert.Contains("arguments=(--wasm64 --lto)", preparationScript,
            StringComparison.Ordinal);
        Assert.Contains("\"$embuilder\" \"${arguments[@]}\" build \"${libraries[@]}\"",
            preparationScript, StringComparison.Ordinal);
        Assert.Contains("em-config", regenerationScript, StringComparison.Ordinal);
        Assert.Contains("emscripten_cache_root=\"$(\"$em_config\" CACHE)\"",
            regenerationScript, StringComparison.Ordinal);
        Assert.Contains(
            "system_source=\"$emscripten_cache_root/sysroot/lib/wasm32-emscripten/lto\"",
            regenerationScript,
            StringComparison.Ordinal);
        Assert.Contains(
            "system_source=\"$emscripten_cache_root/sysroot/lib/wasm64-emscripten/lto\"",
            regenerationScript,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "$EMSDK/upstream/emscripten/cache/sysroot/lib",
            regenerationScript,
            StringComparison.Ordinal);
        Assert.Contains("cp \"$system_source/$library\"", regenerationScript,
            StringComparison.Ordinal);
    }

    [Fact]
    public void RuntimePackagePacksEachTargetsRegeneratedTreeWhole()
    {
        // One item per target over the regenerated tree, so a collector the regeneration builds (NetWasmGen, a speed
        // profile) is packed without a project edit; eng/tests/test_runtime_pack_project.py evaluates what it packs.
        var repositoryRoot = FindRepositoryRoot();
        var project = XDocument.Load(Path.Combine(
            repositoryRoot,
            "src/NetWasm.Runtime.Pack/NetWasm.Runtime.Pack.csproj"));
        var assets = project.Descendants("None").ToArray();
        foreach (var target in RuntimeTargets)
        {
            var item = Assert.Single(assets, item => (string?)item.Attribute("PackagePath") == $"runtime/{target}/");
            Assert.Equal("true", (string?)item.Attribute("Pack"));
            Assert.Equal(
                [
                    $"$(NetWasmRuntimePackAssetRoot)/{target}/**/*.a",
                    $"$(NetWasmRuntimePackAssetRoot)/{target}/**/layout.json",
                    $"$(NetWasmRuntimePackAssetRoot)/{target}/allowed-undefined-symbols.txt",
                ],
                ((string)item.Attribute("Include")!).Split(';'));
            // Nothing else packs into the target's runtime folder.
            Assert.DoesNotContain(assets, other => other != item &&
                ((string?)other.Attribute("PackagePath"))?.StartsWith($"runtime/{target}/", StringComparison.Ordinal) == true);
        }
    }

    [Fact]
    public void CollectorValidationRunsBeforeRuntimeOwnershipChangesWithoutAnSdkDefault()
    {
        var document = LoadSdkTarget("Sdk.targets");
        var ns = XNamespace.Get("http://schemas.microsoft.com/developer/msbuild/2003");
        Assert.Empty(document.Descendants(ns + "NetWasmGarbageCollector"));
        var validation = Assert.Single(document.Descendants(ns + "Target"), target =>
            (string?)target.Attribute("Name") == "NetWasmSdkValidateGarbageCollectorSelection");
        Assert.Equal("NetWasmCompileCoreModule;NetWasmRuntimePackMaterialize", (string?)validation.Attribute("BeforeTargets"));
        Assert.Contains("$(_NetWasmBuildsModule)", (string?)validation.Attribute("Condition"), StringComparison.Ordinal);
        var errors = validation.Elements(ns + "Error").ToArray();
        Assert.Equal(2, errors.Length);
        Assert.Equal("NWPACK007", (string?)errors[0].Attribute("Code"));
        Assert.Contains("System.String]::Equals", (string?)errors[0].Attribute("Condition"), StringComparison.Ordinal);
        Assert.Contains("NetWasm", (string?)errors[0].Attribute("Condition"), StringComparison.Ordinal);
        Assert.Equal("NWPACK006", (string?)errors[1].Attribute("Code"));
        Assert.Contains("@(NetWasmComponentRuntime)", (string?)errors[1].Attribute("Condition"), StringComparison.Ordinal);
        Assert.Contains("$(NetWasmRuntimeModulePath)", (string?)errors[1].Attribute("Condition"), StringComparison.Ordinal);
        Assert.DoesNotContain("NetWasmGarbageCollector", (string?)errors[1].Attribute("Condition"), StringComparison.Ordinal);
        Assert.Contains("local NuGet feed", (string?)errors[1].Attribute("Text"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "", null)]
    [InlineData("NetWasm", "", null)]
    [InlineData("NetWasmGen", "", null)]
    [InlineData("Compact", "", null)]
    [InlineData("Bump", "", null)]
    [InlineData("netwasmgen", "", "NWPACK007")]
    [InlineData("Boehm", "", "NWPACK007")]
    [InlineData("", "property", "NWPACK006")]
    [InlineData("NetWasm", "property", "NWPACK006")]
    [InlineData("", "item", "NWPACK006")]
    [InlineData("NetWasm", "item", "NWPACK006")]
    [InlineData("compact", "", "NWPACK007")]
    public void CollectorValidationRejectsFileOverridesWithoutCompilerGcSelection(
        string collector, string overrideKind, string? expectedError)
    {
        XNamespace ns = "http://schemas.microsoft.com/developer/msbuild/2003";
        var validation = Assert.Single(LoadSdkTarget("Sdk.targets").Descendants(ns + "Target"),
            target => (string?)target.Attribute("Name") == "NetWasmSdkValidateGarbageCollectorSelection");
        var projectDocument = new XDocument(new XElement(ns + "Project",
            new XElement(ns + "UsingTask", new XAttribute("TaskName", "Error"),
                new XAttribute("AssemblyFile", typeof(Microsoft.Build.Tasks.Error).Assembly.Location)),
            new XElement(ns + "PropertyGroup",
                new XElement(ns + "TargetFramework", "netwasm0.1"),
                new XElement(ns + "NetWasmGuestFramework", "true"),
                new XElement(ns + "OutputType", "Exe"),
                new XElement(ns + "_NetWasmBuildsModule", "true"),
                new XElement(ns + "NetWasmGarbageCollector", collector),
                new XElement(ns + "NetWasmRuntimeModulePath",
                    overrideKind == "property" ? "custom.wasm" : "")),
            new XElement(ns + "ItemGroup", overrideKind == "item"
                ? new XElement(ns + "NetWasmComponentRuntime", new XAttribute("Include", "custom.wasm"))
                : null),
            new XElement(validation)));
        using var reader = projectDocument.CreateReader();
        using var projects = new Microsoft.Build.Evaluation.ProjectCollection();
        var project = new Microsoft.Build.Evaluation.Project(reader, null, null, projects);
        var logger = new ValidationErrorLogger();
        var succeeded = project.CreateProjectInstance().Build(
            "NetWasmSdkValidateGarbageCollectorSelection", [logger]);
        Assert.Equal(expectedError is null, succeeded);
        Assert.Equal(expectedError is null ? [] : new[] { expectedError }, logger.Codes);
    }

    private sealed class ValidationErrorLogger : Microsoft.Build.Framework.ILogger
    {
        public List<string> Codes { get; } = [];
        public List<string> Messages { get; } = [];
        public Microsoft.Build.Framework.LoggerVerbosity Verbosity { get; set; }
        public string? Parameters { get; set; }

        public void Initialize(Microsoft.Build.Framework.IEventSource eventSource)
            => eventSource.ErrorRaised += (_, error) =>
            {
                Codes.Add(error.Code ?? "");
                Messages.Add(error.Message ?? "");
            };

        public void Shutdown() { }
    }

    private static XDocument LoadSdkTarget(string fileName)
        => XDocument.Load(FindSdkFile(fileName));

    private static string FindSdkFile(string fileName)
        => Path.Combine(
            FindRepositoryRoot(),
            "src",
            "NetWasm.Sdk",
            "Sdk",
            fileName);

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null &&
               !File.Exists(Path.Combine(directory.FullName, "NetWasm.slnx")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return directory!.FullName;
    }
}
