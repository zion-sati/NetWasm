// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Metadata;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class AsyncBoundaryReaderTests
{
    private static readonly CliTypeIdentity Task = ImportFixtures.Named("System.Threading.Tasks", "Task");

    private readonly Definitions _definitions = new(_ => ImportFixtures.Type(10, "System.Threading.Tasks", "Task"));
    private readonly ReachabilityRequirements _into = new();

    [Fact]
    public void AnOrdinaryCallAsksNothing()
    {
        var bindings = new Bindings(Binding());

        Assert.Null(Reader(bindings).Read(ImportFixtures.Request(Plain()), _into));
        Assert.Equal(0, bindings.Asked);
        Assert.Empty(_into.Types);
    }

    [Fact]
    public void AMethodWithoutABindingAsksNothing()
    {
        Assert.Null(Reader(new Bindings(null)).Read(ImportFixtures.Request(Plain(), outward: true), _into));
        Assert.Empty(_into.Types);
        Assert.Empty(_into.Exceptions);
    }

    [Fact]
    public void AnAsynchronousImportAsksForItsTaskAndItsFields()
    {
        var binding = Binding() with { ResultField = Field(21), ValueTaskTaskField = Field(22), ValueTaskAsTask = Helper(23) };
        var method = Plain() with { JSImport = new("fetch", "host") };

        Assert.Same(binding, Reader(new Bindings(binding)).Read(ImportFixtures.Request(method), _into));
        Assert.Equal([ImportFixtures.Key(10)], _into.Types);
        Assert.Equal([Task], _into.ConstructedTypes);
        Assert.Equal([Task], _into.AllocatedTypes);
        Assert.Equal([binding.StatusField, binding.ResultField!, binding.ValueTaskTaskField!], _into.Fields);
        Assert.Empty(_into.EnqueuedMethods);
        Assert.Empty(_into.Exceptions);
    }

    [Fact]
    public void AnExportedBoundaryObservesTheTasksFaultAndCanFail()
    {
        var binding = Binding() with { GetVoidResult = Helper(31), ValueTaskAsTask = Helper(32), NotifyCompletion = Helper(33) };

        Reader(new Bindings(binding)).Read(ImportFixtures.Request(Plain(), outward: true), _into);

        Assert.Equal([binding.GetVoidResult!, binding.ValueTaskAsTask!, binding.NotifyCompletion!], _into.EnqueuedMethods);
        Assert.Equal([ManagedExceptionKind.NullReference, ManagedExceptionKind.OutOfMemory],
            _into.Exceptions.Select(requirement => requirement.Kind));
    }

    [Fact]
    public void AProcessEntryPointRunsItsCommandEntry()
    {
        var binding = Binding() with { CommandEntry = new(Helper(41), Helper(42), Helper(43)) };

        Reader(new Bindings(binding)).Read(
            ImportFixtures.Request(Plain() with { JSImport = new("main", "host") }, entry: true), _into);

        Assert.Equal([binding.CommandEntry!.Start, binding.CommandEntry.Callback, binding.CommandEntry.ExitCode],
            _into.EnqueuedMethods);
    }

    [Fact]
    public void AProcessEntryPointWithoutACommandEntryObservesTheFault()
    {
        var binding = Binding() with { GetVoidResult = Helper(51) };

        Reader(new Bindings(binding)).Read(
            ImportFixtures.Request(Plain() with { JSImport = new("main", "host") }, entry: true), _into);

        Assert.Equal([binding.GetVoidResult!], _into.EnqueuedMethods);
    }

    [Fact]
    public void AnExportWhoseTaskCannotTellTheHostIsRejected() =>
        Assert.Throws<InvalidOperationException>(() =>
            Reader(new Bindings(Binding() with { GetVoidResult = Helper(61) })).Read(ImportFixtures.Request(Plain(), outward: true), _into));

    [Fact]
    public void ABoundaryThatCannotObserveAFaultIsRejected()
    {
        Assert.Throws<InvalidOperationException>(() =>
            Reader(new Bindings(Binding())).Read(ImportFixtures.Request(Plain(), outward: true), _into));
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("bindings",
            Assert.Throws<ArgumentNullException>(() => new AsyncBoundaryReader(null!, _definitions)).ParamName);
        Assert.Equal("typeDefinitions",
            Assert.Throws<ArgumentNullException>(() => new AsyncBoundaryReader(new Bindings(null), null!)).ParamName);
    }

    private AsyncBoundaryReader Reader(Bindings bindings) => new AsyncBoundaryReader(bindings, _definitions);

    private static MethodDefinitionModel Plain() => ImportFixtures.Method(1, "Run", MethodSignatureModel.Create(Task));

    private static MethodInstanceModel Helper(int token) =>
        ImportFixtures.Instance(ImportFixtures.Method(token, "Helper", MethodSignatureModel.Create(CliValueKind.Void)));

    private static FieldInstanceModel Field(int token) => new(
        new FieldDefinitionModel(ImportFixtures.Key(token), ImportFixtures.Key(10), "Field", CliValueKind.I4, false),
        Task,
        ImportFixtures.Integer);

    private static JavaScriptAsyncMethodBinding Binding() =>
        new(ImportFixtures.Key(1), new(JavaScriptAsyncReturnKind.Task, null), Task, Helper(11), Helper(12), Helper(13))
        {
            StatusField = Field(14),
        };

    private sealed class Bindings(JavaScriptAsyncMethodBinding? binding) : IJavaScriptAsyncBindingResolver
    {
        public int Asked { get; private set; }

        public JavaScriptAsyncMethodBinding? Resolve(MethodDefinitionModel method)
        {
            Asked++;
            return binding;
        }
    }
}
