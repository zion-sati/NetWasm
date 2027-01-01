// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class TypeListCaseFinderTests
{
    // They list the members that code asks for by name, which no type brings by itself.
    private static readonly RuntimeIntrinsic[] OfOtherTypes =
    [
        RuntimeIntrinsic.MemberExecuteMethod, RuntimeIntrinsic.MemberReadField, RuntimeIntrinsic.MemberWriteField,
    ];

    // An intrinsic that lists types and is new here needs a reason, or a place in the list above.
    [Fact]
    public void EveryListHasAReasonOrIsOfOtherTypes() =>
        Assert.Equal(TypeListingMethodFinder.Listing.Order(), OfOtherTypes.Concat(TypeListCaseFinder.Reasons.Keys).Order());

    [Fact]
    public void OnlyACallOfAnIntrinsicThatListsTypesHasThem()
    {
        var (finder, sites) = (new TypeListCaseFinder(new KnownAt(-1)), TypeCaseFixtures.Sites());
        var calls = Body(CilOperation.Call);

        Assert.All(TypeListCaseFinder.Reasons, list => Assert.Equal([.. list.Value.Concat(list.Value).Select(reason => new TypeCase(reason, null, calls.Method))], finder.Find([calls, calls], sites, TypeCaseFixtures.With(new Only(list.Key)))));
        Assert.Equal([new(UnitTypeCaseReason.StaticConstructors, null, calls.Method)], finder.Find([Body(CilOperation.CallVirtual)], sites, TypeCaseFixtures.With(new Only(RuntimeIntrinsic.RunClassConstructor))));
        Assert.Empty(finder.Find([calls], sites, TypeCaseFixtures.With(new Only(RuntimeIntrinsic.MemberReadField))));
        Assert.Empty(finder.Find([calls], sites, TypeCaseFixtures.NoIntrinsics));
        Assert.Empty(finder.Find([Body(CilOperation.LoadFunction)], sites, TypeCaseFixtures.With(new Only(RuntimeIntrinsic.RunClassConstructor))));
        // Another assembly's method may have the token of one.
        Assert.Empty(finder.Find([TypeCaseFixtures.Body(CilOperation.Call)], sites, TypeCaseFixtures.With(new Only(RuntimeIntrinsic.RunClassConstructor))));
        Assert.Throws<ArgumentNullException>("methods", () => finder.Find(null!, sites, TypeCaseFixtures.NoIntrinsics));
        Assert.Throws<ArgumentNullException>("metadata", () => finder.Find([calls], sites, null!));
    }

    [Fact]
    public void DynamicInvokeListsTheEnumsBesideTheDelegates() =>
        Assert.Equal([UnitTypeCaseReason.DelegateTypes, UnitTypeCaseReason.EnumTypes], TypeListCaseFinder.Reasons[RuntimeIntrinsic.DelegateDynamicInvoke]);

    [Fact]
    public void ACallOnAValueOfAKnownTypeListsNone()
    {
        var method = Body(CilOperation.Call, new CilInstruction(0, 1, CilOperation.Call, Listing));

        Assert.Equal([new(UnitTypeCaseReason.EnumTypes, null, method.Method)], Find(RuntimeIntrinsic.EnumCompareTo));
        // The table of the enum it names has the names.
        Assert.Equal([new(UnitTypeCaseReason.EnumTypes, null, method.Method), new(UnitTypeCaseReason.EnumTables, null, method.Method), new(UnitTypeCaseReason.NamedEnumText, null, method.Method) { Enum = Kind.Key }],
            Find(RuntimeIntrinsic.EnumToString));
        Assert.Equal(Find(RuntimeIntrinsic.EnumToString), Find(RuntimeIntrinsic.EnumFormat));
        Assert.Throws<ArgumentNullException>("receivers", static () => new TypeListCaseFinder(null!));

        IEnumerable<TypeCase> Find(RuntimeIntrinsic called) => new TypeListCaseFinder(new KnownAt(1)).Find([method], TypeCaseFixtures.Sites(), EditedMethodFixtures.Metadata(intrinsics: new Only(called), definitions: new Kinds()));
    }

    // Only code that reads the names and values of an enum is written again when it gets another member.
    [Fact]
    public void TheCallsThatReadATableAreThoseThatNeedOne()
    {
        var requirements = new EnumMetadataRequirementClassifier();
        var asking = TypeListCaseFinder.Reasons.Where(static list => list.Value.Contains(UnitTypeCaseReason.EnumTypes) && list.Key != RuntimeIntrinsic.DelegateDynamicInvoke);

        Assert.All(asking, list => Assert.Equal(requirements.Classify(list.Key, hasClosedEnum: true, "") != EnumMetadataPayload.None, list.Value.Contains(UnitTypeCaseReason.EnumTables)));
        Assert.Equal(7, TypeListCaseFinder.Reasons.Count(static list => list.Value.Contains(UnitTypeCaseReason.EnumTables)));
    }

    private static readonly CilOperand Listing = new CilOperand.Entity(new(new(CoreLibrary.Name), 0x06000009));

    private static ManagedMethodBody Body(CilOperation operation, params CilInstruction[] before)
    {
        var method = TypeCaseFixtures.Instance(1);
        CilInstruction[] all = [.. before, new(0, 1, operation, Listing), new(0, 1, CilOperation.Return, new CilOperand.None())];
        return ValidationTestData.ManagedMethodBody([.. all.Select(static (instruction, at) => instruction with { Offset = at, NextOffset = at + 1 })], method.Definition, method);
    }

    private static readonly TypeDefinitionModel Kind = new(new(new("App"), 0x02000007), "", "Kind", true, [], []);

    private sealed class KnownAt(int known) : IKnownReceiverReader
    {
        public CliTypeIdentity? Read(ImmutableArray<CilInstruction> instructions, int call) => call == known ? CliTypeIdentity.Named(new("App"), "", "Kind", true) : null;
    }

    private sealed class Kinds : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => identity.FullName == "Kind" ? Kind : throw new InvalidOperationException(identity.CanonicalName);
    }

    private sealed class Only(RuntimeIntrinsic called) : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = called;
            return true;
        }
    }
}
