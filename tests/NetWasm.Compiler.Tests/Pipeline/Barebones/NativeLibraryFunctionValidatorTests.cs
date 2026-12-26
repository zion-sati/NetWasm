// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Pipeline.Barebones;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm;

namespace NetWasm.Compiler.Tests.Pipeline.Barebones;

public sealed class NativeLibraryFunctionValidatorTests
{
    private static readonly ImmutableArray<(string, string)> Archives = [("one", "one.a"), ("one", "more.a"), ("two", "two.a")];

    private readonly List<string> _read = [];

    [Fact]
    public void EveryFunctionIsLookedForInItsOwnLibrarysArchives()
    {
        Validate(WasmTarget.Wasm32, new("one", "add", [WasmValueType.I32, WasmValueType.I32], WasmValueType.I32),
            new("one", "keep", [WasmValueType.I32], null));

        Assert.Equal(["one.a", "more.a"], _read);
    }

    // An address is as wide as the target's memory.
    [Fact]
    public void APointersWidthIsTheTargets()
    {
        Validate(WasmTarget.Wasm64, new WasmNativeImport("one", "keep", [WasmValueType.I64], null));

        Assert.Equal("'keep' is declared as (i32) -> nothing, and the native library 'one' defines it as (i64) -> nothing",
            Failure(WasmTarget.Wasm64, new WasmNativeImport("one", "keep", [WasmValueType.I32], null)));
    }

    [Fact]
    public void OnlyTheFixedParametersOfAVariadicFunctionAreKnown() =>
        Validate(WasmTarget.Wasm32, new WasmNativeImport("two", "print", [WasmValueType.I32, WasmValueType.I32], WasmValueType.I32));

    [Fact]
    public void EveryProblemIsNamed() =>
        Assert.Equal("the native library 'two' does not define 'add'; " +
            "'add' is declared as () -> f64, and the native library 'one' defines it as (i32, i32) -> i32",
            Failure(WasmTarget.Wasm32, new("two", "add", [], null), new("one", "add", [], WasmValueType.F64)));

    [Fact]
    public void TheArchiveReaderIsRequired() =>
        Assert.Throws<ArgumentNullException>("archives", () => new NativeLibraryFunctionValidator(null!));

    private string Failure(WasmTarget target, params WasmNativeImport[] functions)
    {
        var diagnostic = Assert.Throws<CompilerException>(() => Validate(target, functions)).Diagnostic;
        Assert.Equal(DiagnosticCode.NativeInterop, diagnostic.Code);
        return diagnostic.Message;
    }

    private void Validate(WasmTarget target, params WasmNativeImport[] functions) =>
        new NativeLibraryFunctionValidator(EmissionFixtures.Fake<INativeArchiveFunctionTypeReader>((_, arguments) =>
        {
            var path = (string)arguments[0]!;
            _read.Add(path);
            return path switch
            {
                "one.a" => Types(("add", new([CliValueKind.I4, CliValueKind.I4], CliValueKind.I4))),
                "more.a" => Types(("keep", new([CliValueKind.NativeInt], CliValueKind.Void))),
                _ => Types(("print", new([CliValueKind.I4], CliValueKind.I4) { Variadic = true })),
            };
        })).Validate([.. functions], Archives, target);

    private static ImmutableDictionary<string, NativeFunctionType> Types(params (string Name, NativeFunctionType Type)[] functions) =>
        functions.ToImmutableDictionary(static function => function.Name, static function => function.Type);
}
