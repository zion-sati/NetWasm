// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class TypeListCaseFinderTests
{
    // These list enums, arrays and other instantiations, delegates and the members that reflection was seen to ask for. An edit
    // that adds one of them is compiled whole.
    private static readonly RuntimeIntrinsic[] OfOtherTypes =
    [
        RuntimeIntrinsic.ArrayPrimitiveElementType, RuntimeIntrinsic.ArrayGetValue, RuntimeIntrinsic.ArraySetValue, RuntimeIntrinsic.ArrayCreateInstance,
        RuntimeIntrinsic.ArrayCreateRectangularInstance, RuntimeIntrinsic.ArrayCreateBoundedInstance, RuntimeIntrinsic.ArrayCreateSharedInstance,
        RuntimeIntrinsic.DelegateClone, RuntimeIntrinsic.DelegateDynamicInvoke, RuntimeIntrinsic.ObjectArrayDelegateAdapterCreate,
        RuntimeIntrinsic.MemberExecuteMethod, RuntimeIntrinsic.MemberReadField, RuntimeIntrinsic.MemberWriteField, RuntimeIntrinsic.NullableGetUnderlyingType,
        RuntimeIntrinsic.EnumEquals, RuntimeIntrinsic.EnumGetHashCode, RuntimeIntrinsic.EnumCompareTo, RuntimeIntrinsic.EnumGetTypeCode,
        RuntimeIntrinsic.EnumHasFlag, RuntimeIntrinsic.EnumGetNames, RuntimeIntrinsic.EnumGetName, RuntimeIntrinsic.EnumGetValues,
        RuntimeIntrinsic.EnumIsDefined, RuntimeIntrinsic.EnumGetMetadata, RuntimeIntrinsic.EnumGetUnderlyingType, RuntimeIntrinsic.EnumToString,
        RuntimeIntrinsic.EnumFormat, RuntimeIntrinsic.EnumToObject, RuntimeIntrinsic.EnumConvert, RuntimeIntrinsic.UnsafeUnbox,
    ];

    // An intrinsic that lists types and is new here needs a reason, or a place in the list above.
    [Fact]
    public void EveryListHasAReasonOrIsOfOtherTypes() =>
        Assert.Equal(TypeListingMethodFinder.Listing.Order(), OfOtherTypes.Concat(TypeListCaseFinder.Reasons.Keys).Order());

    [Fact]
    public void OnlyACallOfAnIntrinsicThatListsTypesHasThem()
    {
        var (finder, sites) = (new TypeListCaseFinder(), TypeCaseFixtures.Sites());
        var calls = Body(CilOperation.Call);

        Assert.All(TypeListCaseFinder.Reasons, list => Assert.Equal([new(list.Value, null, calls.Method), new(list.Value, null, calls.Method)], finder.Find([calls, calls], sites, new Only(list.Key))));
        Assert.Equal([new(UnitTypeCaseReason.StaticConstructors, null, calls.Method)], finder.Find([Body(CilOperation.CallVirtual)], sites, new Only(RuntimeIntrinsic.RunClassConstructor)));
        Assert.Empty(finder.Find([calls], sites, new Only(RuntimeIntrinsic.EnumFormat)));
        Assert.Empty(finder.Find([calls], sites, NoRuntimeIntrinsics.Instance));
        Assert.Empty(finder.Find([Body(CilOperation.LoadFunction)], sites, new Only(RuntimeIntrinsic.RunClassConstructor)));
        // Another assembly's method may have the token of one.
        Assert.Empty(finder.Find([TypeCaseFixtures.Body(CilOperation.Call)], sites, new Only(RuntimeIntrinsic.RunClassConstructor)));
        Assert.Throws<ArgumentNullException>("methods", () => finder.Find(null!, sites, NoRuntimeIntrinsics.Instance));
        Assert.Throws<ArgumentNullException>("intrinsics", () => finder.Find([calls], sites, null!));
    }

    private static ManagedMethodBody Body(CilOperation operation)
    {
        var method = TypeCaseFixtures.Instance(1);
        return ValidationTestData.ManagedMethodBody([new(0, 1, operation, new CilOperand.Entity(new(new(CoreLibrary.Name), 0x06000009))), new(1, 1, CilOperation.Return, new CilOperand.None())], method.Definition, method);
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
