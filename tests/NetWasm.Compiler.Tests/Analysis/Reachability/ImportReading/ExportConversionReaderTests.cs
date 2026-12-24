// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class ExportConversionReaderTests
{
    private readonly Collected _collected = new();

    [Fact]
    public void ArgumentsEnterAndTheResultLeaves()
    {
        var method = ImportFixtures.Method(1, "Run", MethodSignatureModel.Create(
            ImportFixtures.Text, ImportFixtures.Any, ImportFixtures.Integer));

        var conversions = Reader().Read(method, null, new ReachabilityRequirements());

        Assert.Equal(
            [new(ImportFixtures.Any, true), new(ImportFixtures.Integer, true), new(ImportFixtures.Text, false)],
            _collected.Values);
        Assert.Equal(["Collected"], conversions.Keys);
    }

    [Fact]
    public void AnAsynchronousExportsSettledValueLeaves()
    {
        var task = ImportFixtures.Named("System.Threading.Tasks", "Task");
        var method = ImportFixtures.Method(1, "Run", MethodSignatureModel.Create(task));
        var helper = ImportFixtures.Instance(method);
        var binding = new JavaScriptAsyncMethodBinding(
            method.Key, new(JavaScriptAsyncReturnKind.Task, ImportFixtures.Integer), task, helper, helper, helper);

        Reader().Read(method, binding, new ReachabilityRequirements());

        Assert.Equal([new BoundaryValue(ImportFixtures.Integer, false)], _collected.Values);
    }

    [Fact]
    public void CollaboratorsAreRequired() => Assert.Equal("conversions",
        Assert.Throws<ArgumentNullException>(() => new ExportConversionReader(null!)).ParamName);

    private ExportConversionReader Reader() => new ExportConversionReader(_collected);

    private sealed class Collected : IBoundaryConversionCollector
    {
        public List<BoundaryValue> Values { get; } = [];

        public ImmutableDictionary<string, MethodInstanceModel> Collect(
            IEnumerable<BoundaryValue> values, ImmutableArray<MethodInstanceModel>.Builder enqueuedMethods)
        {
            Values.AddRange(values);
            return ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("Collected", null!);
        }
    }
}
