// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class RemovedTypeNumberReaderTests
{
    private static readonly AssemblyIdentity App = new("App");
    private static readonly CliTypeIdentity Circle = CliTypeIdentity.Named(App, "", "Circle", false);
    private static readonly CliTypeIdentity Square = CliTypeIdentity.Named(App, "", "Square", false);
    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(App, "", "Box`1", false);
    private static readonly CliTypeIdentity[] Types =
    [
        Circle, Square, CliTypeIdentity.SzArray(Circle), CliTypeIdentity.SzArray(Square), CliTypeIdentity.GenericInstantiation(Box, [Circle]),
        CliTypeIdentity.GenericInstantiation(Box, [CliTypeIdentity.SzArray(Circle)]), CliTypeIdentity.GenericInstantiation(Box, [Square]),
        // One of another assembly.
        CliTypeIdentity.Named(new("Lib"), "", "Circle", false),
    ];

    // What is made of a type that is gone has no name any more either. The last type has no number.
    [Fact]
    public void ATypeThatIsGoneTakesWhatIsMadeOfItAlong()
    {
        using var program = new LoadedFields("public class Circle; public class Square; public class Box<T>;");
        var facts = EditedMethodFixtures.Program() with { RuntimeTypes = [.. Types, CliTypeIdentity.SzArray(CliTypeIdentity.SzArray(Circle))] };
        var numbers = ProgramNumbers.None with { Types = Types.Select(static (type, index) => (type.CanonicalName, index)).ToImmutableDictionary(static type => type.CanonicalName, static type => new TypeNumber(type.index + 1, type.index + 1)) };
        var reader = new RemovedTypeNumberReader();

        Assert.Equal([1, 3, 5, 6], reader.Read(program.Without("Circle"), facts, numbers).Order());
        Assert.Equal([5, 6, 7], reader.Read(program.Without("Box`1"), facts, numbers).Order());
        // The program may only have made objects of it.
        Assert.Equal([1], reader.Read(program.Without("Circle"), facts with { RuntimeTypes = [], AllocatedTypes = [Circle, Square] }, numbers));
        Assert.Empty(reader.Read(program.Metadata, facts, numbers));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var (metadata, facts) = (ModuleEmission.EmissionFixtures.Snapshot, EditedMethodFixtures.Program());
        Assert.Throws<ArgumentNullException>("metadata", () => new RemovedTypeNumberReader().Read(null!, facts, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("program", () => new RemovedTypeNumberReader().Read(metadata, null!, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("numbers", () => new RemovedTypeNumberReader().Read(metadata, facts, null!));
    }
}
