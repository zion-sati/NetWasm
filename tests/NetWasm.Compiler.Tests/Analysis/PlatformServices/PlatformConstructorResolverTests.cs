// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.PlatformServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.PlatformServices;

public sealed class PlatformConstructorResolverTests
{
    private readonly PlatformTypes _types = new();

    // Timers of the base class are the ones the program replaces, not ones the platform provides.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResolvesThePublicParameterlessConstructor(bool wasi)
    {
        var between = _types.Define("App", "Shared", baseType: _types.Platform, methods: ["Run"]);
        var platform = _types.Define("App", "Host", baseType: between, methods: ["Run", ".ctor(1)", ".ctor"]);

        var constructor = Resolver().Resolve(platform, wasi);

        Assert.Equal((".ctor", platform, 0),
            (constructor.Definition.Name, constructor.DeclaringType, constructor.Definition.Signature.ParameterTypes.Length));
    }

    [Theory]
    [InlineData("interface")]
    [InlineData("abstract")]
    [InlineData("value")]
    [InlineData("generic")]
    public void RejectsATypeItCannotCreate(string kind) => Rejects("must be a non-generic, non-abstract class",
        _types.Define("App", "Host", baseType: _types.Platform, shape: type => type with
        {
            IsInterface = kind == "interface",
            IsAbstract = kind == "abstract",
            IsValueType = kind == "value",
            GenericArity = kind == "generic" ? 1 : 0,
        }, methods: [".ctor"]));

    [Fact]
    public void RejectsATypeThatIsNoPlatform() =>
        Rejects("'App.Host' does not derive from NetWasmPlatform", _types.Define("App", "Host", methods: [".ctor"]));

    [Theory]
    [InlineData("!.ctor")]
    [InlineData(".ctor(1)")]
    public void RejectsATypeWithoutAPublicParameterlessConstructor(string constructor) =>
        Rejects("has no public parameterless constructor",
            _types.Define("App", "Host", baseType: _types.Platform, methods: [constructor]));

    // A program with WASI runs its timers on the Component Model's loop.
    [Fact]
    public void RejectsTimersUnderWasiOnly()
    {
        var timed = _types.Define("App", "Timed", baseType: _types.Platform, methods: ["get_Timers"]);
        var platform = _types.Define("App", "Host", baseType: timed, methods: [".ctor"]);

        Assert.Equal(platform, Resolver().Resolve(platform, wasi: false).DeclaringType);
        Rejects("provides Timers, but a program with WASI", platform, wasi: true);
    }

    [Fact]
    public void RejectsAMissingPlatform() => Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!, false));

    private void Rejects(string reason, CliTypeIdentity platform, bool wasi = false)
    {
        var failure = Assert.Throws<CompilerException>(() => Resolver().Resolve(platform, wasi));
        Assert.Equal(DiagnosticCode.PlatformService, failure.Diagnostic.Code);
        Assert.Contains(reason, failure.Message);
    }

    private PlatformConstructorResolver Resolver() => new(_types, _types, _types, _types, _types);
}
