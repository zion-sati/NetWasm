// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class AllocationConstructReaderTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    // What the fakes resolve an instruction's type and call to.
    private CliTypeIdentity _type = Int;
    private MethodInstanceModel? _called;

    [Theory]
    [InlineData(CilOperation.Box, "boxing int")]
    [InlineData(CilOperation.NewRectangularArray, "new int (an array)")]
    [InlineData(CilOperation.NewBoundedRectangularArray, "new int (an array)")]
    [InlineData(CilOperation.GetObjectType, "GetType()")]
    public void AnAllocationIsReadAtItsOwnOffset(CilOperation operation, string description)
    {
        Assert.Equal([new(0x20, description)], Read(Instruction(operation)));
    }

    // One type's object would be static data where a runtime reads it, which a barebones module has none of.
    [Fact]
    public void AGetTypeOfAKnownTypeNeedsATypeObjectToo() =>
        Assert.Equal([new(0x20, "GetType()")], Read(Instruction(CilOperation.GetObjectType, new CilOperand.ExactType(Int))));

    // Boxing a value that is a reference already, as generic code may, makes nothing.
    [Fact]
    public void BoxingAReferenceIsNotAnAllocation()
    {
        _type = BarebonesFixtures.Class("Node");

        Assert.Empty(Read(Instruction(CilOperation.Box)));
    }

    [Fact]
    public void OnlyAnObjectTheSourceDoesNotNameIsRefused()
    {
        _called = BarebonesFixtures.Method(1, ".ctor", BarebonesFixtures.Class("Handler"));
        Assert.Equal([new(0x20, "a delegate (a lambda or method group)")], Read(Instruction(CilOperation.NewObject)));

        _called = BarebonesFixtures.Method(1, ".ctor", BarebonesFixtures.Class("Node"));
        Assert.Empty(Read(Instruction(CilOperation.NewObject)));
        Assert.Empty(Read(Instruction(CilOperation.NewArray)));

        _called = BarebonesFixtures.Method(1, ".ctor", CliTypeIdentity.Named(EmissionFixtures.App, "", "Point", true));
        Assert.Empty(Read(Instruction(CilOperation.NewObject)));

        _called = null;
        Assert.Empty(Read(Instruction(CilOperation.NewObject)));
    }

    // `throw new Exception()` is one fault, which the throw names.
    [Fact]
    public void AnExceptionMadeToBeThrownIsNotASecondSite()
    {
        _called = BarebonesFixtures.Method(1, ".ctor", BarebonesFixtures.Class("Handler"));

        Assert.Empty(Read(Instruction(CilOperation.NewObject), Instruction(CilOperation.Throw)));
        Assert.Single(Read(Instruction(CilOperation.NewObject), Instruction(CilOperation.Nop), Instruction(CilOperation.Throw)));
    }

    [Theory]
    [InlineData(CilOperation.Call, "Allocate", true)]
    [InlineData(CilOperation.CallVirtual, "Allocate", true)]
    [InlineData(CilOperation.Call, "Read", false)]
    [InlineData(CilOperation.CallVirtual, null, false)]
    public void ACallThatTheRuntimeAllocatesForIsAnAllocation(CilOperation operation, string? called, bool allocates)
    {
        _called = called is null ? null : Extern(called);

        Assert.Equal(allocates ? [new(0x20, "a call of Allocate, which allocates")] : Array.Empty<BarebonesConstruct>(),
            Read(Instruction(operation)));
    }

    // The method that C# calls for `with` is the record's own, and its `new` is not in the source.
    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void WithOnARecordClassMakesAnObject(CilOperation operation)
    {
        _called = BarebonesFixtures.Method(1, "<Clone>$", BarebonesFixtures.Class("Row"));

        Assert.Equal([new(0x20, "`with` on the record class Row, which makes a new object: make Row a record struct, or create the object with new")],
            Read(Instruction(operation)));
    }

    // The library's own method of the name is code like the rest, and its own calls are read.
    [Fact]
    public void ACallOfAMethodWithABodyIsNotAnAllocation()
    {
        _called = BarebonesFixtures.Method(1, "Allocate");
        Assert.True(_called.Definition.HasBody);

        Assert.Empty(Read(Instruction(CilOperation.Call)));
    }

    private static MethodInstanceModel Extern(string name)
    {
        var method = BarebonesFixtures.Method(1, name);
        return method with { Definition = method.Definition with { RelativeVirtualAddress = 0 } };
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var (calls, types, runtime, objects, boxes, names) = (Calls(), Types(), Runtime(), Objects(), Boxes(), new TypeDisplayNamer());
        Assert.Throws<ArgumentNullException>("calledMethods", () => new AllocationConstructReader(null!, types, runtime, objects, boxes, names));
        Assert.Throws<ArgumentNullException>("typeOperands", () => new AllocationConstructReader(calls, null!, runtime, objects, boxes, names));
        Assert.Throws<ArgumentNullException>("runtimeAllocations", () => new AllocationConstructReader(calls, types, null!, objects, boxes, names));
        Assert.Throws<ArgumentNullException>("newObjects", () => new AllocationConstructReader(calls, types, runtime, null!, boxes, names));
        Assert.Throws<ArgumentNullException>("boxes", () => new AllocationConstructReader(calls, types, runtime, objects, null!, names));
        Assert.Throws<ArgumentNullException>("names", () => new AllocationConstructReader(calls, types, runtime, objects, boxes, null!));
        var reader = new AllocationConstructReader(calls, types, runtime, objects, boxes, names);
        Assert.Throws<ArgumentNullException>("body", () => reader.Read(null!, BarebonesFixtures.Program(), EmissionFixtures.Options).ToArray());
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(Body(), null!, EmissionFixtures.Options).ToArray());
    }

    private BarebonesConstruct[] Read(params CilInstruction[] instructions) =>
        [.. new AllocationConstructReader(Calls(), Types(), Runtime(), Objects(), Boxes(), new TypeDisplayNamer())
            .Read(Body(instructions), BarebonesFixtures.Program(), EmissionFixtures.Options)];

    private ICalledMethodResolverFactory Calls() => EmissionFixtures.Fake<ICalledMethodResolverFactory>((_, _) =>
        EmissionFixtures.Fake<ICalledMethodResolver>((_, _) => _called));

    private ITypeOperandResolverFactory Types() => EmissionFixtures.Fake<ITypeOperandResolverFactory>((_, _) =>
        EmissionFixtures.Fake<ITypeOperandResolver>((_, _) => _type));

    private static IRuntimeAllocationSafepointClassifier Runtime() => EmissionFixtures.Fake<IRuntimeAllocationSafepointClassifier>(
        (_, arguments) => ((MethodInstanceModel)arguments[0]!).Definition.Name == "Allocate");

    private static NewObjectDescriber Objects() => new();

    private static BoxDescriber Boxes() => new(new TypeDisplayNamer());

    private static CilInstruction Instruction(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None()) { OriginalOffset = 0x20 };

    private static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(ValidationTestData.Method(), 1, [], [.. instructions.Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 }),
            new(instructions.Length, instructions.Length + 1, CilOperation.Return, new CilOperand.None())]);
}
