// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests;

// Where the host imports a program needs sit: the string length and copy together, then the release of a handle,
// then the release of a subscription, each right after the one before it that is present.
public sealed class InteropImportPlacerTests
{
    private readonly InteropImportPlacer _placer = new();

    [Fact]
    public void NoNeedsPlaceNothing()
    {
        var plan = _placer.Place(new(false, false, false), firstIndex: 30);

        Assert.Empty(plan.Imports);
        Assert.False(plan.StringLength.IsPresent);
        Assert.False(plan.CopyStringUtf16.IsPresent);
        Assert.False(plan.ReleaseHandle.IsPresent);
        Assert.False(plan.ReleaseSubscription.IsPresent);
        Assert.False(plan.UseJavaScriptExportBoundary);
    }

    [Fact]
    public void StringsPlaceTheLengthTheCopyAndTheReleaseOfAHandle()
    {
        var plan = _placer.Place(new(true, false, false), firstIndex: 27);

        Assert.Equal(
            [RuntimeAbi.HostInteropStringLength, RuntimeAbi.HostInteropCopyStringUtf16, RuntimeAbi.HostInteropReleaseHandle],
            plan.Imports.Select(import => import.Name));
        Assert.Equal([27, 28, 29], [plan.StringLength.Value, plan.CopyStringUtf16.Value, plan.ReleaseHandle.Value]);
        Assert.False(plan.ReleaseSubscription.IsPresent);
    }

    [Fact]
    public void ObjectsPlaceOnlyTheReleaseOfAHandleFirst()
    {
        var plan = _placer.Place(new(false, true, false), firstIndex: 40);

        Assert.Equal([RuntimeAbi.HostInteropReleaseHandle], plan.Imports.Select(import => import.Name));
        Assert.Equal(40, plan.ReleaseHandle.Value);
        Assert.False(plan.StringLength.IsPresent);
        Assert.False(plan.CopyStringUtf16.IsPresent);
        Assert.False(plan.ReleaseSubscription.IsPresent);
    }

    [Fact]
    public void StringsAndObjectsShareOneReleaseOfAHandle()
    {
        var plan = _placer.Place(new(true, true, false), firstIndex: 5);

        Assert.Equal(3, plan.Imports.Length);
        Assert.Equal(7, plan.ReleaseHandle.Value);
    }

    [Fact]
    public void SubscriptionsPlaceOnlyTheReleaseOfASubscriptionFirst()
    {
        var plan = _placer.Place(new(false, false, true), firstIndex: 12);

        Assert.Equal([RuntimeAbi.HostInteropReleaseSubscription], plan.Imports.Select(import => import.Name));
        Assert.Equal(12, plan.ReleaseSubscription.Value);
        Assert.False(plan.ReleaseHandle.IsPresent);
    }

    [Fact]
    public void ObjectsAndSubscriptionsPlaceTheHandleThenTheSubscription()
    {
        var plan = _placer.Place(new(false, true, true), firstIndex: 10);

        Assert.Equal(
            [RuntimeAbi.HostInteropReleaseHandle, RuntimeAbi.HostInteropReleaseSubscription],
            plan.Imports.Select(import => import.Name));
        Assert.Equal([10, 11], [plan.ReleaseHandle.Value, plan.ReleaseSubscription.Value]);
    }

    [Fact]
    public void EverythingNeededIsPlacedInOneRunFromTheFirstIndex()
    {
        var plan = _placer.Place(new(true, true, true), firstIndex: 5);

        Assert.Equal(4, plan.Imports.Length);
        Assert.Equal([5, 6, 7, 8], [plan.StringLength.Value, plan.CopyStringUtf16.Value, plan.ReleaseHandle.Value, plan.ReleaseSubscription.Value]);
    }

    [Fact]
    public void NullNeedsAreRejected() =>
        Assert.Throws<ArgumentNullException>(() => _placer.Place(null!, firstIndex: 0));
}
