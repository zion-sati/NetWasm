// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.InterfaceMembers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.InterfaceMembers.InterfaceMemberFixtures;

namespace NetWasm.Compiler.Tests.Analysis.InterfaceMembers;

public sealed class VariantDeclarationReaderTests
{
    private static readonly CliTypeIdentity Type = Named("Type");
    private static readonly CliTypeIdentity OfInt = CliTypeIdentity.GenericInstantiation(Named("Contract"), [Int]);
    private static readonly CliTypeIdentity OfLong = CliTypeIdentity.GenericInstantiation(Named("Contract"), [Long]);
    private static readonly CliTypeIdentity OfOther = CliTypeIdentity.GenericInstantiation(Named("Contract"), [Named("Other")]);
    private static readonly CliTypeIdentity Unrelated = CliTypeIdentity.GenericInstantiation(Named("Unrelated"), [Int]);

    [Fact]
    public void TheMethodComesFirstThenThatOfEachInterfaceThatConvertsInTheMapsOrder()
    {
        var declaration = Method(20, OfInt) with { MethodArguments = [Named("Argument")] };
        var reader = new VariantDeclarationReader(new Maps((Type, [OfOther, Named("Plain"), Unrelated, OfInt, OfLong])),
            new Conversions((OfOther, OfInt), (OfLong, OfInt), (Unrelated, OfInt), (OfInt, OfInt)), new SettingBinder());

        var read = reader.Read(Type, declaration).ToArray();

        Assert.Same(declaration, read[0]);
        Assert.Equal([OfInt, OfOther, OfLong], read.Select(method => method.DeclaringType));
        Assert.All(read, method => Assert.Equal((declaration.Definition, Named("Argument")), (method.Definition, Assert.Single(method.MethodArguments))));
    }

    [Fact]
    public void AnInterfaceThatDoesNotConvertIsLeftOut()
    {
        var reader = new VariantDeclarationReader(new Maps((Type, [OfLong])), new Conversions(), new SettingBinder());

        Assert.Equal([OfInt], reader.Read(Type, Method(20, OfInt)).Select(method => method.DeclaringType));
    }

    [Fact]
    public void AnInterfaceThatIsNotGenericHasNoVariants()
    {
        var declaration = Method(20, Named("Plain"));
        var reader = new VariantDeclarationReader(new Maps((Type, [OfInt])), new Conversions((OfInt, Named("Plain"))), new SettingBinder());

        Assert.Same(declaration, Assert.Single(reader.Read(Type, declaration)));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new VariantDeclarationReader(null!, new Conversions(), new SettingBinder()));
        Assert.Throws<ArgumentNullException>(() => new VariantDeclarationReader(new Maps(), null!, new SettingBinder()));
        Assert.Throws<ArgumentNullException>(() => new VariantDeclarationReader(new Maps(), new Conversions(), null!));
    }
}
