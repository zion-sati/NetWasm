// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;
using static NetWasm.Compiler.Metadata.Tests.NativeStructs.NativeFieldFixtures;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativeClassFieldPlannerTests
{
    private readonly NativeStructSource _structs = new();

    private static NativeClassFieldPlanner Planner() => new(new NativeStructSource(), new NativeStructSource());

    [Theory]
    [InlineData("System", "MulticastDelegate", nameof(NativeReferenceKind.Delegate))]
    [InlineData("System.Runtime.InteropServices", "SafeHandle", nameof(NativeReferenceKind.SafeHandle))]
    [InlineData("System.Runtime.InteropServices", "CriticalHandle", nameof(NativeReferenceKind.CriticalHandle))]
    public void AClassOnADelegateOrAHandleIsAPointer(string typeNamespace, string name, string kind)
    {
        var (middle, outer) = (Class("Middle"), Class("Outer"));
        _structs.Bases[outer] = middle;
        _structs.Bases[middle] = Class(name, typeNamespace);

        var planned = Reference(new NativeClassFieldPlanner(_structs, _structs).Plan(Declared(outer), Pass(8), new FixedTypePlanner(null)));

        Assert.Equal((Enum.Parse<NativeReferenceKind>(kind), 0, 0, 8, 8), planned);
    }

    // A field of the base type itself: desktop .NET converts what it holds by its own type.
    [Theory]
    [InlineData("System", "Delegate", nameof(NativeReferenceKind.Delegate))]
    [InlineData("System", "MulticastDelegate", nameof(NativeReferenceKind.Delegate))]
    [InlineData("System.Runtime.InteropServices", "SafeHandle", nameof(NativeReferenceKind.SafeHandle))]
    public void ABaseTypesOwnFieldIsAPointer(string typeNamespace, string name, string kind) =>
        Assert.Equal(Enum.Parse<NativeReferenceKind>(kind),
            Reference(Planner().Plan(Declared(Class(name, typeNamespace)), Pass(), new FixedTypePlanner(null)))!.Value.Kind);

    // Desktop .NET refuses a generic delegate type, and takes a class derived from a generic one that is none.
    [Fact]
    public void AGenericDelegateIsRejected()
    {
        var generic = CliTypeIdentity.GenericInstantiation(Class("Action`1", "System"), [I4]);
        _structs.Bases[generic] = Class("MulticastDelegate", "System");
        var pass = Pass();

        Assert.Null(new NativeClassFieldPlanner(_structs, _structs).Plan(Declared(generic), pass, new FixedTypePlanner(null)));
        Assert.True(pass.Rejected);
    }

    [Fact]
    public void AFormattedClassIsInline()
    {
        var inner = _structs.Add("Inner", [], valueType: false);
        var planner = new NativeClassFieldPlanner(_structs, _structs);
        var pass = Pass();

        Assert.Equal((NativeReferenceKind.EmbeddedClass, 0, 0, 12, 4), Reference(planner.Plan(Declared(inner), pass, new FixedTypePlanner(Layout(12, 4)))));
        Assert.Null(planner.Plan(Declared(inner), pass, new FixedTypePlanner(null)));
        Assert.False(pass.Rejected);
    }

    [Theory]
    [InlineData("StringBuilder", true)]
    [InlineData("Interface", true)]
    [InlineData("Automatic", true)]
    [InlineData("Unknown", false)]
    public void AClassWithoutLayoutIsRejectedWhereItCanBeRead(string name, bool rejected)
    {
        var automatic = _structs.Add("Automatic", [], CliTypeLayoutKind.Auto, valueType: false);
        var contract = _structs.Add("Interface", [], valueType: false);
        _structs.Change(contract, definition => definition with { IsInterface = true });
        var type = name switch { "StringBuilder" => Class(name, "System.Text"), "Automatic" => automatic, "Interface" => contract, _ => Class(name) };
        var pass = Pass();

        Assert.Null(new NativeClassFieldPlanner(_structs, _structs).Plan(Declared(type), pass, new FixedTypePlanner(Layout(4, 4))));
        Assert.Equal(rejected, pass.Rejected);
    }

    [Fact]
    public void ItsArgumentsAreRequired()
    {
        var types = new FixedTypePlanner(null);
        Assert.Throws<ArgumentNullException>("field", () => Planner().Plan(null!, Pass(), types));
        Assert.Throws<ArgumentNullException>("pass", () => Planner().Plan(Declared(I4), null!, types));
        Assert.Throws<ArgumentNullException>("types", () => Planner().Plan(Declared(I4), Pass(), null!));
    }
}
