// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class StartupFileUpdaterTests
{
    private static readonly HostFileJsonWriter Writer = new();
    private static readonly StartupFileUpdater Updater = new(Writer);

    [Fact]
    public void TheListIsTheOneABuildWrites()
    {
        var files = Files("a", "b", "c");

        Assert.Equal(Files("a", "2", "c"), Updater.Update(files, Digests("type-names", "2")));
        Assert.Equal(files, Updater.Update(files, Digests("time-zones", "2")));
        Assert.Equal(files, Updater.Update(files, []));
    }

    [Fact]
    public void ItNeedsAllItsParts()
    {
        Assert.Throws<ArgumentNullException>("writer", () => new StartupFileUpdater(null!));
        Assert.Throws<ArgumentNullException>("files", () => Updater.Update(null!, []));
        Assert.Throws<ArgumentNullException>("digests", () => Updater.Update("[]", null!));
    }

    private static string Files(string program, string types, string methods) => Writer.Write([
        new("S\u00fcm + 1.wasm", "program", program, 1), new("App.wasm.type-symbols", "type-names", types, 2), new("App.wasm.method-symbols", "stack-trace-names", methods, 3)]);

    private static ImmutableDictionary<string, string> Digests(string kind, string digest) => ImmutableDictionary<string, string>.Empty.Add(kind, digest);
}
