// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class UncompiledMethodSelectorTests
{
    private static readonly EntityKey Compiled = new(new("App"), 0x06000001), Read = new(new("App"), 0x06000002), Library = new(new("Library"), 0x06000002);

    [Fact]
    public void AreTheSolutionsMethodsWithoutAFunction() =>
        Assert.Equal([Read], new UncompiledMethodSelector().Select([Compiled, Read, Library], new HashSet<string> { "App" }, new HashSet<EntityKey> { Compiled }));

    [Fact]
    public void NeedsItsInputs()
    {
        var selector = new UncompiledMethodSelector();

        Assert.Throws<ArgumentNullException>("read", () => selector.Select(null!, new HashSet<string>(), new HashSet<EntityKey>()));
        Assert.Throws<ArgumentNullException>("assemblies", () => selector.Select([], null!, new HashSet<EntityKey>()));
        Assert.Throws<ArgumentNullException>("compiled", () => selector.Select([], new HashSet<string>(), null!));
    }
}
