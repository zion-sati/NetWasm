// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Resources;
using NetWasm.Compiler.Analysis.LibraryMessages;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.LibraryMessages;

// A library's texts are the string entries of the table embedded under its type's name.
public sealed class LibraryStringTableTests
{
    [Fact]
    public void AKeysTextIsItsStringEntry()
    {
        using var assets = TestAssets.Create();
        var path = Path.Combine(assets.Directory, "SR.resources");
        using (var writer = new ResourceWriter(path))
        {
            writer.AddResource("Arg_Key", "A text with \u00E9 and {0}.");
            writer.AddResource("Arg_Number", 42);
        }
        var assembly = assets.CompileSourceWithResources("StringTableFixture",
            "namespace FxResources.StringTableFixture { internal static class SR { } }",
            [(path, "FxResources.StringTableFixture.SR.resources")]);
        using var metadata = MetadataCompilationTestFactory.Load(assembly, [assets.CoreLib]);
        var identity = new AssemblyIdentity("StringTableFixture");
        var library = metadata.Snapshot.Assemblies.Single(loaded => loaded.Identity.Name == identity.Name).Identity;
        var strings = new LibraryStringTable(metadata.Snapshot);
        var table = CliTypeIdentity.Named(library, "FxResources.StringTableFixture", "SR", false);

        Assert.Equal("A text with \u00E9 and {0}.", strings.Find(table, "Arg_Key"));
        Assert.Null(strings.Find(table, "arg_key"));
        Assert.Null(strings.Find(table, "Arg_Number"));
        Assert.Null(strings.Find(CliTypeIdentity.Named(library, "FxResources.Another", "SR", false), "Arg_Key"));
        Assert.Null(strings.Find(CliTypeIdentity.Named(new("Another"), "FxResources.StringTableFixture", "SR", false), "Arg_Key"));
        Assert.Null(strings.Find(CliTypeIdentity.SzArray(table), "Arg_Key"));
        Assert.Throws<ArgumentNullException>(() => new LibraryStringTable(null!));
        Assert.Throws<ArgumentNullException>(() => strings.Find(null!, "Arg_Key"));
        Assert.Throws<ArgumentNullException>(() => strings.Find(table, null!));
    }
}
