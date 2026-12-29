// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class JavaScriptImportReaderTests
{
    private static readonly CliTypeIdentity Task = ImportFixtures.Named("System.Threading.Tasks", "Task");

    private readonly Callbacks _callbacks = new();
    private readonly Recorded _arrays = new();
    private readonly Recorded _objects = new();
    private readonly Collected _collected = new();
    private readonly ReachabilityRequirements _into = new();

    [Fact]
    public void ASynchronousImportsValuesCrossBothWays()
    {
        _callbacks.Invoke = ImportFixtures.Instance(ImportFixtures.Method(3, "Invoke", MethodSignatureModel.Create(
            ImportFixtures.Text, ImportFixtures.Integer), false));
        var method = ImportFixtures.Method(1, "Fetch", MethodSignatureModel.Create(ImportFixtures.Any, ImportFixtures.Bytes));

        var conversions = Reader().Read(method, null, _into);

        Assert.Equal(
            [
                new(ImportFixtures.Bytes, false), new(ImportFixtures.Any, true),
                new(ImportFixtures.Integer, true), new(ImportFixtures.Text, false),
            ],
            _collected.Values);
        Assert.Equal(["Collected"], conversions.Keys);
        Assert.Equal([method], _callbacks.Read);
        Assert.Equal([ImportFixtures.Any], _arrays.Types);
        Assert.Equal([ImportFixtures.Any], _objects.Types);
        Assert.Equal([ManagedExceptionKind.JSImportFailure, ManagedExceptionKind.JSException],
            _into.Exceptions.Select(requirement => requirement.Kind));
        Assert.Empty(_into.EnqueuedMethods);
    }

    [Fact]
    public void ANoticeToTheHostKeepsNothing()
    {
        var method = ImportFixtures.Method(1, "Completed", MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4)) with
        {
            JSImport = new("task_completed", "netwasm.host.v1"),
        };

        Assert.Empty(Reader().Read(method, null, _into));

        Assert.Empty(_into.Exceptions);
        Assert.Empty(_callbacks.Read);
        Assert.Empty(_collected.Values);
    }

    [Fact]
    public void AStringResultAllocates()
    {
        Reader().Read(ImportFixtures.Method(1, "Name", MethodSignatureModel.Create(ImportFixtures.Text)), null, _into);

        Assert.Equal(ManagedExceptionKind.OutOfMemory, _into.Exceptions[^1].Kind);
    }

    [Fact]
    public void AnAsynchronousImportSettlesItsTaskWithItsValue()
    {
        var method = ImportFixtures.Method(1, "Load", MethodSignatureModel.Create(Task));
        var set = ImportFixtures.Instance(ImportFixtures.Method(2, "Set", MethodSignatureModel.Create(CliValueKind.Void)));
        var binding = new JavaScriptAsyncMethodBinding(method.Key,
            new(JavaScriptAsyncReturnKind.Task, ImportFixtures.Text), Task,
            set, set with { DeclaringType = Task }, set with { DeclaringType = ImportFixtures.Any });

        Reader().Read(method, binding, _into);

        Assert.Equal([binding.SetResult, binding.SetException, binding.SetCanceled], _into.EnqueuedMethods);
        Assert.Equal(
            [
                ManagedExceptionKind.OutOfMemory, ManagedExceptionKind.InvalidOperation,
                ManagedExceptionKind.JSImportFailure, ManagedExceptionKind.JSException, ManagedExceptionKind.OutOfMemory,
            ],
            _into.Exceptions.Select(requirement => requirement.Kind));
        Assert.Equal([ImportFixtures.Text], _arrays.Types);
        Assert.Equal([new(Task, true), new(ImportFixtures.Text, true)], _collected.Values);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("callbacks", Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptImportReader(null!, _arrays, _objects, _collected)).ParamName);
        Assert.Equal("arrays", Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptImportReader(_callbacks, null!, _objects, _collected)).ParamName);
        Assert.Equal("objects", Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptImportReader(_callbacks, _arrays, null!, _collected)).ParamName);
        Assert.Equal("conversions", Assert.Throws<ArgumentNullException>(() =>
            new JavaScriptImportReader(_callbacks, _arrays, _objects, null!)).ParamName);
    }

    private JavaScriptImportReader Reader() => new JavaScriptImportReader(_callbacks, _arrays, _objects, _collected);

    private sealed class Callbacks : IHostCallbackReader
    {
        public MethodInstanceModel? Invoke { get; set; }
        public List<MethodDefinitionModel> Read { get; } = [];

        void IHostCallbackReader.Read(MethodDefinitionModel method, ReachabilityRequirements into)
        {
            Read.Add(method);
            if (Invoke is not null) into.HostCallbacks.Add(new(method.Key, 0, Invoke));
        }
    }

    private sealed class Recorded : IHostObjectReader, IHostArrayReader
    {
        public List<CliTypeIdentity> Types { get; } = [];
        public void Read(CliTypeIdentity type, ReachabilityRequirements into) => Types.Add(type);
    }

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
