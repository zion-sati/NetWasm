// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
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

        var names = program.Service<IAppendedTypeNamer>().Name([.. types], program.Metadata, program.Services);

        Assert.Equal([new(40, "Outer", "Some", "Some.Outer", "Some.Outer"), new RuntimeTypeSymbol(41, "Inner", "Some", "Some.Outer+Inner", "Some.Outer+Inner")], names);
    }

    [Fact]
    public void AnInstantiationNamesItsArgumentsWithTheirAssemblies()
    {
        using var program = new LoadedFields("public class Box<T> { } public class Item { }");
        TypeDefinitionModel Type(string name) => program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name);
        var type = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.FromDefinition(Type("Box`1")), [CliTypeIdentity.FromDefinition(Type("Item"))]);

        var name = Assert.Single(program.Service<IAppendedTypeNamer>().Name([new(Type("Box`1"), type, 1, new(40, 8, []))], program.Metadata, program.Services));

        Assert.Equal((40, "Box`1", "Box`1[Item]"), (name.TypeId, name.Name, name.DisplayName));
        Assert.StartsWith("Box`1[[Item, App, Version=", name.FullName, StringComparison.Ordinal);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields("");
        var (names, assemblyNames, assemblies) = (program.Service<IRuntimeTypeNameFormatter>(), program.Service<IAssemblyIdentityFormatterFactory>(), program.Service<IRuntimeTypeAssemblyResolverFactory>());

        Assert.Throws<ArgumentNullException>("names", () => new AppendedTypeNamer(null!, assemblyNames, assemblies));
        Assert.Throws<ArgumentNullException>("assemblyNames", () => new AppendedTypeNamer(names, null!, assemblies));
        Assert.Throws<ArgumentNullException>("assemblies", () => new AppendedTypeNamer(names, assemblyNames, null!));
        Assert.Throws<ArgumentNullException>("snapshot", () => program.Service<IAppendedTypeNamer>().Name([], null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => program.Service<IAppendedTypeNamer>().Name([], program.Metadata, null!));
    }
}
