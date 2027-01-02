// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes.Planning;
using static NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning.PlanningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.CallLifetimes.Planning;

// The locals the plan may preserve across a call: floating point and long locals whose address nothing takes, in a body
// with no protected region left in it.
public sealed class ScalarCandidateFinderTests
{
    private readonly ScalarCandidateFinder _finder = new();

    [Theory]
    [InlineData(CliValueKind.F4)]
    [InlineData(CliValueKind.F8)]
    [InlineData(CliValueKind.I8)]
    public void AFloatingPointOrLongLocalIsACandidate(CliValueKind kind) =>
        Assert.Equal([0], _finder.Find(Header([kind], At(0, CilOperation.Return)), ScalarCallPreservationPolicy.Conservative).Order());

    [Theory]
    [InlineData(CliValueKind.I4)]
    [InlineData(CliValueKind.NativeInt)]
    [InlineData(CliValueKind.ManagedReference)]
    [InlineData(CliValueKind.ValueType)]
    [InlineData(CliValueKind.ManagedAddress)]
    [InlineData(CliValueKind.V128)]
    public void AnyOtherLocalKeepsItsExactLifetime(CliValueKind kind) =>
        Assert.Empty(_finder.Find(Header([kind], At(0, CilOperation.Return)), ScalarCallPreservationPolicy.Conservative));

    [Fact]
    public void OnlyTheQualifyingLocalsOfSeveralAreCandidates() =>
        Assert.Equal([1, 2, 4], _finder.Find(Header(
            [CliValueKind.I4, CliValueKind.F8, CliValueKind.I8, CliValueKind.ManagedReference, CliValueKind.F4],
            At(0, CilOperation.Return)), ScalarCallPreservationPolicy.Conservative).Order());

    // No floating-point register keeps its value across a call, and some integer registers do.
    [Fact]
    public void TheFloatingPointPolicyNamesNoLong() =>
        Assert.Equal([1, 3], _finder.Find(Header(
            [CliValueKind.I8, CliValueKind.F8, CliValueKind.I4, CliValueKind.F4],
            At(0, CilOperation.Return)), ScalarCallPreservationPolicy.FloatingPoint).Order());

    [Fact]
    public void ALocalWhoseAddressIsTakenIsNotACandidate() =>
        Assert.Equal([0, 2], _finder.Find(Header([CliValueKind.F8, CliValueKind.F8, CliValueKind.I8],
            At(0, CilOperation.LoadLocalAddress, new CilOperand.Index(1)), At(1, CilOperation.Return)), ScalarCallPreservationPolicy.Conservative).Order());

    [Theory]
    [InlineData(CilOperation.Leave)]
    [InlineData(CilOperation.EndFinally)]
    [InlineData(CilOperation.EndFilter)]
    [InlineData(CilOperation.Rethrow)]
    public void ARegionsLeftoverInstructionKeepsEveryLifetimeExact(CilOperation operation) =>
        Assert.Empty(_finder.Find(Header([CliValueKind.F8], At(0, operation), At(1, CilOperation.Return)), ScalarCallPreservationPolicy.Conservative));

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, ScalarCallPreservationPolicy.Conservative));
}
