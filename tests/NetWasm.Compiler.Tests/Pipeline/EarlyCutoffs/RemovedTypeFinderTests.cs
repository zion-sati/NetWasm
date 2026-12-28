// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RemovedTypeFinderTests
{
    private static readonly AssemblyIdentity App = new("App"), Library = new("Library");
    private static readonly CliTypeIdentity There = CliTypeIdentity.Named(App, "Space", "There", false), Gone = CliTypeIdentity.Named(App, "Space", "Gone", false),
        Foreign = CliTypeIdentity.Named(Library, "Space", "Gone", false), Integer = CliTypeIdentity.Primitive("System.Int32", CliValueKind.I4);

    // A library's types are what they were.
    [Fact]
    public void ATypeIsGoneWithAnyTypeItNames()
    {
        var finder = new RemovedTypeFinder(new HashSet<string> { App.Name }, new HashSet<(string, string)> { (App.Name, There.FullName!) });

        Assert.Null(finder.Find(There));
        Assert.Null(finder.Find(Foreign));
        Assert.Null(finder.Find(Integer));
        Assert.Null(finder.Find(CliTypeIdentity.GenericInstantiation(Foreign, [There, CliTypeIdentity.SzArray(There)])));
        Assert.Equal(Gone, finder.Find(Gone));
        Assert.Equal(Gone, finder.Find(CliTypeIdentity.SzArray(Gone)));
        Assert.Equal(Gone, finder.Find(CliTypeIdentity.GenericInstantiation(Gone, [There])));
        Assert.Equal(Gone, finder.Find(CliTypeIdentity.GenericInstantiation(Foreign, [There, CliTypeIdentity.SzArray(Gone)])));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("edited", () => new RemovedTypeFinder(null!, new HashSet<(string, string)>()));
        Assert.Throws<ArgumentNullException>("defined", () => new RemovedTypeFinder(new HashSet<string>(), null!));
        Assert.Throws<ArgumentNullException>("type", () => new RemovedTypeFinder(new HashSet<string>(), new HashSet<(string, string)>()).Find(null!));
        Assert.Throws<ArgumentNullException>("request", () => new RemovedTypeFinderFactory().Create(null!));
    }
}
