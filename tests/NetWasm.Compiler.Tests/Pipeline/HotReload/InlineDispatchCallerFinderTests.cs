// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.Barebones;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class InlineDispatchCallerFinderTests
{
    // Callers of what an enum or a struct answers itself: a final method, or one of another type, is never answered in place.
    [Fact]
    public void FindsTheCallersOfWhatAnEnumOrAStructAnswers()
    {
        var core = new AssemblyIdentity(CoreLibrary.Name);
        var toString = BarebonesFixtures.Method(1, "ToString", CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference));
        var program = ValidationTestData.Program() with
        {
            DispatchCallSites = Sites(
                ("prints", toString),
                ("compares", BarebonesFixtures.Method(2, "CompareTo", CliTypeIdentity.Named(core, "System", "IComparable", false))),
                ("disposes", BarebonesFixtures.Method(3, "Dispose", CliTypeIdentity.Named(core, "System", "IDisposable", false))),
                ("ends", toString with { Definition = toString.Definition with { IsFinal = true } })),
        };

        Assert.Equal(["compares", "prints"], new InlineDispatchCallerFinder().Find(program).Order(StringComparer.Ordinal));
        Assert.Throws<ArgumentNullException>("program", static () => { new InlineDispatchCallerFinder().Find(null!); });
    }

    private static ProgramDictionary<string, DispatchCallSiteModel> Sites(params (string Caller, MethodInstanceModel Declaration)[] calls) =>
        calls.ToImmutableDictionary(static call => call.Caller, static call => new DispatchCallSiteModel(call.Caller, 0, call.Declaration, []))
            .ToProgramDictionary();
}
