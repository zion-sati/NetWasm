// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeStructTypePlannerTests
{
    private readonly NativeStructSource _structs = new();

    [Fact]
    public void ATypesFieldsArePlannedOnceWhileItIsActive()
    {
        var point = _structs.Add("Point", [("X", I4, null)]);
        var layout = Layout(4, 4);
        var fields = new Fields(layout);
        var planner = new NativeStructTypePlanner(_structs, fields);
        var pass = Pass(structure: false);

        Assert.Same(layout, planner.Plan(point, pass));
        Assert.Same(layout, planner.Plan(point, pass));
        Assert.Equal((2, 2, true), (fields.Calls, fields.CyclesStopped, pass.Active.Count == 0));
    }

    [Theory]
    [InlineData("Enum")]
    [InlineData("Inline")]
    [InlineData("Generic")]
    [InlineData("Unknown")]
    [InlineData("Instance")]
    public void ATypeWithNoNativeLayoutIsNotPlanned(string kind)
    {
        var type = _structs.Add("Point", []);
        _structs.Change(type, definition => kind switch
        {
            "Enum" => definition with { IsEnum = true },
            "Inline" => definition with { InlineArrayLength = 2 },
            "Generic" => definition with { GenericArity = 1 },
            _ => definition,
        });
        if (kind == "Unknown") type = Struct("Unknown");
        if (kind == "Instance") type = CliTypeIdentity.GenericInstantiation(type, [I4]);
        var fields = new Fields(Layout(4, 4));

        Assert.Null(new NativeStructTypePlanner(_structs, fields).Plan(type, Pass()));
        Assert.Equal(0, fields.Calls);
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public void OnlyAStructuresClassWithoutLayoutIsRejected(bool valueType, bool structure, bool rejected)
    {
        var automatic = _structs.Add("Automatic", [], CliTypeLayoutKind.Auto, valueType: valueType);
        var pass = Pass(structure: structure);

        Assert.Null(new NativeStructTypePlanner(_structs, new Fields(Layout(4, 4))).Plan(automatic, pass));
        Assert.Equal(rejected, pass.Rejected);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var planner = new NativeStructTypePlanner(_structs, new Fields(null));
        Assert.Throws<ArgumentNullException>("type", () => planner.Plan(null!, Pass()));
        Assert.Throws<ArgumentNullException>("pass", () => planner.Plan(I4, null!));
    }

    // Asks for the type it is given again, as a field of the struct's own type would.
    private sealed class Fields(NativeStructLayout? layout) : INativeStructFieldsPlanner
    {
        public int Calls { get; private set; }
        public int CyclesStopped { get; private set; }

        public NativeStructLayout? Plan(CliTypeIdentity type, TypeDefinitionModel definition, ImmutableArray<FieldDefinitionModel> fields,
            NativeStructPass pass, INativeStructTypePlanner types)
        {
            Calls++;
            if (types.Plan(type, pass) is null) CyclesStopped++;
            return layout;
        }
    }
}
