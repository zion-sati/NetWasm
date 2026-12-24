// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Core.Tests;

// The one rule every recognizer of the runtime's own types goes through: a type is one of CoreLib's when CoreLib
// declares it, so a program's or library's type of the same name (its own System.Math, a System.MathF polyfill) is
// its own.
public sealed class CoreLibraryTests
{
    private static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    private static readonly AssemblyIdentity Program = new("Probe");

    [Fact]
    public void ACoreLibTypeHasItsFullName() =>
        Assert.Equal("System.Runtime.CompilerServices.Unsafe",
            CliTypeIdentity.Named(CoreLib, "System.Runtime.CompilerServices", "Unsafe", isValueType: false).CoreLibFullName);

    [Fact]
    public void AProgramsTypeOfTheSameNameHasNone() =>
        Assert.Null(CliTypeIdentity.Named(Program, "System", "Math", isValueType: false).CoreLibFullName);

    [Fact]
    public void ATypeWithNoAssemblyHasNone() =>
        Assert.Null(CliTypeIdentity.Primitive("i4", CliValueKind.I4).CoreLibFullName);

    [Fact]
    public void OnlyCoreLibDeclaresItsKeys()
    {
        Assert.True(CoreLibrary.Declares(new EntityKey(CoreLib, 0x02000001)));
        Assert.False(CoreLibrary.Declares(new EntityKey(Program, 0x02000001)));
    }
}
