// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class UnitProgramNumbersCodecTests
{
    private static readonly EntityKey Method = new(new("App"), 0x06000001);

    [Fact]
    public void ABuildWithoutHotReloadKeepsAFlag()
    {
        var bytes = Write(ProgramNumbers.None);

        Assert.Single(bytes);
        Assert.Same(ProgramNumbers.None, Read(bytes));
    }

    [Fact]
    public void EveryNumberComesBack()
    {
        var numbers = new ProgramNumbers
        {
            Types = ImmutableDictionary<string, TypeNumber>.Empty.Add("A", new(1, 3)).Add("B", new(2, 2)),
            StaticData = ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty
                .Add(new(StaticDataKind.StringLiteral, "s"), new(1024, 8)).Add(new(StaticDataKind.StaticField, "f"), new(1032, 4)),
            NextAddress = 2048,
            StringLiterals = new(1024, 8),
            EndAddress = 4096,
            Functions = ImmutableDictionary<string, int>.Empty.Add("a", 1).Add("b", 0),
            NextFunction = 2,
            EndFunction = 100,
            TypeCapacity = 64,
            SpareTypeIds = 32,
            StaticRootCapacity = 16,
            SpareStaticRoots = 8,
            StaticRoots = [1032],
            Filters = ImmutableDictionary<string, int>.Empty.Add("M@4", 2),
            Assemblies = [new("App"), new("Lib")],
            StackTraces = new(ImmutableDictionary<int, string>.Empty.Add(1, "M").Add(2, "M in a.cs:line 1"),
                ImmutableDictionary<EntityKey, int>.Empty.Add(Method, 1), ImmutableDictionary<string, int>.Empty.Add("G<int>", 3),
                ImmutableDictionary<int, EditedMethodSymbols>.Empty.Add(1, new(1, [new(0, 2)], [4], [5, 6]))),
            Rooms = ImmutableDictionary<StaticDataKind, int>.Empty.Add(StaticDataKind.TypeTable, 128),
        };

        var bytes = Write(numbers);
        var read = Read(bytes);

        // The bytes of what came back, since the model's collections compare by reference.
        Assert.Equal(bytes, Write(read));
        Assert.Equal(new(1, 3), read.Types["A"]);
        Assert.Equal(new(1032, 4), read.StaticData[new(StaticDataKind.StaticField, "f")]);
        Assert.Equal((2048, 4096, 2, 100), (read.NextAddress, read.EndAddress, read.NextFunction, read.EndFunction));
        Assert.Equal((64, 32, 16, 8), (read.TypeCapacity, read.SpareTypeIds, read.StaticRootCapacity, read.SpareStaticRoots));
        Assert.Equal(new(1024, 8), read.StringLiterals);
        Assert.Equal([1032], read.StaticRoots);
        Assert.Equal(2, read.Filters["M@4"]);
        Assert.Equal(numbers.Assemblies, read.Assemblies);
        Assert.Equal(1, read.Functions["a"]);
        Assert.Equal(1, read.StackTraces!.Methods[Method]);
        Assert.Equal([5, 6], read.StackTraces.Lines[1].Free);
        Assert.Equal(128, read.Rooms[StaticDataKind.TypeTable]);
    }

    // The first compile asks for spare numbers and has none of its own yet.
    [Fact]
    public void WhatAProgramLacksStaysAbsent()
    {
        var read = Read(Write(new() { SpareTypeIds = 5 }));

        Assert.Equal(5, read.SpareTypeIds);
        Assert.Null(read.NextAddress);
        Assert.Null(read.StringLiterals);
        Assert.Null(read.StackTraces);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("writer", () => UnitProgramNumbersCodec.Write(null!, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("numbers", () => UnitProgramNumbersCodec.Write(new(), null!));
        Assert.Throws<ArgumentNullException>("reader", () => UnitProgramNumbersCodec.Read(null!));
    }

    private static byte[] Write(ProgramNumbers numbers)
    {
        var writer = new UnitModelWriter();
        UnitProgramNumbersCodec.Write(writer, numbers);
        return writer.ToArray();
    }

    // Numbers name no method or field of the metadata, so nothing asks for one.
    private static ProgramNumbers Read(byte[] bytes) => UnitProgramNumbersCodec.Read(new(bytes, null!, null!));
}
