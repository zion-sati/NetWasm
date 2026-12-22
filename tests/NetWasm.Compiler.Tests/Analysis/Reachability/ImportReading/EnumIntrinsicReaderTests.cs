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

public sealed class EnumIntrinsicReaderTests
{
    private static readonly CliTypeIdentity Color = ImportFixtures.Named("Fixtures", "Color", true);
    private static readonly CliTypeIdentity Point = ImportFixtures.Named("Fixtures", "Point", true);

    private readonly Payloads _payloads = new();
    private readonly Strings _strings = new();
    private readonly ReachabilityRequirements _into = new();
    private readonly Definitions _definitions = new(type =>
        ImportFixtures.Type(type.Equals(Color) ? 1 : 2, "Fixtures", "Type") with { IsEnum = type.Equals(Color) });

    [Fact]
    public void OtherIntrinsicsReadNoEnum()
    {
        Assert.Empty(Reader().Read(Call(Color), RuntimeIntrinsic.StringAllocate, _into));
        Assert.Equal(0, _payloads.Asked);
        Assert.Empty(_definitions.Asked);
    }

    [Fact]
    public void ClosedEnumArgumentsAskForTheirMetadata()
    {
        _payloads.Value = EnumMetadataPayload.Values;

        var requirements = Reader().Read(
            Call(Color, Point, CliTypeIdentity.GenericParameter(false, 0), ImportFixtures.Integer),
            RuntimeIntrinsic.EnumGetValues, _into);

        Assert.Equal([ImportFixtures.Key(1)], _into.Types);
        Assert.Equal([Color, Point], _definitions.Asked);
        Assert.Equal([new EnumMetadataRequirement(ImportFixtures.Key(1), EnumMetadataPayload.Values)], requirements);
        Assert.Equal((RuntimeIntrinsic.EnumGetValues, true, "GetValues"), _payloads.Last);
        Assert.Equal(0, _strings.Reads);
    }

    [Fact]
    public void ACallThatNamesNoEnumAsksForEveryOnes()
    {
        _payloads.Value = EnumMetadataPayload.Names;

        var requirements = Reader().Read(Call(), RuntimeIntrinsic.EnumGetName, _into);

        Assert.Equal([new EnumMetadataRequirement(null, EnumMetadataPayload.Names)], requirements);
        Assert.False(_payloads.Last.Closed);
        Assert.Equal(1, _strings.Reads);
    }

    [Fact]
    public void NoPayloadNoRequirement()
    {
        Assert.Empty(Reader().Read(Call(Color), RuntimeIntrinsic.EnumHasFlag, _into));
        Assert.Equal([ImportFixtures.Key(1)], _into.Types);
        Assert.Equal(0, _strings.Reads);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("enumMetadataRequirements",
            Assert.Throws<ArgumentNullException>(() => new EnumIntrinsicReader(null!, _definitions, _strings)).ParamName);
        Assert.Equal("typeDefinitions",
            Assert.Throws<ArgumentNullException>(() => new EnumIntrinsicReader(_payloads, null!, _strings)).ParamName);
        Assert.Equal("strings",
            Assert.Throws<ArgumentNullException>(() => new EnumIntrinsicReader(_payloads, _definitions, null!)).ParamName);
    }

    private EnumIntrinsicReader Reader() => new EnumIntrinsicReader(_payloads, _definitions, _strings);

    private static MethodInstanceModel Call(params CliTypeIdentity[] arguments) => ImportFixtures.Instance(
        ImportFixtures.Method(1, "GetValues", MethodSignatureModel.Create(CliValueKind.Void)), arguments);

    private sealed class Payloads : IEnumMetadataRequirementClassifier
    {
        public EnumMetadataPayload Value { get; set; }
        public int Asked { get; private set; }
        public (RuntimeIntrinsic Intrinsic, bool Closed, string Name) Last { get; private set; }

        public EnumMetadataPayload Classify(RuntimeIntrinsic intrinsic, bool hasClosedTypeArguments, string methodName)
        {
            Asked++;
            Last = (intrinsic, hasClosedTypeArguments, methodName);
            return Value;
        }
    }

    private sealed class Strings : IAllocatedStringReader
    {
        public int Reads { get; private set; }
        public void Read(ReachabilityRequirements into) => Reads++;
    }
}
