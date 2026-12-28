// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Tests.Pipeline.Stages;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedCodeReadLedgerTests
{
    private static readonly EntityKey First = Method(0x06000002).Definition.Key, Second = Method(0x06000003).Definition.Key, Earlier = Method(0x06000009).Definition.Key;
    private static readonly PatchLedger Ledger = new(100, 200, 1, 10, 20) { ReadMethods = [Earlier, First] };

    // What the edit's method read of others joins what the edits before it read; its own code is in the program.
    [Fact]
    public void KeepsWhatEveryEditRead()
    {
        var edit = EditedMethodFixtures.Analysis(Method(0x06000001));
        var request = Request();
        foreach (var method in new[] { edit.Method.Definition.Key, Second, First }) request.Metadata.ReadMethods.Add(method);

        var ledger = new EditedCodeReadLedger(new UncompiledMethodSelector()).Extend(Ledger, request, Edited(edit));

        Assert.Equal([First, Second, Earlier], ledger.ReadMethods);
        Assert.Equal(Ledger, ledger with { ReadMethods = Ledger.ReadMethods });
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reads = new EditedCodeReadLedger(new UncompiledMethodSelector());
        var edited = Edited(EditedMethodFixtures.Analysis(Method(0x06000001)));

        Assert.Throws<ArgumentNullException>("uncompiled", () => new EditedCodeReadLedger(null!));
        Assert.Throws<ArgumentNullException>("ledger", () => reads.Extend(null!, Request(), edited));
        Assert.Throws<ArgumentNullException>("request", () => reads.Extend(Ledger, null!, edited));
        Assert.Throws<ArgumentNullException>("analyzed", () => reads.Extend(Ledger, Request(), null!));
    }

    private static EarlyCutoffRequest Request() => new(EmissionFixtures.Options with { HotReloadAssemblies = [App.Name] },
        EmissionFixtures.Snapshot with { ReadMethods = new() }, Preparation(), StageFixtures.Inputs);
}
