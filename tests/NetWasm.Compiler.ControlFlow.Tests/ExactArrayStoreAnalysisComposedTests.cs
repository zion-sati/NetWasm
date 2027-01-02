// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests;

using Code = (CilOperation Operation, CilOperand Operand, int Depth);

// A store of a value of the element type into an array whose static element type is its actual one cannot throw
// ArrayTypeMismatchException: an array from newarr, or a local, argument or field typed as an array of string or of a
// sealed class, followed on every path to the store. Each body's offsets are its indices; each instruction carries the depth of its entry stack, and a depth
// of -1 records none.
public sealed class ExactArrayStoreAnalysisComposedTests
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity String = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.Primitive("object", CliValueKind.ManagedReference, isValueType: false);
    private static readonly CliTypeIdentity Sealed = Class("Sealed");
    private static readonly CliTypeIdentity Open = Class("Open");
    private static readonly CliTypeIdentity Interface = Class("Interface");
    private static readonly CliTypeIdentity SealedBox = CliTypeIdentity.GenericInstantiation(Class("Box`1"), [String]);
    private static readonly CliTypeIdentity OpenBox = CliTypeIdentity.GenericInstantiation(Class("Box`1"),
        [CliTypeIdentity.GenericParameter(false, 0)]);
    private static readonly EntityKey Strings = new(Assembly, 0x04000001);
    private static readonly EntityKey Objects = new(Assembly, 0x04000002);
    private static readonly EntityKey Holder = new(Assembly, 0x02000009);

    public static TheoryData<string, Code[], CliTypeIdentity[], int[]> Shapes => new()
    {
        { "newarr", [Constant(1, 0), (CilOperation.NewArray, Type(String), 1), Constant(0, 1), Null(2), Store(3), Return(0)], [], [4] },
        { "a static field read by its key, of string[]", [(CilOperation.LoadStaticField, Field(Strings), 0), Constant(0, 1), Null(2),
            Store(3), Return(0)], [], [3] },
        { "a static field read by its key, of object[]", [(CilOperation.LoadStaticField, Field(Objects), 0), Constant(0, 1), Null(2),
            Store(3), Return(0)], [], [] },
        { "an instance field resolved, of a sealed class's array", [Null(0), (CilOperation.LoadField, Resolved(Sealed), 1),
            Constant(0, 1), Null(2), Store(3), Return(0)], [], [4] },
        { "an instance field resolved, of an open class's array", [Null(0), (CilOperation.LoadField, Resolved(Open), 1),
            Constant(0, 1), Null(2), Store(3), Return(0)], [], [] },
        { "a local of a sealed class's array", [Local(0, 0), Constant(0, 1), Null(2), Store(3), Return(0)], [Of(Sealed)], [3] },
        { "a local of an interface's array", [Local(0, 0), Constant(0, 1), Null(2), Store(3), Return(0)], [Of(Interface)], [] },
        { "a local of a sealed generic instance's array", [Local(0, 0), Constant(0, 1), Null(2), Store(3), Return(0)], [Of(SealedBox)], [3] },
        { "a local of an open generic instance's array", [Local(0, 0), Constant(0, 1), Null(2), Store(3), Return(0)], [Of(OpenBox)], [] },
        { "a local of object[]", [Local(0, 0), Constant(0, 1), Null(2), Store(3), Return(0)], [Of(Object)], [] },
        { "a local of int[], stored by stelem", [Local(0, 0), Constant(0, 1), Constant(1, 2),
            (CilOperation.StoreArrayElement, Type(Int32), 3), Return(0)], [Of(Int32)], [] },
        { "a local that is no array", [Local(0, 0), Constant(0, 1), Null(2), Store(3), Return(0)], [Object], [] },
        { "an argument of string[], stored by stelem", [(CilOperation.LoadArgument, new CilOperand.Index(1), 0), Constant(0, 1), Null(2),
            (CilOperation.StoreArrayElement, Type(String), 3), Return(0)], [], [3] },
        { "a string into a string[]", [Local(0, 0), Constant(0, 1), (CilOperation.LoadString, new CilOperand.UserString("a"), 2),
            Store(3), Return(0)], [Of(String)], [3] },
        { "an object into a string[]", [Local(0, 0), Constant(0, 1), Local(1, 2), Store(3), Return(0)], [Of(String), Object], [] },
        { "an object into a new object[]", [Constant(1, 0), (CilOperation.NewArray, Type(Object), 1), Constant(0, 1), Local(0, 2),
            Store(3), Return(0)], [Object], [4] },
        { "an element of a string[] into another", [Local(0, 0), Constant(0, 1), Local(0, 2), Constant(1, 3),
            (CilOperation.LoadArrayElementReference, None, 4), Store(3), Return(0)], [Of(String)], [5] },
        { "an element of an object[] into a string[]", [Local(0, 0), Constant(0, 1), Local(1, 2), Constant(1, 3),
            (CilOperation.LoadArrayElementReference, None, 4), Store(3), Return(0)], [Of(String), Of(Object)], [] },
        { "a duplicated array", [Constant(1, 0), (CilOperation.NewArray, Type(String), 1), (CilOperation.Duplicate, None, 1),
            Constant(0, 2), Null(3), Store(4), (CilOperation.Pop, None, 1), Return(0)], [], [5] },
        // An array initializer stores through a copy of the array each time; the store leaves the array under it exact.
        { "an initializer of two elements", [Constant(2, 0), (CilOperation.NewArray, Type(Object), 1), (CilOperation.Duplicate, None, 1),
            Constant(0, 2), Null(3), Store(4), (CilOperation.Duplicate, None, 1), Constant(1, 2), Null(3), Store(4),
            (CilOperation.Pop, None, 1), Return(0)], [], [5, 9] },
        // The recorded heights decide: a store recorded as leaving four values is read as an instruction whose effect is
        // not known, so the copy of the array under the top stays exact.
        { "a store the heights disagree with", [Constant(2, 0), (CilOperation.NewArray, Type(Object), 1), (CilOperation.Duplicate, None, 1),
            Constant(0, 2), Null(3), Store(4), Store(4), Return(1)], [], [5, 6] },
        // The array lies under the index when control branches, as when the stored value takes a branch to compute.
        { "an exact array on both arms", [Constant(1, 0), (CilOperation.NewArray, Type(String), 1), Constant(0, 1),
            (CilOperation.LoadArgument, new CilOperand.Index(0), 2), Branch(CilOperation.BranchIfTrue, 7, 3), Null(2),
            Branch(CilOperation.Branch, 8, 3), Null(2), Store(3), Return(0)], [], [8] },
        { "two exact arrays meeting", [(CilOperation.LoadArgument, new CilOperand.Index(0), 0), Branch(CilOperation.BranchIfTrue, 5, 1),
            (CilOperation.LoadStaticField, Field(Strings), 0), Constant(0, 1), Branch(CilOperation.Branch, 7, 2),
            (CilOperation.LoadStaticField, Field(Strings), 0), Constant(0, 1), Null(2), Store(3), Return(0)], [], [8] },
        { "an exact array meeting an inexact one", [(CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            Branch(CilOperation.BranchIfTrue, 5, 1), (CilOperation.LoadStaticField, Field(Objects), 0), Constant(0, 1),
            Branch(CilOperation.Branch, 7, 2), (CilOperation.LoadStaticField, Field(Strings), 0), Constant(0, 1), Null(2), Store(3),
            Return(0)], [], [] },
        { "a successor with no stack recorded", [Constant(1, 0), (CilOperation.NewArray, Type(String), -1), Constant(0, 1), Null(2),
            Store(3), Return(0)], [], [] },
        // The inexact arm's target is recorded at another depth, so only the exact arm is followed.
        { "a branch target recorded at another depth", [(CilOperation.LoadArgument, new CilOperand.Index(0), 0),
            Branch(CilOperation.BranchIfTrue, 5, 1), (CilOperation.LoadStaticField, Field(Strings), 0), Constant(0, 1),
            Branch(CilOperation.Branch, 7, 2), (CilOperation.LoadStaticField, Field(Objects), 2), Constant(0, 1), Null(2), Store(3),
            Return(0)], [], [8] },
        { "a duplicate with nothing recorded under it", [(CilOperation.Duplicate, None, 0), Null(1), Constant(0, 2), Null(3),
            Store(4), Return(1)], [], [] },
        { "the last instruction", [Constant(1, 0), (CilOperation.NewArray, Type(String), 1), Constant(0, 1), Null(2), Store(3)], [], [4] },
    };

    [Theory]
    [MemberData(nameof(Shapes))]
    public void FindsTheStoresIntoArraysOfTheirExactElementType(string shape, Code[] code, CliTypeIdentity[] locals, int[] exact)
    {
        Assert.True(exact.ToHashSet().SetEquals(Analyze(code, locals, new Types())), shape);
    }

    [Fact]
    public void ABodyWithNoStoreIsNotRead()
    {
        Assert.Empty(new ExactArrayStoreAnalysisFactory().Create(new Types(), new Fields()).ExactStores(
            [new(0, 1, CilOperation.Return, None)], new Dictionary<int, ImmutableArray<CliValueKind>>(), [], Unused));
    }

    [Fact]
    public void ResolvesEachElementTypeOnce()
    {
        var types = new Types();

        Assert.Equal([3, 7], Analyze([Local(0, 0), Constant(0, 1), Null(2), Store(3), Local(0, 0), Constant(1, 1), Null(2), Store(3), Return(0)],
            [Of(Sealed)], types).Order());
        Assert.Equal(1, types.Resolved);
    }

    [Fact]
    public void AFieldLoadWithoutAFieldFailsLoudly()
    {
        var error = Assert.Throws<InvalidOperationException>(() =>
            Analyze([(CilOperation.LoadStaticField, None, 0), Constant(0, 1), Null(2), Store(3), Return(0)], [], new Types()));
        Assert.Contains("at 0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ExactArrayStoreAnalysisFactory().Create(null!, new Fields()));
        Assert.Throws<ArgumentNullException>(() => new ExactArrayStoreAnalysisFactory().Create(new Types(), null!));
        var analysis = new ExactArrayStoreAnalysisFactory().Create(new Types(), new Fields());
        Assert.Throws<ArgumentNullException>(() => analysis.ExactStores([], null!, [], Unused));
        Assert.Throws<ArgumentNullException>(() => analysis.ExactStores([], new Dictionary<int, ImmutableArray<CliValueKind>>(), [], null!));
    }

    private static ImmutableHashSet<int> Analyze(Code[] code, CliTypeIdentity[] locals, Types types)
    {
        var instructions = code.Select(static (step, index) => new CilInstruction(index, index + 1, step.Operation, step.Operand))
            .ToImmutableArray();
        var stacks = code.Select(static (step, index) => (step, index)).Where(static entry => entry.step.Depth >= 0)
            .ToDictionary(static entry => entry.index,
                static entry => Enumerable.Repeat(CliValueKind.ManagedReference, entry.step.Depth).ToImmutableArray());
        CliTypeIdentity[] arguments = [Int32, Of(String)];
        return new ExactArrayStoreAnalysisFactory().Create(types, new Fields()).ExactStores(instructions, stacks, [.. locals], index => arguments[index]);
    }

    private static CliTypeIdentity Unused(int index) => throw new InvalidOperationException("No argument is read.");

    private static CliTypeIdentity Class(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, false);

    private static CliTypeIdentity Of(CliTypeIdentity element) => CliTypeIdentity.SzArray(element);

    private static CilOperand None => new CilOperand.None();

    private static CilOperand.TypeIdentity Type(CliTypeIdentity type) => new CilOperand.TypeIdentity(type);

    private static CilOperand.Entity Field(EntityKey key) => new CilOperand.Entity(key);

    private static CilOperand.FieldInstance Resolved(CliTypeIdentity element) => new CilOperand.FieldInstance(new(
        new FieldDefinitionModel(new(Assembly, 0x04000003), Holder, "Items", CliValueKind.ManagedReference, false),
        CliTypeIdentity.Named(Assembly, "Fixture", "Holder", false), Of(element)));

    private static Code Constant(int value, int depth) => (CilOperation.LoadInt32, new CilOperand.ConstantI4(value), depth);

    private static Code Null(int depth) => (CilOperation.LoadNull, None, depth);

    private static Code Local(int index, int depth) => (CilOperation.LoadLocal, new CilOperand.Index(index), depth);

    private static Code Store(int depth) => (CilOperation.StoreArrayElementReference, None, depth);

    private static Code Branch(CilOperation operation, int target, int depth) => (operation, new CilOperand.BranchTarget(target), depth);

    private static Code Return(int depth) => (CilOperation.Return, None, depth);

    // Sealed and Box`1 are sealed classes, Interface a sealed-looking interface, anything else an open class.
    private sealed class Types : ITypeDefinitionResolver
    {
        public int Resolved { get; private set; }

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity)
        {
            Resolved++;
            var name = identity.CanonicalName;
            return new TypeDefinitionModel(Holder, "Fixture", name, false, [], [])
            {
                IsSealed = name.Contains("Sealed", StringComparison.Ordinal) || name.Contains("Box`1", StringComparison.Ordinal) ||
                    name.Contains("Interface", StringComparison.Ordinal),
                IsInterface = name.Contains("Interface", StringComparison.Ordinal),
            };
        }
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, Holder, "Cache", CliValueKind.ManagedReference, true) { SignatureType = Of(key == Strings ? String : Object) };
    }
}
