// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class InstanceFieldItemReaderTests
{
    // A static field may need storage, and a method is no field.
    [Fact]
    public void TheFirstUseOfAnInstanceFieldAddsNothing()
    {
        using var program = new LoadedFields("public class Item { public int Placed; public static int Shared; public void Use() { } }");
        var hasher = new ProgramItemHasher();
        ReachabilityEntityReference read = new(CilOperation.LoadField, program.Field("Placed").Key);
        var item = CliTypeIdentity.Named(new("App"), "", "Item", isValueType: false);
        FieldInstanceModel placed = new(program.Field("Placed"), item, item), shared = new(program.Field("Shared"), item, item);
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        analysis = analysis with
        {
            Instructions = analysis.Instructions with
            {
                Fields = [placed, shared],
                Entities = [read, new(CilOperation.LoadStaticField, program.Field("Shared").Key), new(CilOperation.Call, Method(0x06000001).Definition.Key)],
            },
        };

        Assert.Equal(
            [hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(read)), hasher.Hash(ProgramItemKinds.FieldWrites, read.Entity.ToString()),
                hasher.Hash(ProgramItemKinds.Fields, placed.CanonicalName), hasher.Hash(ProgramItemKinds.FieldWrites, read.Entity.ToString())],
            new InstanceFieldItemReader(hasher).Read(analysis, NoSites, Program(), program.Services));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new InstanceFieldItemReader(new ProgramItemHasher());
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));

        Assert.Throws<ArgumentNullException>("hasher", () => new InstanceFieldItemReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(analysis, null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(analysis, NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(analysis, NoSites, Program(), null!));
    }
}
