// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class IntrinsicRequirementReaderTests
{
    private readonly Enums _enums = new();
    private readonly Strings _strings = new();
    private readonly Helpers _helpers = new();
    private readonly Exceptions _exceptions = new();
    private readonly ReachabilityRequirements _into = new();

    // A dispatched call names another method, so only the virtual method that it reaches says what it throws.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AVirtualIntrinsicRaisesItsOwnExceptions(bool isVirtual)
    {
        var call = Call(false);
        call = call with { Definition = call.Definition with { IsVirtual = isVirtual } };

        Reader().Read(call, RuntimeIntrinsic.EnumCompareTo, _into);

        ReachabilityExceptionRequirement[] expected = isVirtual ? [.. _exceptions.Value] : [];
        Assert.Equal(expected, _into.Exceptions);
        Assert.Equal(isVirtual ? call.Definition : null, _exceptions.Last);
        Assert.Equal(0, _strings.Reads);
        Assert.Empty(_into.EnqueuedMethods);
    }

    [Fact]
    public void AllocatingAStringNeedsTheStringType()
    {
        Reader().Read(Call(false), RuntimeIntrinsic.StringAllocate, _into);

        Assert.Equal(1, _strings.Reads);
    }

    [Fact]
    public void TheHelperIsEnqueuedAndTheEnumMetadataReturned()
    {
        _helpers.Value = Call(false);
        _enums.Value = [new(null, EnumMetadataPayload.Values)];
        var call = Call(false);

        var requirements = Reader().Read(call, RuntimeIntrinsic.ValueTypeEquals, _into);

        Assert.Equal(_enums.Value, requirements);
        Assert.Equal([_helpers.Value], _into.EnqueuedMethods);
        Assert.Equal((call, RuntimeIntrinsic.ValueTypeEquals), _enums.Last);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("enums",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicRequirementReader(null!, _strings, _helpers, _exceptions)).ParamName);
        Assert.Equal("strings",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicRequirementReader(_enums, null!, _helpers, _exceptions)).ParamName);
        Assert.Equal("helpers",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicRequirementReader(_enums, _strings, null!, _exceptions)).ParamName);
        Assert.Equal("exceptions",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicRequirementReader(_enums, _strings, _helpers, null!)).ParamName);
    }

    private IntrinsicRequirementReader Reader() => new IntrinsicRequirementReader(_enums, _strings, _helpers, _exceptions);

    private static MethodInstanceModel Call(bool closed) => ImportFixtures.Instance(
        ImportFixtures.Method(1, "Call", MethodSignatureModel.Create(CliValueKind.Void)),
        closed ? [ImportFixtures.Integer] : []);

    private sealed class Enums : IEnumIntrinsicReader
    {
        public ImmutableArray<EnumMetadataRequirement> Value { get; set; } = [];
        public (MethodInstanceModel Method, RuntimeIntrinsic Intrinsic) Last { get; private set; }

        public ImmutableArray<EnumMetadataRequirement> Read(
            MethodInstanceModel method, RuntimeIntrinsic intrinsic, ReachabilityRequirements into)
        {
            Last = (method, intrinsic);
            return Value;
        }
    }

    private sealed class Strings : IAllocatedStringReader
    {
        public int Reads { get; private set; }
        public void Read(ReachabilityRequirements into) => Reads++;
    }

    private sealed class Exceptions : IRuntimeIntrinsicExceptionRequirementProvider
    {
        public ImmutableArray<ReachabilityExceptionRequirement> Value { get; } =
            [new(ManagedExceptionKind.Argument, "System.ArgumentException"), new(ManagedExceptionKind.Overflow, "System.OverflowException")];
        public MethodDefinitionModel? Last { get; private set; }

        public ImmutableArray<ReachabilityExceptionRequirement> Discover(MethodDefinitionModel method)
        {
            Last = method;
            return Value;
        }
    }

    private sealed class Helpers : IIntrinsicHelperResolver
    {
        public MethodInstanceModel? Value { get; set; }
        public MethodInstanceModel? Resolve(RuntimeIntrinsic intrinsic) => Value;
    }
}
