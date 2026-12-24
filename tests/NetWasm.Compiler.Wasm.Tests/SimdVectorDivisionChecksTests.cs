// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// A zero divisor throws, and so does MinValue / -1 in signed 32-bit and 64-bit lanes; the lanes are checked in order.
public sealed class SimdVectorDivisionChecksTests
{
    // 8-bit and 16-bit lanes divide as int, so only 32-bit and 64-bit signed lanes overflow.
    [Theory]
    [InlineData("I32", false, true)]
    [InlineData("I32", true, false)]
    [InlineData("I64", false, true)]
    [InlineData("I64", true, false)]
    [InlineData("I16", false, false)]
    [InlineData("I8", true, false)]
    public void EachLaneChecksItsDivisorAndSignedWideLanesChecksOverflow(string lane, bool isUnsigned, bool overflows)
    {
        var exceptions = new RecordedExceptions();

        var code = Run(exceptions, lane, isUnsigned, null);

        Assert.Equal(Expected(lane, isUnsigned, overflows, vectorDivisor: true), code);
        Assert.Equal(Kinds(lane, overflows, vectorDivisor: true), exceptions.Kinds);
    }

    // A scalar divisor is checked for zero once, and each lane's dividend against MinValue.
    [Theory]
    [InlineData("I32", false, true, CliValueKind.I4)]
    [InlineData("I32", true, false, CliValueKind.I4)]
    [InlineData("I64", false, true, CliValueKind.I8)]
    [InlineData("I16", false, false, CliValueKind.I4)]
    public void AScalarDivisorIsCheckedForZeroOnce(string lane, bool isUnsigned, bool overflows, CliValueKind kind)
    {
        var exceptions = new RecordedExceptions();

        var code = Run(exceptions, lane, isUnsigned, Scalar(kind));

        Assert.Equal(Expected(lane, isUnsigned, overflows, vectorDivisor: false), code);
        Assert.Equal(Kinds(lane, overflows, vectorDivisor: false), exceptions.Kinds);
    }

    private static string Run(RecordedExceptions exceptions, string lane, bool isUnsigned, CliTypeIdentity? divisor) =>
        Emit(_ => new CheckEmitter(new SimdVectorDivisionChecks(exceptions), new SimdLane(Shape(lane), isUnsigned)),
            RuntimeIntrinsic.SimdDivide, 2, true, Lanes(Shape(lane), isUnsigned), null, divisor);

    // The exceptions in the order the checks throw them: per lane, zero and then overflow.
    private static List<ManagedExceptionKind> Kinds(string lane, bool overflows, bool vectorDivisor)
    {
        List<ManagedExceptionKind> kinds = [];
        for (var index = 0; index < Count(lane); index++)
        {
            if (index == 0 || vectorDivisor)
            {
                kinds.Add(ManagedExceptionKind.DivideByZero);
            }
            if (overflows)
            {
                kinds.Add(ManagedExceptionKind.Overflow);
            }
        }
        return kinds;
    }

    private static string Expected(string lane, bool isUnsigned, bool overflows, bool vectorDivisor)
    {
        var wide = lane == "I64";
        var parts = new List<string>();
        for (var index = 0; index < Count(lane); index++)
        {
            var divisor = vectorDivisor ? Lane(1, lane, isUnsigned, index) : "get 1";
            if (index == 0 || vectorDivisor)
            {
                parts.Add($"{divisor},op {(wide ? "50" : "45")},op 4,op b");
            }
            if (overflows)
            {
                parts.Add($"{Lane(0, lane, isUnsigned, index)},{(wide ? "op 42 " + long.MinValue : "op 41 " + int.MinValue)}," +
                    $"op {(wide ? "51" : "46")},{divisor},op {(wide ? "42" : "41")} -1,op {(wide ? "51" : "46")},op 71,op 4,op b");
            }
        }
        return string.Join(',', parts);
    }

    private sealed class CheckEmitter(ISimdVectorDivisionChecks checks, SimdLane lane) : IRuntimeIntrinsicEmitter
    {
        public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code) =>
            checks.Check(request, code, lane);
    }
}
