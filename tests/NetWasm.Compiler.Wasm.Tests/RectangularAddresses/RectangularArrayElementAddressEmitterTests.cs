// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.RectangularAddresses.RectangularAddressFixtures;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// The address of a rectangular array's element: the null check, the type check, then the rank one or the multi-dimensional address.
public sealed class RectangularArrayElementAddressEmitterTests
{
    private readonly MarkingSiteEmitter _nullChecks = new(1);
    private readonly MarkingSiteEmitter _typeChecks = new(2);
    private readonly MarkingSiteEmitter _rankOne = new(3);
    private readonly MarkingSiteEmitter _multiDimension = new(4);

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 4)]
    [InlineData(3, 4)]
    public void ChecksThenAddressesByTheArraysRank(int rank, int address)
    {
        var request = Request(rank: rank);
        var site = Site(request);
        var sites = new FakeSites(site);
        var addressRequest = new RectangularArrayElementAddressRequest(request, 0);

        Emitter(sites).Emit(addressRequest, GetCodeWriter(request));

        Assert.Equal([I32(1), I32(2), I32(address)], Written(request));
        Assert.Equal([addressRequest], sites.Requests);
        Assert.Same(site, Assert.Single(rank == 1 ? _rankOne.Sites : _multiDimension.Sites));
        Assert.Empty(rank == 1 ? _multiDimension.Sites : _rankOne.Sites);
    }

    [Fact]
    public void RequiresTheWriter()
    {
        var request = Request();

        Assert.Throws<ArgumentNullException>(() =>
            Emitter(new FakeSites(Site(request))).Emit(new RectangularArrayElementAddressRequest(request, 0), null!));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var sites = new FakeSites(Site(Request()));
        Assert.Throws<ArgumentNullException>(() => new RectangularArrayElementAddressEmitter(null!, _nullChecks, _typeChecks, _rankOne, _multiDimension));
        Assert.Throws<ArgumentNullException>(() => new RectangularArrayElementAddressEmitter(sites, null!, _typeChecks, _rankOne, _multiDimension));
        Assert.Throws<ArgumentNullException>(() => new RectangularArrayElementAddressEmitter(sites, _nullChecks, null!, _rankOne, _multiDimension));
        Assert.Throws<ArgumentNullException>(() => new RectangularArrayElementAddressEmitter(sites, _nullChecks, _typeChecks, null!, _multiDimension));
        Assert.Throws<ArgumentNullException>(() => new RectangularArrayElementAddressEmitter(sites, _nullChecks, _typeChecks, _rankOne, null!));
    }

    [Theory]
    [InlineData(1, new[] { ManagedExceptionKind.NullReference, ManagedExceptionKind.IndexOutOfRange })]
    [InlineData(2, new[] { ManagedExceptionKind.NullReference, ManagedExceptionKind.IndexOutOfRange, ManagedExceptionKind.IndexOutOfRange })]
    public void TheFactoryComposesTheActorsIntoOneEmitter(int rank, ManagedExceptionKind[] kinds)
    {
        var layouts = new RecordingLayoutProvider();
        var exceptions = new MarkingExceptions();
        var emitter = RectangularArrayElementAddressEmitterFactory.Create(
            layouts, layouts, layouts, CreateAddressInstructions(layouts), layouts, layouts, exceptions, WasmRuntimeImports.CreateCatalog());
        var request = Request(rank: rank);

        emitter.Emit(new(request, 0), GetCodeWriter(request));

        Assert.Equal(kinds, exceptions.Thrown.Select(static thrown => thrown.Kind));
    }

    private RectangularArrayElementAddressEmitter Emitter(IRectangularAddressSiteReader sites) =>
        new(sites, _nullChecks, _typeChecks, _rankOne, _multiDimension);
}
