// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;

namespace NetWasm.Compiler.Tests.Interop;

public sealed class HostImportModuleValidatorTests
{
    private static readonly NamedImportModuleValidator Names = new();
    private static readonly ApplicationImportModuleValidator Application = new(Names);

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a\0b")]
    public void AModuleHasAName(string module)
    {
        Assert.Equal(DiagnosticCode.NativeInterop, Assert.Throws<CompilerException>(() => Names.Validate(["env", module])).Diagnostic.Code);
        Assert.Throws<CompilerException>(() => Application.Validate(["env", module]));
    }

    [Fact]
    public void MissingModulesAreRefused()
    {
        Assert.Throws<CompilerException>(() => Names.Validate(default));
        Assert.Throws<CompilerException>(() => Application.Validate(default));
        Assert.Throws<ArgumentNullException>("names", () => new ApplicationImportModuleValidator(null!));
    }

    // They are the runtime's to supply, and a barebones program has none.
    [Theory]
    [InlineData("netwasm.host.v1")]
    [InlineData("netwasm:runtime/reactor-host")]
    [InlineData("wasi:io/streams")]
    [InlineData("wasi_unstable")]
    [InlineData("wasi_snapshot_preview1")]
    public void AnApplicationsHostSuppliesNoRuntimeModule(string module)
    {
        Assert.Equal(DiagnosticCode.NativeInterop, Assert.Throws<CompilerException>(() => Application.Validate(["env", module])).Diagnostic.Code);
        Names.Validate(["env", module]);
    }

    [Fact]
    public void AHostsOwnModulesAreAccepted()
    {
        Application.Validate(["env", "game"]);
        Application.Validate(ImmutableArray<string>.Empty);
    }
}
