// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using System;
using NetWasm.Compiler.Analysis.IntrinsicTypeRoots;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Tests.Units;
using Xunit;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class ArrayDemandReaderTests : IDisposable
{
    private static readonly ProgramItemHasher s_hasher = new();

    private readonly LoadedFields _program = new("public class Item { }");
    private readonly ArrayDemandReader _reader = new(new MetadataTypeFinderFactory(new MetadataCompilationMaterializationFactory()), new IntrinsicDemandReader(), s_hasher);

    public void Dispose() => _program.Dispose();

    [Fact]
    public void AreThoseOfTheIntrinsicsThatTheProgramCalls()
    {
        Assert.Equal(new(CreateArrays: true), Read("InternalCreateInstance"));
        Assert.Equal(new(CreateRectangularArrays: true, CreateBoundedArrays: true), Read("InternalCreateRectangularInstance", "InternalCreateBoundedInstance"));
        // Methods of the class that make no array, one of them no intrinsic.
        Assert.Equal(new(), Read("InternalClear", "Resize"));
        Assert.Equal(new(), Read());
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("types", () => new ArrayDemandReader(null!, new IntrinsicDemandReader(), s_hasher));
        Assert.Throws<ArgumentNullException>("demands", () => new ArrayDemandReader(new MetadataTypeFinderFactory(new MetadataCompilationMaterializationFactory()), null!, s_hasher));
        Assert.Throws<ArgumentNullException>("hasher", () => new ArrayDemandReader(new MetadataTypeFinderFactory(new MetadataCompilationMaterializationFactory()), new IntrinsicDemandReader(), null!));
        Assert.Throws<ArgumentNullException>("request", () => _reader.Read(null!, _program.Services));
        Assert.Throws<ArgumentNullException>("metadata", () => _reader.Read(RoundFixtures.Request(), null!));
    }

    private RuntimeIntrinsicDemands Read(params string[] called)
    {
        var array = _program.Metadata.Types.Single(static type => type.FullName == "System.Array");
        var items = _program.Metadata.Methods.Where(method => method.DeclaringType == array.Key && called.Contains(method.Name))
            .Select(method => new MethodInstanceModel(method, CliTypeIdentity.FromDefinition(array), [], method.Signature))
            .Select(static method => s_hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(new ReachabilityMethodReference(CilOperation.Call, method))));
        return _reader.Read(RoundFixtures.Request() with
        {
            Metadata = _program.Metadata,
            Inputs = EarlyCutoffFixtures.Observation(CompilationInputs.Empty with { Items = [.. items] }, CompilationInputs.Empty),
        }, _program.Services);
    }
}
