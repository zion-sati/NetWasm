// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

// A call of an intrinsic whose code is a few instructions in its place, which need no function and nothing of the runtime.
internal sealed class InlinedCallItemReader(ICalledMethodReader calls) : IHeldItemReader
{
    private static readonly FrozenSet<RuntimeIntrinsic> Inlined = new[]
    {
        RuntimeIntrinsic.StringLength, RuntimeIntrinsic.StringCharacterAt, RuntimeIntrinsic.StringGetRawDataReference,
        RuntimeIntrinsic.ArrayNativeLength, RuntimeIntrinsic.IsReferenceOrContainsReferences,
        RuntimeIntrinsic.UnsafeAdd, RuntimeIntrinsic.UnsafeAs, RuntimeIntrinsic.UnsafeAsRef, RuntimeIntrinsic.UnsafeAsRefManaged,
        RuntimeIntrinsic.UnsafeNullRef, RuntimeIntrinsic.UnsafeSizeOf, RuntimeIntrinsic.UnsafeByteOffset,
        RuntimeIntrinsic.UnsafeAddByteOffset, RuntimeIntrinsic.UnsafeObjectAs, RuntimeIntrinsic.UnsafeIsAddressGreaterThan,
        RuntimeIntrinsic.UnsafeUnbox, RuntimeIntrinsic.GetArrayDataReference, RuntimeIntrinsic.IsKnownConstant, RuntimeIntrinsic.NativeIntegerSize,
        // Its allocator is one of those that a build which takes edits always has (RuntimeImportSelector).
        RuntimeIntrinsic.AllocateUninitializedArray,
        RuntimeIntrinsic.SingleToInt32Bits, RuntimeIntrinsic.Int32BitsToSingle, RuntimeIntrinsic.DoubleToInt64Bits, RuntimeIntrinsic.Int64BitsToDouble,
        RuntimeIntrinsic.FloatingAbsolute, RuntimeIntrinsic.FloatingCeiling, RuntimeIntrinsic.FloatingFloor, RuntimeIntrinsic.FloatingTruncate,
        RuntimeIntrinsic.FloatingRound, RuntimeIntrinsic.FloatingSquareRoot, RuntimeIntrinsic.FloatingCopySign, RuntimeIntrinsic.FloatingMaximum,
        RuntimeIntrinsic.FloatingMinimum, RuntimeIntrinsic.IntegerLeadingZeroCount, RuntimeIntrinsic.IntegerLog2,
        RuntimeIntrinsic.IntegerPopulationCount, RuntimeIntrinsic.IntegerTrailingZeroCount, RuntimeIntrinsic.IntegerRotateLeft,
        RuntimeIntrinsic.IntegerRotateRight, RuntimeIntrinsic.IntegerDivRem,
    }.ToFrozenSet();

    private readonly ICalledMethodReader _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, AnalyzedSites sites, UnitProgramFacts program,
        ProgramMetadataServices metadata)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(metadata);
        return _calls.Read(analysis, sites, metadata).GroupBy(static call => call.Item)
            .Where(item => item.All(call => metadata.Intrinsics.TryGetIntrinsic(call.Method.Key, out var intrinsic) && Inlined.Contains(intrinsic)))
            .Select(static item => item.Key);
    }
}
