// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendableStaticFieldItemReaderTests
{
    private static readonly FieldDefinitionModel New = Field(0x04000002), Other = Field(0x04000003);

    [Fact]
    public void ReadingAndWritingAFieldThatNeedsOnlyStorageAddsNothing()
    {
        var hasher = new ProgramItemHasher();
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        ReachabilityEntityReference read = new(CilOperation.LoadStaticField, New.Key), written = new(CilOperation.StoreStaticField, New.Key);
        analysis = analysis with
        {
            Instructions = analysis.Instructions with { Entities = [read, new(CilOperation.LoadStaticField, Other.Key), written] },
        };

        Assert.Equal(
            [hasher.Hash(ProgramItemKinds.FieldWrites, New.Key.ToString()), hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(read)),
                hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(written))],
            new AppendableStaticFieldItemReader(Appendable, hasher).Read(analysis, NoSites, Program(Method(0x06000009)), EditedMethodFixtures.Metadata()));
    }

    // One write is asked of the field, whichever instantiations have it.
    [Fact]
    public void AFieldOfAnInstantiationIsHeldByItsOwnName()
    {
        var hasher = new ProgramItemHasher();
        FieldInstanceModel Of(CliValueKind argument) => new(New, CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(App, "", "Each`1", false), [CliTypeIdentity.FromStackKind(argument)]), New.SignatureType);
        FieldInstanceModel[] fields = [Of(CliValueKind.I4), Of(CliValueKind.I8)];

        Assert.Equal([hasher.Hash(ProgramItemKinds.FieldWrites, New.Key.ToString()), .. fields.Select(field => hasher.Hash(ProgramItemKinds.Fields, field.CanonicalName))],
            new AppendableStaticFieldItemReader(EmissionFixtures.Fake<IAppendableStaticFieldReader>((_, _) => fields), hasher)
                .Read(EditedMethodFixtures.Analysis(Method(0x06000001)), NoSites, Program(Method(0x06000009)), EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void AFieldOfConstantsIsHeldByItsNameToo()
    {
        var hasher = new ProgramItemHasher();
        var field = new FieldInstanceModel(New with { InitialData = [1] }, CliTypeIdentity.Named(App, "", "Constants", false), New.SignatureType);

        Assert.Equal([hasher.Hash(ProgramItemKinds.FieldWrites, New.Key.ToString()), hasher.Hash(ProgramItemKinds.Fields, field.CanonicalName)],
            new AppendableStaticFieldItemReader(EmissionFixtures.Fake<IAppendableStaticFieldReader>((_, _) => new[] { field }), hasher)
                .Read(EditedMethodFixtures.Analysis(Method(0x06000001)), NoSites, Program(Method(0x06000009)), EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void TheFirstUseOfAnAssemblyMayBringItsInitializer()
    {
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        analysis = analysis with { Instructions = analysis.Instructions with { Entities = [new(CilOperation.LoadStaticField, New.Key)] } };

        Assert.Empty(new AppendableStaticFieldItemReader(Appendable, new ProgramItemHasher()).Read(analysis, NoSites, Program(), EditedMethodFixtures.Metadata()));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new AppendableStaticFieldItemReader(Appendable, new ProgramItemHasher());
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));

        Assert.Throws<ArgumentNullException>("fields", () => new AppendableStaticFieldItemReader(null!, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new AppendableStaticFieldItemReader(Appendable, null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(analysis, null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(analysis, NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(analysis, NoSites, Program(), null!));
    }

    private static FieldDefinitionModel Field(int token) => new(new(App, token), new(App, 0x02000001), $"F{token:x}", CliValueKind.I4, true);

    private static IAppendableStaticFieldReader Appendable => EmissionFixtures.Fake<IAppendableStaticFieldReader>(static (_, _) => new[] { new FieldInstanceModel(New, CliTypeIdentity.Named(App, "", "C", false), New.SignatureType) });
}
