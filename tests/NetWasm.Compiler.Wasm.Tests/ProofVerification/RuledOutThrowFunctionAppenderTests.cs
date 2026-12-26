// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.ProofVerification;

public sealed class RuledOutThrowFunctionAppenderTests
{
    private static readonly FunctionIndexMap NoFunctions = new([], [], [], []);

    [Fact]
    public void AModuleThatVerifiesNoProofsGetsNoFunction()
    {
        var functions = new List<WasmFunctionDefinition>();

        Appender(WasmTarget.Wasm32).Append(functions, NoFunctions with { ManagedThrowFunctionIndex = OptionalFunctionIndex.At(9) });

        Assert.Empty(functions);
    }

    // One function for each set, in the order of the sets' values, so that a set's index follows from its value.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void EachSetsFunctionTrapsOnItsExceptionsAndForwardsAnyOther(WasmTarget target)
    {
        var functions = Append(target);

        Assert.Equal((int)RuledOutExceptions.All, functions.Count);
        for (var set = 1; set <= functions.Count; set++)
        {
            var ruledOut = (RuledOutExceptions)set;
            var function = functions[set - 1];
            Assert.Equal("managed.throw.ruledout." + ruledOut.ToString().Replace(", ", ".", StringComparison.Ordinal), function.Name);
            Assert.True(function.IsNoInlining);
            Assert.Equal(CliValueKind.Void, function.Type.Result);
            Assert.Equal([CliValueKind.ManagedReference], function.Type.Parameters.ToArray());
            var (constant, equal) = target == WasmTarget.Wasm64
                ? (WasmOpcodes.I64Constant, WasmOpcodes.I64Equal) : (WasmOpcodes.I32Constant, WasmOpcodes.I32Equal);
            var expected = new List<byte> { 0 };
            foreach (var kind in new[]
                     {
                         ManagedExceptionKind.NullReference, ManagedExceptionKind.IndexOutOfRange, ManagedExceptionKind.DivideByZero,
                         ManagedExceptionKind.Overflow, ManagedExceptionKind.ArrayTypeMismatch,
                     })
            {
                if (!ruledOut.HasFlag(Enum.Parse<RuledOutExceptions>(kind.ToString()))) continue;
                expected.AddRange([
                    WasmOpcodes.LocalGet, 0, constant, (byte)RuntimeExceptionGetters.Tag(kind), equal,
                    WasmOpcodes.If, WasmOpcodes.EmptyBlockType, WasmOpcodes.Unreachable, WasmOpcodes.End]);
            }
            expected.AddRange([WasmOpcodes.LocalGet, 0, WasmOpcodes.Call, 9, WasmOpcodes.End]);
            Assert.Equal(expected, function.Body);
        }
    }

    [Theory]
    [InlineData((int)RuledOutExceptions.NullReference, 20)]
    [InlineData((int)RuledOutExceptions.All, 50)]
    public void ASetsIndexIsItsFunctionsPlace(int ruledOut, int index) =>
        Assert.Equal(index, (NoFunctions with { FirstRuledOutThrow = OptionalFunctionIndex.At(20) })
            .GetRuledOutThrow((RuledOutExceptions)ruledOut).Value);

    [Theory]
    [InlineData((int)RuledOutExceptions.None)]
    [InlineData((int)RuledOutExceptions.All + 1)]
    public void NoOtherValueHasAFunction(int ruledOut) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => (NoFunctions with { FirstRuledOutThrow = OptionalFunctionIndex.At(20) })
            .GetRuledOutThrow((RuledOutExceptions)ruledOut));

    [Fact]
    public void NeedsItsInputs()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        Assert.Throws<ArgumentNullException>(() => new RuledOutThrowFunctionAppender(null!, layouts));
        Assert.Throws<ArgumentNullException>(() => new RuledOutThrowFunctionAppender(new GeneratedFunctionWriterFactory(), null!));
        Assert.Throws<ArgumentNullException>(() => Appender(WasmTarget.Wasm32).Append(null!, NoFunctions));
        Assert.Throws<ArgumentNullException>(() => Appender(WasmTarget.Wasm32).Append([], null!));
    }

    private static List<WasmFunctionDefinition> Append(WasmTarget target)
    {
        var functions = new List<WasmFunctionDefinition>();
        Appender(target).Append(functions, NoFunctions with
        {
            ManagedThrowFunctionIndex = OptionalFunctionIndex.At(9),
            FirstRuledOutThrow = OptionalFunctionIndex.At(20),
        });
        return functions;
    }

    private static RuledOutThrowFunctionAppender Appender(WasmTarget target) =>
        new(new GeneratedFunctionWriterFactory(), new RecordingLayoutProvider(WasmTargetLayout.For(target)));
}
