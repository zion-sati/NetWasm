// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

// Every float that MuslSingleTrigonometry folds, both signs, against the C library's own results. That is 2.6 billion inputs for
// each of three functions, minutes on every core, so it runs with the release's tests and not on a pull request.
public sealed class MuslSingleTrigonometryEveryFloatTests
{
    private static readonly MuslSingleTrigonometry Trigonometry = new();

    // single-trigonometry-digests.json holds, block by block, the SHA-256 of what the C library's sinf, cosf, tanf
    // and sincosf return for every float the port computes (eng/build-single-trigonometry-digests.mjs, on wasm32 and
    // wasm64, which agree). The port must give the same bits for each: sinf's and sincosf's sine for Sin, as MathF.Sin
    // and a folded MathF.SinCos take their sine from it, and likewise the cosines.
    [Fact]
    public void EveryArgumentGivesTheCLibrarysBits()
    {
        Assert.True(BitConverter.IsLittleEndian, "The digests hash little-endian words.");
        var digests = SingleTrigonometryDigests.Read();
        Assert.Equal($"0x{MuslSingleTrigonometry.LargeReductionBits:x8}", digests.GetProperty("largeReductionBits").GetString());
        Assert.Equal(2L * MuslSingleTrigonometry.LargeReductionBits, digests.GetProperty("inputs").GetInt64());
        var blockBits = digests.GetProperty("blockBits").GetInt32();
        var blocks = (int)((MuslSingleTrigonometry.LargeReductionBits + (1L << blockBits) - 1) >> blockBits);
        var expected = digests.GetProperty("digests");
        var sources = new[]
        {
            (Function: SingleTrigonometricFunction.Sin, Names: new[] { "sinf", "sincosf.sin" }),
            (Function: SingleTrigonometricFunction.Cos, Names: new[] { "cosf", "sincosf.cos" }),
            (Function: SingleTrigonometricFunction.Tan, Names: new[] { "tanf" }),
        };
        foreach (var name in sources.SelectMany(static source => source.Names))
        {
            Assert.Equal(2 * blocks, expected.GetProperty(name).GetArrayLength());
        }
        var mismatches = new ConcurrentBag<string>();
        Parallel.For(0, 2 * blocks, index =>
        {
            var negative = index >= blocks;
            var block = index % blocks;
            var hashes = HashBlock(block, blockBits, negative);
            foreach (var (function, names) in sources)
            {
                foreach (var name in names)
                {
                    if (expected.GetProperty(name)[index].GetString() != hashes[(int)function])
                    {
                        mismatches.Add($"{name} {(negative ? "negative" : "positive")} block {block}");
                    }
                }
            }
        });
        Assert.Empty(mismatches.Order(StringComparer.Ordinal));
    }

    // The SHA-256 of each function's results over one block of magnitudes, as the digest script hashes them: each
    // result's bits as a little-endian 32-bit word, in ascending order of magnitude.
    private static string[] HashBlock(int block, int blockBits, bool negative)
    {
        const int Chunk = 1 << 16;
        var sign = negative ? 0x80000000u : 0u;
        var first = (uint)Math.Min((long)block << blockBits, MuslSingleTrigonometry.LargeReductionBits);
        var end = (uint)Math.Min((long)(block + 1) << blockBits, MuslSingleTrigonometry.LargeReductionBits);
        var functions = Enum.GetValues<SingleTrigonometricFunction>();
        var hashes = functions.Select(static _ => IncrementalHash.CreateHash(HashAlgorithmName.SHA256)).ToArray();
        var results = functions.Select(static _ => new uint[Chunk]).ToArray();
        try
        {
            for (var start = first; start < end; start += Chunk)
            {
                var count = (int)Math.Min(Chunk, end - start);
                for (var offset = 0; offset < count; offset++)
                {
                    var x = BitConverter.UInt32BitsToSingle((start + (uint)offset) | sign);
                    foreach (var function in functions)
                    {
                        results[(int)function][offset] = Bits(function, x);
                    }
                }
                foreach (var function in functions)
                {
                    hashes[(int)function].AppendData(MemoryMarshal.AsBytes(results[(int)function].AsSpan(0, count)));
                }
            }
            return [.. hashes.Select(static hash => Convert.ToHexStringLower(hash.GetHashAndReset()))];
        }
        finally
        {
            foreach (var hash in hashes) hash.Dispose();
        }
    }

    private static uint Bits(SingleTrigonometricFunction function, float x) =>
        BitConverter.SingleToUInt32Bits(Trigonometry.Evaluate(function, x) ?? throw new InvalidOperationException(
            $"No value for {function} of 0x{BitConverter.SingleToUInt32Bits(x):x8}."));
}
