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
    // Callers of what an enum or a struct answers itself: a final method, or one of another type, is never answered in place, and a call of the shared body is not written in place.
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
                ("compares the fields", BarebonesFixtures.Method(4, "Equals", CliTypeIdentity.Named(core, "System", "ValueType", false))),
                ("disposes", BarebonesFixtures.Method(3, "Dispose", CliTypeIdentity.Named(core, "System", "IDisposable", false))),
                ("calls the shared body", toString),
                ("ends", toString with { Definition = toString.Definition with { IsFinal = true } })),
        };

        Assert.Equal(["compares", "compares the fields", "prints"], new InlineDispatchCallerFinder().Find(program, NoRuntimeIntrinsics.Instance).Order(StringComparer.Ordinal));
        Assert.Throws<ArgumentNullException>("program", static () => { new InlineDispatchCallerFinder().Find(null!, NoRuntimeIntrinsics.Instance); });
        Assert.Throws<ArgumentNullException>("intrinsics", () => { new InlineDispatchCallerFinder().Find(program, null!); });
    }

    private static ProgramDictionary<string, DispatchCallSiteModel> Sites(params (string Caller, MethodInstanceModel Declaration)[] calls) =>
        calls.ToImmutableDictionary(static call => call.Caller, static call => new DispatchCallSiteModel(call.Caller, 0, call.Declaration, []) { SharesObjectDispatch = call.Caller == "calls the shared body" })
            .ToProgramDictionary();
}
