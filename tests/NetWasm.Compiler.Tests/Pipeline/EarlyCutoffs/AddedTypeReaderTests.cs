// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AddedTypeReaderTests
{
    private const string Source = "public class A { } public class B { } public class C { } public class D { } public class Has { } public class Unnamed { } public class G<T> { }";

    // Each once, however often and in whichever way the code names it. Of a generic type the items of the methods say whether the program has it.
    [Fact]
    public void ThoseTheProgramHasNoNumberForAreRead()
    {
        using var program = new LoadedFields(Source);
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        EntityKey Key(string name) => program.Metadata.Types.Single(type => type.Name == name && type.Key.Assembly.Name == "App").Key;
        CliTypeIdentity Identity(string name) => identities.GetTypeIdentity(Key(name));
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        var first = analysis with { Instructions = analysis.Instructions with { Types = [Key("D"), Key("Has"), program.Metadata.Types.Single(static type => type.GenericArity == 1 && type.Key.Assembly.Name == "App").Key], ConstructedTypes = [Identity("B"), CliTypeIdentity.SzArray(Identity("Unnamed"))] } };
        var second = analysis with { Instructions = analysis.Instructions with { AllocatedTypes = [Identity("A"), Identity("B")], RuntimeTypes = [Identity("C"), Identity("Has")] } };

        var added = program.Service<IAddedTypeReader>().Read([first, second], ProgramNumbers.None with
        {
            Types = ProgramNumbers.None.Types.Add(Identity("Has").CanonicalName, new(7, 7)).Add(identities.GetTypeIdentity(program.Metadata.Types.Single(static type => type.FullName == "System.Object").Key).CanonicalName, new(1, 1)),
        }, program.Metadata, program.Services);

        Assert.Equal([Key("A"), Key("B"), Key("C"), Key("D")], added);
    }

    // The code that makes an object names its type alone.
    [Fact]
    public void ABaseTheProgramLacksComesBeforeTheTypesThatDeriveFromIt()
    {
        using var program = new LoadedFields("public class First : Middle { } public class Has { } public class Last : Has { } public class Middle : Last { } public class Second : Middle { } public class G<T> { } public class Third : G<int> { }");
        var identities = program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata);
        EntityKey Key(string name) => program.Metadata.Types.Single(type => type.Name == name && type.Key.Assembly.Name == "App").Key;
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        var numbers = program.Metadata.Types.Where(static type => type.Key.Assembly.Name != "App" || type.Name == "Has").Select(type => identities.GetTypeIdentity(type.Key).CanonicalName).Distinct();

        var added = program.Service<IAddedTypeReader>().Read([analysis with { Instructions = analysis.Instructions with { Types = [Key("Third"), Key("Second"), Key("First")] } }],
            ProgramNumbers.None with { Types = ProgramNumbers.None.Types.AddRange(numbers.Select(static name => KeyValuePair.Create(name, new TypeNumber(7, 7)))) }, program.Metadata, program.Services);

        Assert.Equal([Key("Last"), Key("Middle"), Key("First"), Key("Second"), Key("Third")], added);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        using var program = new LoadedFields(Source);
        var reader = program.Service<IAddedTypeReader>();

        Assert.Throws<ArgumentNullException>("identities", () => new AddedTypeReader(null!, program.Service<IMetadataEntityBaseTypeResolverFactory>()));
        Assert.Throws<ArgumentNullException>("bases", () => new AddedTypeReader(program.Service<ITypeIdentityResolverFactory>(), null!));
        Assert.Throws<ArgumentNullException>("methods", () => reader.Read(null!, ProgramNumbers.None, program.Metadata, program.Services));
        Assert.Throws<ArgumentNullException>("numbers", () => reader.Read([], null!, program.Metadata, program.Services));
        Assert.Throws<ArgumentNullException>("snapshot", () => reader.Read([], ProgramNumbers.None, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read([], ProgramNumbers.None, program.Metadata, null!));
    }
}
