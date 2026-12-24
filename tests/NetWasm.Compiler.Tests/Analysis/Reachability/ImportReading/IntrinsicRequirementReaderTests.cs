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
    private readonly ReachabilityRequirements _into = new();

    [Theory]
    [InlineData(nameof(RuntimeIntrinsic.EnumCompareTo), false, "Argument")]
    [InlineData(nameof(RuntimeIntrinsic.EnumToObject), false, "Argument,ArgumentNull")]
    [InlineData(nameof(RuntimeIntrinsic.EnumGetValues), false, "NotSupported")]
    [InlineData(nameof(RuntimeIntrinsic.EnumGetValues), true, "")]
    [InlineData(nameof(RuntimeIntrinsic.EnumConvert), false, "ArgumentNull,InvalidCast")]
    [InlineData(nameof(RuntimeIntrinsic.EnumHasFlag), false, "")]
    public void EachIntrinsicRaisesItsOwnExceptions(string intrinsic, bool closed, string expected)
    {
        Reader().Read(Call(closed), Enum.Parse<RuntimeIntrinsic>(intrinsic), _into);

        Assert.Equal(expected, string.Join(",", _into.Exceptions.Select(requirement => requirement.Kind)));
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
            Assert.Throws<ArgumentNullException>(() => new IntrinsicRequirementReader(null!, _strings, _helpers)).ParamName);
        Assert.Equal("strings",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicRequirementReader(_enums, null!, _helpers)).ParamName);
        Assert.Equal("helpers",
            Assert.Throws<ArgumentNullException>(() => new IntrinsicRequirementReader(_enums, _strings, null!)).ParamName);
    }

    private IntrinsicRequirementReader Reader() => new IntrinsicRequirementReader(_enums, _strings, _helpers);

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

    private sealed class Helpers : IIntrinsicHelperResolver
    {
        public MethodInstanceModel? Value { get; set; }
        public MethodInstanceModel? Resolve(RuntimeIntrinsic intrinsic) => Value;
    }
}
