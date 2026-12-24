// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

// What a worker's host and client refuse before anything is written.
public sealed class WorkerEntryRequestCheckTests
{
    private static readonly string Root = Path.GetTempPath();
    private static readonly string Module = Path.Combine(Root, "module.mjs");

    private static WorkerHostEntryRequest Host => new(
        Root, Path.Combine(Root, "worker.mjs"), [], ["app"], [], ["wall"], "allowAll", true, [], false);

    private static WorkerClientEntryRequest Client => new(
        Root, "worker.mjs", new string('a', 64), new string('b', 64), Path.Combine(Root, "client.mjs"),
        Path.Combine(Root, "client.d.mts"), [new("run", ["i4"], "i4", null)]);

    public static TheoryData<string, WorkerHostEntryRequest> InvalidHosts => new()
    {
        { "no imports", Host with { Imports = default } },
        { "no arguments", Host with { Arguments = default } },
        { "no environment", Host with { Environment = default } },
        { "no required modules", Host with { RequiredImportModules = default } },
        { "no clocks", Host with { Clocks = default } },
        { "network", Host with { Network = "some" } },
        { "argument with a null character", Host with { Arguments = ["a\0"] } },
        { "variable without a name", Host with { Environment = [new(" ", "")] } },
        { "name with a null character", Host with { Environment = [new("a\0", "")] } },
        { "value with a null character", Host with { Environment = [new("a", "\0")] } },
        { "variable twice", Host with { Environment = [new("a", "1"), new("a", "2")] } },
        { "clock", Host with { Clocks = ["sundial"] } },
        { "clock twice", Host with { Clocks = ["wall", "wall"] } },
        { "module twice", Host with { Imports = [new("app", Module, ["f"]), new("app", Module, ["f"])] } },
        { "no function list", Host with { Imports = [new("app", Module, default)] } },
        { "no functions", Host with { Imports = [new("app", Module, [])] } },
        { "function without a name", Host with { Imports = [new("app", Module, [" "])] } },
        { "function twice", Host with { Imports = [new("app", Module, ["f", "f"])] } },
        { "relative module", Host with { Imports = [new("app", "module.mjs", ["f"])] } },
        { "no root", Host with { HostingJavaScriptRoot = " " } },
    };

    public static TheoryData<string, WorkerClientEntryRequest> InvalidClients => new()
    {
        { "worker in a folder", Client with { WorkerFileName = "a/worker.mjs" } },
        { "no worker", Client with { WorkerFileName = " " } },
        { "fingerprint", Client with { BuildFingerprint = "a" } },
        { "digest", Client with { ManifestSha256 = "b" } },
        { "no export list", Client with { Exports = default } },
        { "no exports", Client with { Exports = [] } },
        { "no program", Client with { HostFiles = [] } },
        { "relative declarations", Client with { DeclarationPath = "client.d.mts" } },
    };

    [Theory]
    [MemberData(nameof(InvalidHosts))]
    public void AnInvalidHostIsRefused(string fault, WorkerHostEntryRequest request)
    {
        var writer = new WorkerEntryWriter();

        var error = Record.Exception(() => writer.WriteHost(request));

        Assert.True(error is ArgumentException, fault);
        Assert.False(File.Exists(request.OutputPath));
    }

    [Theory]
    [MemberData(nameof(InvalidClients))]
    public void AnInvalidClientIsRefused(string fault, WorkerClientEntryRequest request)
    {
        var writer = new WorkerEntryWriter();

        var error = Record.Exception(() => writer.WriteClient(request));

        Assert.True(error is ArgumentException, fault);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("netwasm.host.v1")]
    [InlineData("wasi:clocks/system-clock")]
    [InlineData("netwasm:platform/files")]
    public void AModuleOfTheHostsIsRefused(string module)
    {
        var writer = new WorkerEntryWriter();

        Assert.Throws<InvalidTaskInputException>(
            () => writer.WriteHost(Host with { Imports = [new(module, Module, ["f"])] }));
    }
}
