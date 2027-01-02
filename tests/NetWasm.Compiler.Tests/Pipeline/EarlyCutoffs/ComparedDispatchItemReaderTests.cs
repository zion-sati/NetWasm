// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ComparedDispatchItemReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001), Declared = Method(0x06000002, isVirtual: true), Compares = Method(0x06000003, isVirtual: true),
        Kept = Method(0x06000004, isVirtual: true), Missing = Method(0x06000005, isVirtual: true);
    private static readonly MethodInstanceModel Constructed = EditedMethodFixtures.Method(0x06000006, isVirtual: true) with
    {
        DeclaringType = CliTypeIdentity.GenericInstantiation(CliTypeIdentity.Named(new("App"), "", "Each`1", false), [CliTypeIdentity.FromStackKind(CliValueKind.I4)]),
    };
    private static readonly MethodInstanceModel OfEnum = Method(0x06000007, isVirtual: true) with { DeclaringType = CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Enum", false) };
    private static readonly ManagedCallSite Site = new(new(new(Caller.CanonicalName), 3), ManagedCallOperation.Virtual, new(Declared.CanonicalName), Declared, null);

    [Fact]
    public void ACallThatStructsAnswerIsHeldAsTheDispatchAndTheCall()
    {
        var hasher = new ProgramItemHasher();
        Assert.Equal([hasher.Hash(ProgramItemKinds.Dispatches, $"{(int)CilOperation.CallVirtual}:{Declared.CanonicalName}:"), hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(Site))],
            Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Compares, Kept));
        Assert.Equal(2, Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Compares).Length);
        Assert.Equal(2, Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Compares, Constructed).Length);
        // What enums answer has no function either, whether or not structs answer too.
        Assert.Equal(2, Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, OfEnum, Compares, Kept).Length);
        Assert.Equal(2, Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, OfEnum, Kept).Length);
    }

    [Fact]
    public void WhatAProgramWithoutTheCallOrTheMethodLacksIsNot()
    {
        // Every answer has a function or none does (CalledFunctionItemReader).
        Assert.Empty(Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Kept));
        Assert.Empty(Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Compares, Missing));
        Assert.Empty(Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Compares, Method(Constructed.Definition.Key.MetadataToken, isVirtual: true)));
        // The program's calls share a function, or are of another method, or it has none.
        Assert.Empty(Read(Declared, UnitTypeCaseReason.SharedVirtualCall, CilOperation.CallVirtual, Compares));
        Assert.Empty(Read(Kept, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Compares));
        Assert.Empty(Read(null, UnitTypeCaseReason.VirtualCall, CilOperation.CallVirtual, Compares));
        // The address of the method needs a place in the table too.
        Assert.Empty(Read(Declared, UnitTypeCaseReason.VirtualCall, CilOperation.LoadVirtualFunction, Compares));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new ComparedDispatchItemReader(new Comparisons(), new EnumAnswerReader(), new ProgramItemHasher());
        Assert.Throws<ArgumentNullException>("comparisons", () => new ComparedDispatchItemReader(null!, new EnumAnswerReader(), new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("enums", () => new ComparedDispatchItemReader(new Comparisons(), null!, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new ComparedDispatchItemReader(new Comparisons(), new EnumAnswerReader(), null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("sites", () => reader.Read(EditedMethodFixtures.Analysis(Caller), null!, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(EditedMethodFixtures.Analysis(Caller), NoSites, Program(), null!));
    }

    private static NetWasm.Compiler.Metadata.Inputs.InputFingerprint[] Read(MethodInstanceModel? inPlace, UnitTypeCaseReason reason, CilOperation operation, params MethodInstanceModel[] answers)
    {
        var analysis = EditedMethodFixtures.Analysis(Caller);
        return
        [
            .. new ComparedDispatchItemReader(new Comparisons(), new EnumAnswerReader(), new ProgramItemHasher()).Read(
                analysis with
                {
                    Instructions = analysis.Instructions with { Dispatches = [new("site", new(Caller.CanonicalName, 3, Declared, operation))], CallSites = [Site] },
                },
                NoSites with
                {
                    DispatchCallSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty.Add("site",
                        new(Caller.CanonicalName, 3, Declared, [.. answers.Select(static method => new DispatchTargetModel(method.DeclaringType, method))])),
                },
                Program(Kept, Constructed) with
                {
                    TypeCases = [new(reason, inPlace is null ? null : new(inPlace.Definition.Key, inPlace.DeclaringType, [], inPlace.Definition.Signature), [])],
                }, EditedMethodFixtures.Metadata(intrinsics: new Intrinsics())),
        ];
    }

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.EnumEquals;
            return method == OfEnum.Definition.Key;
        }
    }

    private sealed class Comparisons : IStructComparisonResolverFactory, IStructComparisonResolver
    {
        public IStructComparisonResolver Create(IRuntimeIntrinsicRegistry intrinsics) => this;

        public StructComparison? Resolve(MethodInstanceModel method) => method == Compares ? StructComparison.Equality : null;
    }
}
