// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Symbols;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeNamerTests
{
    [Fact]
    public void ATypeHasTheNamesReflectionGivesIt()
    {
        using var program = new LoadedFields("namespace Some { public class Outer { public struct Inner { } } }");
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        var types = program.Metadata.Types.Where(static type => type.Namespace == "Some").OrderBy(static type => type.Key.MetadataToken)
            .Select((type, position) => new AddedType(type, identities.GetTypeIdentity(type.Key), 1, new(40 + position, 8, []))).ToArray();

        var names = program.Service<IAppendedTypeNamer>().Name([.. types], program.Services);

        Assert.Equal([new(40, "Outer", "Some", "Some.Outer", "Some.Outer"), new RuntimeTypeSymbol(41, "Inner", "Some", "Some.Outer+Inner", "Some.Outer+Inner")], names);
        Assert.Throws<ArgumentNullException>("names", () => new AppendedTypeNamer(null!));
        Assert.Throws<ArgumentNullException>("metadata", () => program.Service<IAppendedTypeNamer>().Name([], null!));
    }

    [Fact]
    public void OnlyATypeArgumentNeedsTheNameOfItsAssembly()
    {
        var argument = CliTypeIdentity.Named(EditedMethodFixtures.App, "", "Argument", false);
        Func<CliTypeIdentity, string>? assembly = null;
        var namer = new AppendedTypeNamer(ModuleEmission.EmissionFixtures.Fake<IRuntimeTypeNameFormatter>((_, arguments) =>
        {
            assembly = (Func<CliTypeIdentity, string>)arguments[4]!;
            return new RuntimeTypeSymbol(1, "", null, null, "");
        }));

        namer.Name([new(new(new(EditedMethodFixtures.App, 0x02000005), "", "Added", false, [], []), argument, 1, new(40, 8, []))], EditedMethodFixtures.Metadata());

        Assert.Contains("is a type argument", Assert.Throws<ArgumentException>("argument", () => assembly!(argument)).Message, StringComparison.Ordinal);
    }
}
