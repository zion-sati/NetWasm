// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class AppendedTypeItemReaderTests
{
    [Fact]
    public void OnlyWhatNamesAnAddedTypeIsHeld()
    {
        using var program = new LoadedFields("public class Added { public int Own; public static int Shared; } public class Had { public int Field; } public struct Boxed { public int Number; } public class Box<T> { public T Value; }");
        var (added, had, boxed) = (Type(program, "Added"), Type(program, "Had"), Type(program, "Boxed"));
        CliTypeIdentity Identity(TypeDefinitionModel type) => CliTypeIdentity.FromDefinition(type);
        FieldInstanceModel Value(TypeDefinitionModel argument) => new(program.Field("Value"), CliTypeIdentity.GenericInstantiation(Identity(Type(program, "Box`1")), [Identity(argument)]), Identity(argument));
        ReachabilityEntityReference Uses(CilOperation operation, EntityKey entity) => new(operation, entity);
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        analysis = analysis with
        {
            Instructions = analysis.Instructions with
            {
                AllocatedTypes = [Identity(added), Identity(had), Identity(boxed), CliTypeIdentity.SzArray(Identity(added))],
                RuntimeTypes = [Identity(added), Identity(had), Identity(boxed)],
                TypeObjects = [Identity(had), Identity(added)],
                ConstructedTypes = [Identity(added), Identity(had)],
                Types = [added.Key, had.Key],
                Fields = [Value(added), Value(had)],
                Entities = [Uses(CilOperation.CastClass, added.Key), Uses(CilOperation.CastClass, had.Key), Uses(CilOperation.StoreField, program.Field("Own").Key),
                    Uses(CilOperation.LoadStaticField, program.Field("Shared").Key), Uses(CilOperation.StoreField, program.Field("Field").Key)],
            },
        };
        var hasher = program.Service<IProgramItemHasher>();
        var reader = new AppendedTypeItemReader(hasher);

        var held = reader.Read(analysis, NoSites, Program() with { AppendedTypes = [Identity(added), Identity(boxed), Value(added).DeclaringType], AppendedDefinitions = [added.Key, boxed.Key] }, program.Services).ToHashSet();

        Assert.Equal(new[]
        {
            (ProgramItemKinds.AllocatedTypes, Identity(added).CanonicalName),
            (ProgramItemKinds.AllocatedTypes, Identity(boxed).CanonicalName),
            (ProgramItemKinds.RuntimeTypes, Identity(added).CanonicalName),
            (ProgramItemKinds.RuntimeTypes, Identity(boxed).CanonicalName),
            (ProgramItemKinds.TypeObjects, Identity(added).CanonicalName),
            (ProgramItemKinds.ConstructedTypes, Identity(added).CanonicalName),
            (ProgramItemKinds.Types, added.Key.ToString()),
            (ProgramItemKinds.Fields, Value(added).CanonicalName),
            (ProgramItemKinds.NamedEntities, $"{(int)CilOperation.CastClass}:{added.Key}"),
            (ProgramItemKinds.NamedEntities, $"{(int)CilOperation.StoreField}:{program.Field("Own").Key}"),
            (ProgramItemKinds.NamedEntities, $"{(int)CilOperation.LoadStaticField}:{program.Field("Shared").Key}"),
            (ProgramItemKinds.FieldWrites, program.Field("Own").Key.ToString()),
            (ProgramItemKinds.FieldWrites, program.Field("Shared").Key.ToString()),
        }.Select(item => hasher.Hash(item.Item1, item.Item2)).ToHashSet(), held);
        Assert.Empty(reader.Read(analysis, NoSites, Program(), program.Services));
        Assert.Throws<ArgumentNullException>("hasher", () => new AppendedTypeItemReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), program.Services));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(analysis, NoSites, null!, program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(analysis, NoSites, Program(), null!));
    }

    private static TypeDefinitionModel Type(LoadedFields program, string name) =>
        program.Metadata.Types.Single(type => type.Key.Assembly.Name == "App" && type.Name == name);
}
