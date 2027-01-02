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
        Root, Path.Combine(Root, "worker.mjs"), [], ["app"], [], Path.Combine(Root, "program.mjs"));

    private static WorkerClientEntryRequest Client => new(
        Root, "worker.mjs", Path.Combine(Root, "client.mjs"), Path.Combine(Root, "client.d.mts"),
        [new("run", ["i4"], "i4", null)], [new("App.wasm", "program", "aa", 1)]);

    public static TheoryData<string, WorkerHostEntryRequest> InvalidHosts => new()
    {
        { "no modules", Host with { Modules = default } },
        { "no arguments", Host with { Arguments = default } },
        { "no environment", Host with { Environment = default } },
        { "argument with a null character", Host with { Arguments = ["a\0"] } },
        { "variable without a name", Host with { Environment = [new(" ", "")] } },
        { "name with a null character", Host with { Environment = [new("a\0", "")] } },
        { "value with a null character", Host with { Environment = [new("a", "\0")] } },
        { "variable twice", Host with { Environment = [new("a", "1"), new("a", "2")] } },
        { "module twice", Host with { Modules = [new("app", Module), new("app", Module)] } },
        { "relative module", Host with { Modules = [new("app", "module.mjs")] } },
        { "relative program", Host with { ProgramPath = "program.mjs" } },
        { "no root", Host with { HostingJavaScriptRoot = " " } },
    };

    public static TheoryData<string, WorkerClientEntryRequest> InvalidClients => new()
    {
        { "worker in a folder", Client with { WorkerFileName = "a/worker.mjs" } },
        { "no worker", Client with { WorkerFileName = " " } },
        { "no export list", Client with { Exports = default } },
        { "no exports", Client with { Exports = [] } },
        { "no file list", Client with { HostFiles = default } },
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
            () => writer.WriteHost(Host with { Modules = [new(module, Module)] }));
    }
}
