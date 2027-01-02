// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.StructComparisons;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.StructComparisons;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using Xunit;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EnumCallItemReaderTests
{
    private static readonly CliTypeIdentity Added = CliTypeIdentity.Named(App, "", "Added", true), Had = CliTypeIdentity.Named(App, "", "Had", true);
    private static readonly MethodInstanceModel Text = OfEnum(0x06000002, []), Slow = OfEnum(0x06000003, []);

    [Fact]
    public void WhatIsAskedOfAnAddedEnumIsHeld()
    {
        var hasher = new ProgramItemHasher();
        var text = Call(Text, Added);
        var analysis = Calling(text, Call(Slow, Added), Call(Method(0x06000002), Added));

        Assert.Equal([hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(text)), hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(analysis.Instructions.Methods[0]))], Read(analysis));
        Assert.Empty(Read(Calling(Call(Text, Had), Call(Text, null))));
        // The method that is called is another matter where it is asked of any enum too.
        Assert.Single(Read(Calling(text, Call(Text, null))));
        Assert.Empty(Read(Calling(text), added: null));
    }

    [Fact]
    public void WhatIsAskedWithAnAddedEnumAsTheArgumentIsHeld()
    {
        Assert.Equal(2, Read(Calling(Call(OfEnum(0x06000002, [Added]), null))).Count());
        Assert.Empty(Read(Calling(Call(OfEnum(0x06000002, [Had]), null), Call(OfEnum(0x06000002, [Added, Had]), null))));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new EnumCallItemReader(new EnumAnswerReader(), new ProgramItemHasher());

        Assert.Throws<ArgumentNullException>("answers", () => new EnumCallItemReader(null!, new ProgramItemHasher()));
        Assert.Throws<ArgumentNullException>("hasher", () => new EnumCallItemReader(new EnumAnswerReader(), null!));
        Assert.Throws<ArgumentNullException>("analysis", () => reader.Read(null!, NoSites, Program(), EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("program", () => reader.Read(Calling(), NoSites, null!, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => reader.Read(Calling(), NoSites, Program(), null!));
    }

    private static IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis) => Read(analysis, Added);

    private static IEnumerable<InputFingerprint> Read(ReachableMethodAnalysis analysis, CliTypeIdentity? added) => new EnumCallItemReader(new EnumAnswerReader(), new ProgramItemHasher())
        .Read(analysis, NoSites, Program() with { AppendedTypes = added is null ? [] : [added] }, EditedMethodFixtures.Metadata(intrinsics: new Intrinsics()));

    private static MethodInstanceModel OfEnum(int token, ImmutableArray<CliTypeIdentity> arguments) =>
        Method(token) with { DeclaringType = CliTypeIdentity.Named(new(CoreLibrary.Name), "System", "Enum", false), MethodArguments = arguments };

    private static ReachableMethodAnalysis Calling(params ManagedCallSite[] calls)
    {
        var analysis = EditedMethodFixtures.Analysis(Method(0x06000001));
        return analysis with
        {
            Instructions = analysis.Instructions with { CallSites = [.. calls], Methods = [.. calls.Select(static call => new ReachabilityMethodReference(CilOperation.CallVirtual, call.Target))] },
        };
    }

    private static ManagedCallSite Call(MethodInstanceModel target, CliTypeIdentity? receiver) => new(default, default, new(target.CanonicalName), target, receiver);

    private sealed class Intrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = RuntimeIntrinsic.EnumToString;
            return method == Text.Definition.Key;
        }
    }
}
