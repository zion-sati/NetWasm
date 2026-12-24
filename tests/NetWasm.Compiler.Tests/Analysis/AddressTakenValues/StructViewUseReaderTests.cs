// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Core.CilOperation;
using static NetWasm.Compiler.Tests.Analysis.AddressTakenValues.StructViewBodies;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// One use of a struct local at a time, over in-memory bodies (static Impl Run(Impl source, Matrix other, int flag)):
// the uses a retype changes as it should (a view, through AsRef or not; a clear; a view load into it, from an
// argument's or an Impl local's address; a copy in or out) are taken and recorded; every other use, one at a join and
// one no path reaches, keeps the local and records nothing.
public sealed class StructViewUseReaderTests
{
    private static readonly CilOperand ImplRef = View(AsRefKey, [Impl], Impl, Impl);
    private static readonly CilOperand LanesAsMatrix = View(AsKey, [Lanes, Matrix], Lanes, Matrix);
    private static readonly CilOperand ImplAsLanes = View(AsKey, [Impl, Lanes], Impl, Lanes);
    private static readonly CilOperand LanesType = new CilOperand.TypeIdentity(Lanes);

    public static TheoryData<string> Uses() =>
    [
        "view", "AsRef then view", "AsRef of another type", "AsRef passed on", "AsRef at a join", "clear",
        "clear of another type", "address read whole", "address passed on", "a Lanes local viewed as Matrix",
        "view of a local of another type", "address at a join",
        "unreachable address", "copied in", "view load", "view load of an Impl local", "view load of another local",
        "stored from an argument", "stored from a volatile load", "stored from an unaligned load",
        "stored from an address read whole", "a view load into a Lanes local", "stored from a view to another type",
        "stored from a load of another type", "stored at a join", "unreachable store",
        "copied out", "taken whole", "copied out at a join",
    ];

    [Theory]
    [MemberData(nameof(Uses))]
    public void EachUseIsReadAsItIs(string use)
    {
        var (body, index, local, expected) = Case(use);
        var uses = new StructViewLocalUses();

        var taken = new StructViewUseReader(new Intrinsics()).Read(Analyze(body), index, local, uses);

        Assert.Equal(expected, (taken ? "taken" : "kept") + Show(uses));
    }

    [Fact]
    public void EveryCollaboratorAndInputIsRequired()
    {
        var read = Analyze(Body([Matrix], code => code.Local(LoadArgument, 0).Return()));
        var reader = new StructViewUseReader(new Intrinsics());
        Assert.Throws<ArgumentNullException>(() => new StructViewUseReader(null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, 0, 0, new StructViewLocalUses()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(read, 0, 0, null!));
    }

    private static (CilMethodBody Body, int Index, int Local, string Expected) Case(string use) => use switch
    {
        "view" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType)
            .Return()), 0, 0, "taken dropped [1] targets [Impl]"),
        "AsRef then view" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixRef)
            .Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()), 0, 0, "taken dropped [1 2] targets [Impl]"),
        "AsRef of another type" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, ImplRef)
            .Op(LoadObject, ImplType).Return()), 0, 0, "kept"),
        "AsRef passed on" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixRef)
            .Op(Call, MatrixOther).Op(LoadObject, ImplType).Return()), 0, 0, "kept"),
        "AsRef at a join" => (Body([Matrix, Matrix], code => code.Local(LoadArgument, 2).Branch(BranchIfTrue, "other")
            .Local(LoadLocalAddress, 0).Op(Call, MatrixRef).Branch(Branch, "join")
            .Label("other").Local(LoadLocalAddress, 1).Op(Call, MatrixRef)
            .Label("join").Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()), 2, 0, "kept"),
        "clear" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(InitializeObject, MatrixType)
            .Local(LoadArgument, 0).Return()), 0, 0, "taken clears [1]"),
        "clear of another type" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(InitializeObject, ImplType)
            .Local(LoadArgument, 0).Return()), 0, 0, "kept"),
        "address read whole" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(LoadObject, MatrixType).Op(Pop)
            .Local(LoadArgument, 0).Return()), 0, 0, "kept"),
        "address passed on" => (Body([Matrix], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixOther)
            .Op(LoadObject, ImplType).Return()), 0, 0, "kept"),
        "a Lanes local viewed as Matrix" => (Body([Lanes], code => code.Local(LoadLocalAddress, 0).Op(Call, LanesAsMatrix)
            .Op(Pop).Local(LoadArgument, 0).Return()), 0, 0, "taken dropped [1] targets [Matrix]"),
        "view of a local of another type" => (Body([Lanes], code => code.Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl)
            .Op(Pop).Local(LoadArgument, 0).Return()), 0, 0, "kept"),
        "address at a join" => (Body([Matrix, Matrix], code => code.Local(LoadArgument, 2).Branch(BranchIfTrue, "other")
            .Local(LoadLocalAddress, 0).Branch(Branch, "join").Label("other").Local(LoadLocalAddress, 1)
            .Label("join").Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()), 2, 0, "kept"),
        "unreachable address" => (Body([Matrix], code => code.Local(LoadArgument, 0).Return()
            .Local(LoadLocalAddress, 0).Op(Call, MatrixAsImpl).Op(LoadObject, ImplType).Return()), 2, 0, "kept"),
        "copied in" => (Body([Matrix, Matrix], code => code.Local(LoadLocal, 1).Local(StoreLocal, 0)
            .Local(LoadArgument, 0).Return()), 1, 0, "taken copies [1]"),
        "view load" => (Body([Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix)
            .Op(LoadObject, MatrixType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 3, 0,
            "taken targets [Impl] loads [-:1:2]"),
        "view load of an Impl local" => (Body([Matrix, Impl], code => code.Local(LoadLocalAddress, 1).Op(Call, ImplAsMatrix)
            .Op(LoadObject, MatrixType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 3, 0,
            "taken targets [Impl] loads [0:1:2]"),
        "view load of another local" => (Body([Matrix, Matrix], code => code.Local(LoadLocalAddress, 1).Op(Call, ImplAsMatrix)
            .Op(LoadObject, MatrixType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 3, 0,
            "taken targets [Impl] loads [-:1:2]"),
        "stored from an argument" => (Body([Matrix], code => code.Local(LoadArgument, 1).Local(StoreLocal, 0)
            .Local(LoadArgument, 0).Return()), 1, 0, "kept"),
        "stored from a volatile load" => (Body([Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix)
            .Op(CilOperation.Volatile).Op(LoadObject, MatrixType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 4, 0,
            "kept"),
        "stored from an unaligned load" => (Body([Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix)
            .Op(Unaligned, new CilOperand.Index(1)).Op(LoadObject, MatrixType).Local(StoreLocal, 0).Local(LoadArgument, 0)
            .Return()), 4, 0, "kept"),
        "stored from an address read whole" => (Body([Matrix], code => code.Local(LoadArgumentAddress, 1)
            .Op(LoadObject, MatrixType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 2, 0, "kept"),
        "a view load into a Lanes local" => (Body([Lanes], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsLanes)
            .Op(LoadObject, LanesType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 3, 0,
            "taken targets [Impl] loads [-:1:2]"),
        "stored from a view to another type" => (Body([Lanes], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsMatrix)
            .Op(LoadObject, LanesType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 3, 0, "kept"),
        "stored from a load of another type" => (Body([Matrix], code => code.Local(LoadArgumentAddress, 0).Op(Call, ImplAsLanes)
            .Op(LoadObject, LanesType).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 3, 0, "kept"),
        "stored at a join" => (Body([Matrix], code => code.Local(LoadArgument, 2).Branch(BranchIfTrue, "other")
            .Local(LoadArgument, 1).Branch(Branch, "join").Label("other").Local(LoadArgument, 1)
            .Label("join").Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 6, 0, "kept"),
        "unreachable store" => (Body([Matrix], code => code.Local(LoadArgument, 0).Return()
            .Local(LoadArgument, 1).Local(StoreLocal, 0).Local(LoadArgument, 0).Return()), 3, 0, "kept"),
        "copied out" => (Body([Matrix, Matrix], code => code.Local(LoadLocal, 0).Local(StoreLocal, 1)
            .Local(LoadArgument, 0).Return()), 0, 0, "taken copies [1]"),
        "taken whole" => (Body([Matrix], code => code.Local(LoadLocal, 0).Op(Pop).Local(LoadArgument, 0).Return()), 0, 0,
            "kept"),
        _ => (Body([Matrix, Matrix, Matrix], code => code.Local(LoadArgument, 2).Branch(BranchIfTrue, "other")
            .Local(LoadLocal, 0).Branch(Branch, "join").Label("other").Local(LoadLocal, 1)
            .Label("join").Local(StoreLocal, 2).Local(LoadArgument, 0).Return()), 2, 0, "kept"),
    };

    private static string Short(CliTypeIdentity type) => type == Matrix ? "Matrix" : type == Impl ? "Impl" : "Lanes";

    // What the reader recorded, in a fixed order; nothing for an empty record.
    private static string Show(StructViewLocalUses uses)
    {
        var parts = new List<string>();
        if (uses.Dropped.Count > 0) parts.Add($"dropped [{string.Join(" ", uses.Dropped)}]");
        if (uses.Targets.Count > 0) parts.Add($"targets [{string.Join(" ", uses.Targets.Select(Short))}]");
        if (uses.Clears.Count > 0) parts.Add($"clears [{string.Join(" ", uses.Clears)}]");
        if (uses.Loads.Count > 0)
        {
            parts.Add("loads [" + string.Join(" ", uses.Loads.Select(static load =>
                $"{(load.LocalAddress is { } address ? address.ToString(CultureInfo.InvariantCulture) : "-")}:{load.View}:{load.Load}")) + "]");
        }
        if (uses.Copies.Count > 0) parts.Add($"copies [{string.Join(" ", uses.Copies)}]");
        return parts.Count == 0 ? "" : " " + string.Join(" ", parts);
    }
}
