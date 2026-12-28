// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.Json;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// MuslSingleTrigonometry computes, while compiling, what the runtime's C library (musl, as the pinned Emscripten
// builds it) returns for sinf, cosf and tanf, so that a call of a constant can become its value. Any difference is a
// miscompile. MuslSingleTrigonometryEveryFloatTests checks every float the compiler folds, these the ones at each edge.
public sealed class MuslSingleTrigonometryTests
{
    private static readonly MuslSingleTrigonometry Trigonometry = new();

    // An input's bits and the bits the C library's sinf, cosf and tanf return for it (the oracle libm, Emscripten
    // 6.0.7): zeros and subnormals, one ulp either side of each range the functions test (2^-12, pi/4, 3pi/4, 5pi/4,
    // 7pi/4 and 9pi/4), arguments __rem_pio2f reduces, and the last float below LargeReductionBits; both signs.
    [Theory]
    [InlineData(0x00000000u, 0x00000000u, 0x3f800000u, 0x00000000u)]
    [InlineData(0x80000000u, 0x80000000u, 0x3f800000u, 0x80000000u)]
    [InlineData(0x00000001u, 0x00000001u, 0x3f800000u, 0x00000001u)]
    [InlineData(0x80000001u, 0x80000001u, 0x3f800000u, 0x80000001u)]
    [InlineData(0x00800000u, 0x00800000u, 0x3f800000u, 0x00800000u)]
    [InlineData(0x80800000u, 0x80800000u, 0x3f800000u, 0x80800000u)]
    [InlineData(0x397fffffu, 0x397fffffu, 0x3f800000u, 0x397fffffu)]
    [InlineData(0xb97fffffu, 0xb97fffffu, 0x3f800000u, 0xb97fffffu)]
    [InlineData(0x39800000u, 0x39800000u, 0x3f800000u, 0x39800000u)]
    [InlineData(0xb9800000u, 0xb9800000u, 0x3f800000u, 0xb9800000u)]
    [InlineData(0x3e800000u, 0x3e7d5777u, 0x3f780aa5u, 0x3e82bc2du)]
    [InlineData(0xbe800000u, 0xbe7d5777u, 0x3f780aa5u, 0xbe82bc2du)]
    [InlineData(0x3f000000u, 0x3ef57744u, 0x3f60a940u, 0x3f0bda7bu)]
    [InlineData(0xbf000000u, 0xbef57744u, 0x3f60a940u, 0xbf0bda7bu)]
    [InlineData(0x3f490fdau, 0x3f3504f3u, 0x3f3504f4u, 0x3f7ffffeu)]
    [InlineData(0xbf490fdau, 0xbf3504f3u, 0x3f3504f4u, 0xbf7ffffeu)]
    [InlineData(0x3f490fdbu, 0x3f3504f3u, 0x3f3504f3u, 0x3f800000u)]
    [InlineData(0xbf490fdbu, 0xbf3504f3u, 0x3f3504f3u, 0xbf800000u)]
    [InlineData(0x4016cbe3u, 0x3f3504f6u, 0xbf3504f0u, 0xbf800004u)]
    [InlineData(0xc016cbe3u, 0xbf3504f6u, 0xbf3504f0u, 0x3f800004u)]
    [InlineData(0x4016cbe4u, 0x3f3504f3u, 0xbf3504f3u, 0xbf800000u)]
    [InlineData(0xc016cbe4u, 0xbf3504f3u, 0xbf3504f3u, 0x3f800000u)]
    [InlineData(0x407b53d1u, 0xbf3504f2u, 0xbf3504f4u, 0x3f7ffffdu)]
    [InlineData(0xc07b53d1u, 0x3f3504f2u, 0xbf3504f4u, 0xbf7ffffdu)]
    [InlineData(0x407b53d2u, 0xbf3504f5u, 0xbf3504f1u, 0x3f800003u)]
    [InlineData(0xc07b53d2u, 0x3f3504f5u, 0xbf3504f1u, 0xbf800003u)]
    [InlineData(0x40afeddfu, 0xbf3504f5u, 0x3f3504f1u, 0xbf800003u)]
    [InlineData(0xc0afeddfu, 0x3f3504f5u, 0x3f3504f1u, 0x3f800003u)]
    [InlineData(0x40afede0u, 0xbf3504efu, 0x3f3504f7u, 0xbf7ffff5u)]
    [InlineData(0xc0afede0u, 0x3f3504efu, 0x3f3504f7u, 0x3f7ffff5u)]
    [InlineData(0x40e231d5u, 0x3f3504eeu, 0x3f3504f9u, 0x3f7ffff0u)]
    [InlineData(0xc0e231d5u, 0xbf3504eeu, 0x3f3504f9u, 0xbf7ffff0u)]
    [InlineData(0x40e231d6u, 0x3f3504f3u, 0x3f3504f3u, 0x3f800000u)]
    [InlineData(0xc0e231d6u, 0xbf3504f3u, 0x3f3504f3u, 0xbf800000u)]
    [InlineData(0x42c80000u, 0xbf01a12eu, 0x3f5cc0eeu, 0xbf1653a7u)]
    [InlineData(0xc2c80000u, 0x3f01a12eu, 0x3f5cc0eeu, 0x3f1653a7u)]
    [InlineData(0x49742400u, 0xbeb33259u, 0x3f6fcefdu, 0xbebf4bb5u)]
    [InlineData(0xc9742400u, 0x3eb33259u, 0x3f6fcefdu, 0x3ebf4bb5u)]
    [InlineData(0x4dc90fdau, 0xbf7cf804u, 0x3e1d1cf0u, 0xc0ce17fdu)]
    [InlineData(0xcdc90fdau, 0x3f7cf804u, 0x3e1d1cf0u, 0x40ce17fdu)]
    public void EachFunctionGivesTheCLibrarysBits(uint input, uint sin, uint cos, uint tan)
    {
        var x = BitConverter.UInt32BitsToSingle(input);
        Assert.Equal(sin, Bits(SingleTrigonometricFunction.Sin, x));
        Assert.Equal(cos, Bits(SingleTrigonometricFunction.Cos, x));
        Assert.Equal(tan, Bits(SingleTrigonometricFunction.Tan, x));
    }

    // From LargeReductionBits up, __rem_pio2f calls __rem_pio2_large, which is not ported, and an infinity or a NaN
    // gives NaN: none folds.
    [Theory]
    [InlineData(0x4dc90fdbu)]
    [InlineData(0xcdc90fdbu)]
    [InlineData(0x7f7fffffu)]
    [InlineData(0x7f800000u)]
    [InlineData(0xff800000u)]
    [InlineData(0x7fc00000u)]
    [InlineData(0xffc00001u)]
    public void LargeAndNonFiniteArgumentsHaveNoValue(uint input)
    {
        foreach (var function in Enum.GetValues<SingleTrigonometricFunction>())
        {
            Assert.Null(Trigonometry.Evaluate(function, BitConverter.UInt32BitsToSingle(input)));
        }
    }

    [Fact]
    public void AnUnknownFunctionThrows() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Trigonometry.Evaluate((SingleTrigonometricFunction)3, 1f));

    // musl's __rem_pio2f moves n by one when the remainder falls outside [-pi/4, pi/4] ("Matters with directed
    // rounding"), and the port leaves that out. In round to nearest, the only mode .NET and WebAssembly have, every
    // float from pi/4 to LargeReductionBits in magnitude, both signs, reduces into the range: none needs it.
    [Fact]
    public void NoArgumentNeedsTheDirectedRoundingCorrection()
    {
        const uint First = 0x3f490fdb; // pi/4 rounded up to a float: musl's sinf, cosf and tanf reduce above it
        var pio4 = BitConverter.Int64BitsToDouble(0x3fe921fb60000000); // __rem_pio2f's pio4, 0x1.921fb6p-1
        const int Chunk = 1 << 20;
        var chunks = (int)((MuslSingleTrigonometry.LargeReductionBits - First + Chunk - 1) / Chunk);
        long reduced = 0, outside = 0;
        Parallel.For(0, 2 * chunks, job =>
        {
            var sign = job >= chunks ? 0x80000000u : 0u;
            var start = First + (uint)(job % chunks) * Chunk;
            var end = Math.Min(start + Chunk, MuslSingleTrigonometry.LargeReductionBits);
            long count = 0, wrong = 0;
            for (var magnitude = start; magnitude < end; magnitude++)
            {
                MuslSingleTrigonometry.RemPio2f(BitConverter.UInt32BitsToSingle(magnitude | sign), out var y);
                count++;
                if (y < -pio4 || y > pio4) wrong++;
            }
            Interlocked.Add(ref reduced, count);
            Interlocked.Add(ref outside, wrong);
        });
        Assert.Equal(486_539_264, reduced);
        Assert.Equal(0, outside);
    }

    // The port carries musl's constants bit for bit, as the digest script reads them from the musl sources in the pinned
    // Emscripten's sysroot. The digests alone cannot show this: a coefficient a bit or two off can leave every float
    // result the same.
    [Fact]
    public void EachConstantHasMuslsBits()
    {
        var port = new Dictionary<string, double>
        {
            ["S1"] = MuslSingleTrigonometry.S1,
            ["S2"] = MuslSingleTrigonometry.S2,
            ["S3"] = MuslSingleTrigonometry.S3,
            ["S4"] = MuslSingleTrigonometry.S4,
            ["C0"] = MuslSingleTrigonometry.C0,
            ["C1"] = MuslSingleTrigonometry.C1,
            ["C2"] = MuslSingleTrigonometry.C2,
            ["C3"] = MuslSingleTrigonometry.C3,
            ["T0"] = MuslSingleTrigonometry.T0,
            ["T1"] = MuslSingleTrigonometry.T1,
            ["T2"] = MuslSingleTrigonometry.T2,
            ["T3"] = MuslSingleTrigonometry.T3,
            ["T4"] = MuslSingleTrigonometry.T4,
            ["T5"] = MuslSingleTrigonometry.T5,
            ["OnePio2"] = MuslSingleTrigonometry.OnePio2,
            ["TwoPio2"] = MuslSingleTrigonometry.TwoPio2,
            ["ThreePio2"] = MuslSingleTrigonometry.ThreePio2,
            ["FourPio2"] = MuslSingleTrigonometry.FourPio2,
            ["InvPio2"] = MuslSingleTrigonometry.InvPio2,
            ["Pio2_1"] = MuslSingleTrigonometry.Pio2_1,
            ["Pio2_1t"] = MuslSingleTrigonometry.Pio2_1t,
            ["ToInt"] = MuslSingleTrigonometry.ToInt,
        };
        var musl = SingleTrigonometryDigests.Read().GetProperty("constants").EnumerateObject()
            .ToDictionary(static constant => constant.Name, static constant => constant.Value.GetString()!);
        Assert.Equal(musl.Keys.Order(StringComparer.Ordinal), port.Keys.Order(StringComparer.Ordinal));
        foreach (var (name, value) in port)
        {
            var bits = $"0x{BitConverter.DoubleToInt64Bits(value):x16}";
            Assert.True(bits == musl[name], $"{name} is {bits}; musl's is {musl[name]}.");
        }
    }

    // The digests come from the C library of eng/toolchain.json's Emscripten, through the oracle libm built from it;
    // moving the pin means rebuilding both (eng/build-oracle-libm.sh, then the digests) and checking the port again.
    [Fact]
    public void TheDigestsComeFromThePinnedEmscripten()
    {
        var root = TestAssets.FindRepositoryRoot();
        using var toolchain = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "eng", "toolchain.json")));
        using var oracle = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(root, "tests", "NetWasm.Compiler.Tests", "Correctness", "oracle-libm.json")));
        var pinned = toolchain.RootElement.GetProperty("emscripten").GetString();
        Assert.Equal(pinned, oracle.RootElement.GetProperty("emscripten").GetString());
        Assert.Equal(pinned, SingleTrigonometryDigests.Read().GetProperty("emscripten").GetString());
    }

    private static uint Bits(SingleTrigonometricFunction function, float x) =>
        BitConverter.SingleToUInt32Bits(Trigonometry.Evaluate(function, x) ?? throw new InvalidOperationException(
            $"No value for {function} of 0x{BitConverter.SingleToUInt32Bits(x):x8}."));
}
