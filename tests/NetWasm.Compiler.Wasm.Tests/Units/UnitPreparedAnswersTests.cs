// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

// A segment writer prepared for the units it is about to add encodes their new answers on all cores, and writes the
// bytes it would have written encoding each in turn: each answer from the first unit that asks it, even where another
// unit's equal answer (the same fingerprint) encodes differently.
public sealed class UnitPreparedAnswersTests
{
    private static readonly ImmutableArray<CliTypeIdentity> Matching = [.. Enumerable.Range(0, 6).Select(static index =>
        CliTypeIdentity.Named(new AssemblyIdentity("Program"), "Shapes", $"Shape{index}", isValueType: false))];

    [Fact]
    public void PreparedUnitsWriteTheBytesUnitsAddedInTurnWrite()
    {
        // More units than the parallel threshold; sites shared across units, each unit's answer encoded its own way.
        var units = Enumerable.Range(0, 300).Select(static index => Unit($"Program::M{index}",
            Site(index % 40, index % 3), Site(40 + index % 7, index % 2))).ToArray();

        Assert.Equal(Written(units, prepare: false), Written(units, prepare: true));
    }

    [Fact]
    public void AUnitAfterADeclinedFirstAskerEncodesItsOwnAnswer()
    {
        var held = Unit("Program::Held", Site(1, 0));
        var units = new[] { Unit("Program::Held", Site(2, 1)), Unit("Program::Next", Site(2, 2)) };

        var serial = new UnitSegmentWriter();
        Assert.True(serial.Add(held));
        Assert.False(serial.Add(units[0]));
        Assert.True(serial.Add(units[1]));
        var prepared = new UnitSegmentWriter();
        Assert.True(prepared.Add(held));
        prepared.Prepare([.. units.Select(static unit => (unit.Identity, unit.Dependencies))]);
        Assert.False(prepared.Add(units[0]));
        Assert.True(prepared.Add(units[1]));

        Assert.Equal(Bytes(serial), Bytes(prepared));
    }

    // A body emitted without a dependency log has no answers to prepare.
    [Fact]
    public void AUnitWithoutRecordedDependenciesPreparesNothing()
    {
        var units = new[] { Unit("Program::Logged", Site(1, 0)) };
        ImmutableArray<UnitDependency> unrecorded = default;
        var prepared = new UnitSegmentWriter();
        prepared.Prepare([("Program::Unlogged", unrecorded), .. units.Select(static unit => (unit.Identity, unit.Dependencies))]);
        foreach (var unit in units) Assert.True(prepared.Add(unit));

        Assert.Equal(Written(units, prepare: false), Bytes(prepared));
    }

    private static byte[] Written(CompiledUnit[] units, bool prepare)
    {
        var writer = new UnitSegmentWriter();
        if (prepare) writer.Prepare([.. units.Select(static unit => (unit.Identity, unit.Dependencies))]);
        foreach (var unit in units) Assert.True(writer.Add(unit));
        return Bytes(writer);
    }

    private static byte[] Bytes(UnitSegmentWriter writer)
    {
        using var stream = new MemoryStream();
        writer.WriteTo(stream);
        return stream.ToArray();
    }

    // A site's answer fingerprint depends only on the site; the value's matching types vary with the variant, as an
    // answer whose fingerprint names a type by its canonical name can encode the type's other facts differently.
    private static UnitDependency Site(int site, int variant) =>
        new(UnitQueryKind.TypeTestSite, $"Program::Run@{site:x8}", new(7, (ulong)site))
        {
            Value = new UnitLookup<TypeTestSiteModel>(true,
                new("Program::Run", site, Matching[variant], [.. Matching.Skip(variant)])),
        };

    private static CompiledUnit Unit(string identity, params UnitDependency[] sites) =>
        new(identity, new(1, 2), [.. sites], [0x00, 0x0B], [], 1) { FunctionName = identity };
}
