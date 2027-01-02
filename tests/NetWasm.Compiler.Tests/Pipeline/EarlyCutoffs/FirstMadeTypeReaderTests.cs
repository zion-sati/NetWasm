// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class FirstMadeTypeReaderTests
{
    private static readonly FirstMadeTypeReader Reader = new(new NullableTypeResolver(), new ProgramItemHasher());
    private static readonly CliTypeIdentity Made = Type("Made"), Second = Type("Second"), First = Type("First"), Added = Type("Added");

    // An added type has no number yet and comes with everything (AddedTypeReader).
    [Fact]
    public void ReadsTheNumberedTypesThatNothingMadeAnObjectOf()
    {
        var plans = Plans(Program() with { AllocatedTypes = [Made] }) with { Numbers = Numbers(Made, Second, First) };

        Assert.Equal([First, Second], Reader.Read([Makes(0x06000001, Second, Made, Added), Makes(0x06000002, First, Second)], plans, RoundFixtures.Request(), EditedMethodFixtures.Metadata()));
        Assert.Empty(Reader.Read([Makes(0x06000001, Made)], plans, RoundFixtures.Request(), EditedMethodFixtures.Metadata()));
    }

    // Code that is there boxes the elements of an array of them. A box of a nullable is one of the value in it, a ref struct has none and a
    // class has no object for being named.
    [Theory]
    [InlineData("Pair", true)]
    [InlineData("Mood", true)]
    [InlineData("Holder`1<Pair>", true)]
    [InlineData("Narrow", false)]
    [InlineData("Known", false)]
    [InlineData("System.Nullable`1<Pair>", false)]
    [InlineData("Holder`1<!0>", false)]
    [InlineData("Pair[]", false)]
    public void ReadsAStructThatIsNamed(string name, bool isRead)
    {
        using var program = new LoadedFields("public class Known { } public struct Pair { } public enum Mood { One } public ref struct Narrow { } public struct Holder<T> { }");
        CliTypeIdentity Named(string of) => program.Service<ITypeIdentityResolverFactory>().Create(program.Metadata)
            .GetTypeIdentity(program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == of).Key);
        var pair = Named("Pair");
        var type = name switch
        {
            "Holder`1<Pair>" => CliTypeIdentity.GenericInstantiation(Named("Holder`1"), [pair]),
            "Holder`1<!0>" => CliTypeIdentity.GenericInstantiation(Named("Holder`1"), [CliTypeIdentity.GenericParameter(method: false, 0)]),
            "System.Nullable`1<Pair>" => CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new AssemblyIdentity("NetWasm.CoreLib"), "System", "Nullable`1", isValueType: true), [pair]),
            "Pair[]" => CliTypeIdentity.SzArray(pair),
            _ => Named(name),
        };
        var plans = Plans(Program()) with { Numbers = Numbers(type) };

        Assert.Equal(isRead ? [type] : [], Reader.Read([Names(0x06000001, type)], plans, RoundFixtures.Request(), program.Services));
        // The program named it before.
        var request = RoundFixtures.Request();
        request = request with { Inputs = request.Inputs with { Previous = request.Inputs.Previous with { Items = new[] { new ProgramItemHasher().Hash(ProgramItemKinds.RuntimeTypes, type.CanonicalName) }.ToFrozenSet() } } };
        Assert.Empty(Reader.Read([Names(0x06000001, type)], plans, request, program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("methods", () => Reader.Read(null!, Plans(Program()), RoundFixtures.Request(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("plans", () => Reader.Read([], null!, RoundFixtures.Request(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => Reader.Read([], Plans(Program()), RoundFixtures.Request(), null!));
        Assert.Throws<ArgumentNullException>("request", () => Reader.Read([], Plans(Program()), null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("nullables", () => new FirstMadeTypeReader(null!, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new FirstMadeTypeReader(new NullableTypeResolver(), null!));
    }

    private static ReachableMethodAnalysis Makes(int method, params CliTypeIdentity[] types)
    {
        var analysis = EditedMethodFixtures.Analysis(Method(method));
        return analysis with { Instructions = analysis.Instructions with { AllocatedTypes = [.. types] } };
    }

    private static ReachableMethodAnalysis Names(int method, params CliTypeIdentity[] types)
    {
        var analysis = EditedMethodFixtures.Analysis(Method(method));
        return analysis with { Instructions = analysis.Instructions with { RuntimeTypes = [.. types] } };
    }

    private static ProgramNumbers Numbers(params CliTypeIdentity[] types) => ProgramNumbers.None with
    {
        Types = types.ToImmutableDictionary(static type => type.CanonicalName, static type => new TypeNumber(type.CanonicalName.Length, type.CanonicalName.Length)),
    };

    private static CliTypeIdentity Type(string name) => CliTypeIdentity.Named(App, "", name, isValueType: true);
}
