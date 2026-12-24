// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;

namespace NetWasm.Compiler.Wasm.Tests.DivRem;

public sealed class DivRemOperationReaderTests
{
    public static IEnumerable<object[]> Cases() =>
        from primitive in DivRemFixtures.Primitives
        from target in new[] { WasmTargetLayout.Wasm32, WasmTargetLayout.Wasm64 }
        select new object[] { primitive, target };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReadsTheElementItsWidthItsSignAndTheLocalsOfTheCall(string primitive, WasmTargetLayout target)
    {
        var request = DivRemFixtures.Request(primitive, target);
        var element = DivRemFixtures.Element(primitive);
        var kind = DivRemFixtures.Kind(primitive);
        var size = DivRemFixtures.Size(primitive, target);
        var reader = new DivRemOperationReader(new RecordingLayoutProvider(target), new DivRemFixtures.TupleLayouts(DivRemFixtures.Tuple(element, element), element, size, size * 2));

        var operation = reader.Read(request);

        var usesI64 = kind == CliValueKind.I8 || kind == CliValueKind.NativeInt && target.UsesMemory64;
        Assert.Same(request, operation.Request);
        Assert.Equal(element, operation.Element);
        Assert.Equal(size, operation.ElementSize);
        Assert.Equal(usesI64, operation.UsesI64);
        Assert.Equal(primitive is "u1" or "u2" or "char" or "u4" or "u8" or "nativeuint", operation.Unsigned);
        Assert.Equal(request.Local(0, kind), operation.Left);
        Assert.Equal(request.Local(1, kind), operation.Right);
        Assert.Equal(usesI64 ? request.Instruction.Context.NumericTemporaryI8 : request.Instruction.Context.NumericTemporaryI4, operation.SavedLeft);
    }

    // The call consumes two operands of one integral type and returns a ValueTuple of that type twice, in a result twice its size.
    [Theory]
    [InlineData("consumes one operand")]
    [InlineData("returns the element")]
    [InlineData("has one parameter type")]
    [InlineData("has parameters of two types")]
    [InlineData("returns a one-element tuple")]
    [InlineData("returns a tuple of another quotient type")]
    [InlineData("returns a tuple of another remainder type")]
    [InlineData("takes a type that is not integral")]
    [InlineData("has a result of another size")]
    public void RejectsACallThatIsNotAnIntegralDivRemBeforeWritingAnything(string shape)
    {
        var element = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
        var other = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
        if (shape == "takes a type that is not integral")
        {
            element = CliTypeIdentity.Primitive("r8", CliValueKind.F8);
        }
        var tuple = shape switch
        {
            "returns a one-element tuple" => DivRemFixtures.Tuple(element),
            "returns a tuple of another quotient type" => DivRemFixtures.Tuple(other, element),
            "returns a tuple of another remainder type" => DivRemFixtures.Tuple(element, other),
            _ => DivRemFixtures.Tuple(element, element),
        };
        var request = shape switch
        {
            "returns the element" => DivRemFixtures.Request(element, element, DivRemFixtures.Context("i8", WasmTargetLayout.Wasm32, false), WasmTargetLayout.Wasm32),
            "consumes one operand" => DivRemFixtures.Request(element, tuple, DivRemFixtures.Context("i8", WasmTargetLayout.Wasm32, false), WasmTargetLayout.Wasm32, consumed: 1),
            "has one parameter type" => DivRemFixtures.Request(element, tuple, DivRemFixtures.Context("i8", WasmTargetLayout.Wasm32, false), WasmTargetLayout.Wasm32, oneParameter: true),
            "has parameters of two types" => DivRemFixtures.Request(element, tuple, DivRemFixtures.Context("i8", WasmTargetLayout.Wasm32, false), WasmTargetLayout.Wasm32, second: other),
            _ => DivRemFixtures.Request(element, tuple, DivRemFixtures.Context("i8", WasmTargetLayout.Wasm32, false), WasmTargetLayout.Wasm32),
        };
        var reader = new DivRemOperationReader(
            new RecordingLayoutProvider(WasmTargetLayout.Wasm32),
            new DivRemFixtures.TupleLayouts(tuple, element, 8, shape == "has a result of another size" ? 24 : 16));

        var failure = Assert.Throws<InvalidOperationException>(() => reader.Read(request));

        Assert.Contains("IntegerDivRem", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);

        Assert.Throws<ArgumentNullException>(() => new DivRemOperationReader(null!, layouts));
        Assert.Throws<ArgumentNullException>(() => new DivRemOperationReader(layouts, null!));
    }
}
