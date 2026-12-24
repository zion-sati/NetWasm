// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class BarebonesEntryPointValidatorTests
{
    private static readonly CompilerOptions Library = EmissionFixtures.Options with { Barebones = true, EntryPointKind = CompilerEntryPointKind.Library };

    [Fact]
    public void ALibraryWithANamedCallbackIsAccepted() => Validate(Library, Callback("add"));

    [Theory]
    [InlineData(CompilerEntryPointKind.RawFunction)]
    [InlineData(CompilerEntryPointKind.ManagedExecutable)]
    public void AProgramWithAMainIsRefused(CompilerEntryPointKind kind) =>
        Refuses("no Main and no named exports", Library with { EntryPointKind = kind }, Callback("add"));

    [Fact]
    public void ANamedExportIsRefused() =>
        Refuses("no Main and no named exports", Library with { Exports = [new("run", "Entry", "Run")] }, Callback("add"));

    [Fact]
    public void AWitWorldIsRefused() => Refuses("takes no WIT world", Library with { WitPath = "world.wit" }, Callback("add"));

    // A callback without a name is only for its address to be taken.
    [Fact]
    public void AProgramThatExportsNothingIsRefused()
    {
        Refuses("needs an entry point", Library);
        Refuses("needs an entry point", Library, ValidationTestData.Method(), Callback(null));
    }

    // An export that no host would find is an error, not a missing export. A library's own is not the program's.
    [Fact]
    public void AnExportToANetWasmHostIsRefused()
    {
        Refuses("Run is exported to a NetWasm host", Library, ValidationTestData.Method() with { JSExport = new("run") });
        Refuses("Run is exported to a NetWasm host", Library, ValidationTestData.Method() with { WitExport = new("test:app/api", "run") });
        new BarebonesEntryPointValidator().Validate(new MetadataCompilationSnapshot([], EmissionFixtures.App, [],
            [Callback("add"), ValidationTestData.Method() with { JSExport = new("run") }], []), Library);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var validator = new BarebonesEntryPointValidator();
        Assert.Throws<ArgumentNullException>("metadata", () => validator.Validate(null!, Library));
        Assert.Throws<ArgumentNullException>("options", () => validator.Validate(EmissionFixtures.Snapshot, null!));
    }

    private static void Refuses(string reason, CompilerOptions options, params MethodDefinitionModel[] methods)
    {
        var failure = Assert.Throws<CompilerException>(() => Validate(options, methods));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Contains(reason, failure.Diagnostic.Message, StringComparison.Ordinal);
    }

    private static void Validate(CompilerOptions options, params MethodDefinitionModel[] methods) =>
        new BarebonesEntryPointValidator().Validate(new MetadataCompilationSnapshot([], EmissionFixtures.App, [], [.. methods], [.. methods]), options);

    private static MethodDefinitionModel Callback(string? name) =>
        ValidationTestData.Method() with { NativeCallback = new([], name, false, false) };
}
