// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSimilarFunctionFinderTests
{
    [Fact]
    public void FunctionsThatDifferInConstantsAndCalleesAreSimilar()
    {
        (uint, byte[])[] functions =
        [
            (0, Body([], Const(1), Call(3))), (1, Body([])), (0, Body([], Const(9), Call(4))), (1, Body([], Call(1))), (1, Body([], Call(3))),
        ];

        var found = Find(functions);

        Assert.Equal([[0, 2], [3, 4]], found.Select(set => set.Copies.Select(copy => copy.Function)));
        Assert.Equal([0u, 1u], found.Select(set => set.Type));
        Assert.Equal([[1L, 3L], [9L, 4L]], found[0].Copies.Select(copy => copy.Places.Select(place => place.Value)));
    }

    // The two bodies are the same bytes; what they do with their argument is not.
    [Fact]
    public void FunctionsOfDifferentTypesAreNotSimilar() =>
        Assert.Empty(Find([(0, Body([], Const(1))), (2, Body([], Const(1)))]));

    [Fact]
    public void FunctionsWithDifferentCodeAreNotSimilar() =>
        Assert.Empty(Find([(0, Body([], Const(1))), (0, Body([], Const(1), [Drop], Const(1)))]));

    [Fact]
    public void RejectsMissingArguments()
    {
        var finder = new WasmSimilarFunctionFinder(new WasmFunctionShapeReader());
        Assert.Throws<ArgumentNullException>(() => new WasmSimilarFunctionFinder(null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => finder.Find([], null!));
    }

    private static IReadOnlyList<WasmSimilarFunctions> Find((uint, byte[])[] functions) =>
        new WasmSimilarFunctionFinder(new WasmFunctionShapeReader()).Find(FunctionModule(functions), TypesOf(functions));
}
