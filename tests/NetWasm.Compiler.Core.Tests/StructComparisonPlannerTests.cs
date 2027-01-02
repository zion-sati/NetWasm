// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Core.Tests;

public sealed class StructComparisonPlannerTests
{
    private static readonly CliTypeIdentity I4 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Reference = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);

    private readonly StructLibrary _library = new();

    [Fact]
    public void AStructWithoutAnEqualsIsComparedByItsFields()
    {
        var nested = _library.Define("Nested", [("X", I4), ("Text", Reference)]);
        var holder = _library.Define("Holder", [("Id", I4), ("Value", nested)]);

        Assert.Equal(["Id", "Value.X", "Value.Text"], Compared(holder));
        Assert.Equal(["Id", "Value.X", "Value.Text"], Hashed(holder));
    }

    // Its Equals is asked; the hash code is its own too, where it has one.
    [Fact]
    public void AStructWithItsOwnMethodsIsAsked()
    {
        var own = _library.Define("Own", [("X", I4)], "Equals", "GetHashCode");
        var holder = _library.Define("Holder", [("Id", I4), ("Value", own)]);

        Assert.Equal(["Id", "Value: OwnMethod"], Compared(holder));
        Assert.Equal(["Id", "Value: OwnMethod"], Hashed(holder));
        Assert.Equal(["X"], Compared(own));
    }

    // Values its Equals calls equal can differ in every field, so only what .NET hashes counts.
    [Fact]
    public void AStructWithAnEqualsAloneCountsInTheHashCodeOnlyAsTheFirstField()
    {
        var own = _library.Define("Own", [("X", I4), ("Y", I4)], "Equals");
        var first = _library.Define("First", [("Value", own), ("Id", I4)]);
        var last = _library.Define("Last", [("Id", I4), ("Value", own)]);
        var empty = _library.Define("Empty", [], "Equals");

        Assert.Equal(["Value: OwnMethod", "Id"], Compared(first));
        Assert.Equal(["Value.X", "Id"], Hashed(first));
        Assert.Equal(["Id"], Hashed(last));
        Assert.Equal(["Id"], Hashed(_library.Define("Holder", [("Value", empty), ("Id", I4)])));
    }

    [Fact]
    public void AGetHashCodeAloneIsNotAsked()
    {
        var hashed = _library.Define("Hashed", [("X", I4)], "GetHashCode");
        var holder = _library.Define("Holder", [("Value", hashed)]);

        Assert.Equal(["Value.X"], Compared(holder));
        Assert.Equal(["Value.X"], Hashed(holder));
    }

    // An empty nullable's value is not looked at, so it is asked as a whole when anything in it would be.
    [Fact]
    public void ANullableIsAskedWhereTheTypeInItWouldBe()
    {
        var own = _library.Define("Own", [("X", I4)], "Equals", "GetHashCode");
        var holds = _library.Define("Holds", [("Value", own)]);
        var plain = _library.Define("Plain", [("X", I4)]);
        var holder = _library.Define("Holder",
            [("Number", Nullable(I4)), ("Plain", Nullable(plain)), ("Own", Nullable(own)), ("Holds", Nullable(holds))]);
        string[] expected =
        [
            "Number.hasValue", "Number.value", "Plain.hasValue", "Plain.value.X", "Own: NullableOwnMethod", "Holds: NullableOwnMethod",
        ];

        Assert.Equal(expected, Compared(holder));
        Assert.Equal(expected, Hashed(holder));
    }

    [Fact]
    public void ANullableWithAnEqualsAloneInItHashesTheFirstField()
    {
        var own = _library.Define("Own", [("X", I4), ("Y", I4)], "Equals");

        Assert.Equal(["Value.value.X"], Hashed(_library.Define("Holder", [("Value", Nullable(own)), ("Again", Nullable(own))])));
    }

    // .NET compares no inline array that does not do it itself, but hashes a struct that holds one.
    [Fact]
    public void AnInlineArrayIsRefusedButForTheHashCodeOfItsHolder()
    {
        var own = _library.Define("Own", [("X", I4)], "Equals", "GetHashCode");
        var three = _library.Define("Three", [("Element", own)], 3);
        var holder = _library.Define("Holder", [("Values", three), ("Id", I4)]);

        Assert.Equal([": InlineArray"], Compared(three));
        Assert.Equal([": InlineArray"], Hashed(three));
        Assert.Equal(["Values: InlineArray", "Id"], Compared(holder));
        Assert.Equal(["Values.Element: OwnMethod", "Values.Element[1]: OwnMethod", "Values.Element[2]: OwnMethod", "Id"], Hashed(holder));
    }

    [Fact]
    public void AnInlineArrayWithItsOwnMethodsIsAsked()
    {
        var three = _library.Define("Three", [("Element", I4)], 3, "Equals", "GetHashCode");
        var holder = _library.Define("Holder", [("Values", three)]);

        Assert.Equal(["Values: OwnMethod"], Compared(holder));
        Assert.Equal(["Values: OwnMethod"], Hashed(holder));
    }

    // Its value has no hash code, which .NET finds out only where the field is the first.
    [Fact]
    public void ANullableInlineArrayCountsInTheHashCodeOnlyAsTheFirstField()
    {
        var three = _library.Define("Three", [("Element", I4)], 3);
        var first = _library.Define("First", [("Values", Nullable(three)), ("Id", I4)]);

        Assert.Equal(["Values: NullableOwnMethod", "Id"], Compared(first));
        Assert.Equal(["Values: NullableOwnMethod", "Id"], Hashed(first));
        Assert.Equal(["Id"], Hashed(_library.Define("Last", [("Id", I4), ("Values", Nullable(three))])));
        Assert.Equal(["Id"], Hashed(_library.Define("Deep", [("Id", I4), ("Value", Nullable(first))])));
    }

    // Only an override of object's Equals counts: not another overload, a static one, or one that hides it.
    [Theory]
    [InlineData("Equals(I4)")]
    [InlineData("static Equals")]
    [InlineData("new Equals")]
    [InlineData("nonvirtual Equals")]
    public void AnotherMethodOfTheNameIsNoOverride(string method)
    {
        var own = _library.Define("Own", [("X", I4)], method);

        Assert.Equal(["Value.X"], Compared(_library.Define("Holder", [("Value", own)])));
    }

    [Fact]
    public void AnAddressIsComparedAsItIs()
    {
        var pointer = CliTypeIdentity.UnmanagedPointer(I4);
        var field = Assert.Single(_library.Planner.Plan(pointer, StructComparison.Equality));

        Assert.Equal((pointer, FieldAnswer.Value), (field.Type, field.Answer));
        Assert.Empty(field.Path);
    }

    [Fact]
    public void AStructThatHoldsItselfIsRejected()
    {
        var loop = CliTypeIdentity.Named(StructLibrary.Assembly, "System", "Loop", isValueType: true);
        _library.Define("Loop", [("Again", loop)]);

        Assert.Throws<InvalidOperationException>(() => _library.Planner.Plan(loop, StructComparison.Equality));
    }

    // Each struct holds a nullable of the next one. What a nullable answers depends on all of them, and is worked out once.
    [Theory]
    [InlineData(StructComparison.Equality, 0)]
    [InlineData(StructComparison.HashCode, 0)]
    [InlineData(StructComparison.Equality, 0, "Equals", "GetHashCode")]
    [InlineData(StructComparison.HashCode, 0, "Equals", "GetHashCode")]
    [InlineData(StructComparison.HashCode, 0, "Equals")]
    [InlineData(StructComparison.Equality, 3)]
    [InlineData(StructComparison.HashCode, 3)]
    public void NestedNullablesAreLookedAtOnceEach(StructComparison comparison, int length, params string[] methods)
    {
        Assert.Equal(MostAsked(4), MostAsked(20));

        int MostAsked(int depth)
        {
            var library = new StructLibrary();
            var type = library.Define("Innermost", [("X", I4)], length, methods);
            for (var level = 0; level < depth; level++)
            {
                type = library.Define("Level" + level, [("Id", I4), ("Next", library.Nullable(type))]);
            }
            library.Planner.Plan(type, comparison);
            return library.Asked.Where(static asked => asked.Key.StartsWith("System.Level", StringComparison.Ordinal)).Max(static asked => asked.Value);
        }
    }

    [Fact]
    public void AStructThatHoldsANullableOfItselfIsRejected()
    {
        var loop = CliTypeIdentity.Named(StructLibrary.Assembly, "System", "Loop", isValueType: true);
        _library.Define("Loop", [("Again", Nullable(loop))]);

        Assert.Throws<InvalidOperationException>(() => _library.Planner.Plan(loop, StructComparison.Equality));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        var nullables = new NullableTypeResolver();
        Assert.Throws<ArgumentNullException>(() => _library.Planner.Plan(null!, StructComparison.Equality));
        Assert.Throws<ArgumentNullException>(() => new StructComparisonPlanner(null!, _library, _library, nullables));
        Assert.Throws<ArgumentNullException>(() => new StructComparisonPlanner(_library, null!, _library, nullables));
        Assert.Throws<ArgumentNullException>(() => new StructComparisonPlanner(_library, _library, null!, nullables));
        Assert.Throws<ArgumentNullException>(() => new StructComparisonPlanner(_library, _library, _library, null!));
    }

    private CliTypeIdentity Nullable(CliTypeIdentity type) => _library.Nullable(type);

    private string[] Compared(CliTypeIdentity type) => _library.Names(type, StructComparison.Equality);

    private string[] Hashed(CliTypeIdentity type) => _library.Names(type, StructComparison.HashCode);
}
