// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class HostCallbackReaderTests
{
    private static readonly CliTypeIdentity Handler = CliTypeIdentity.GenericInstantiation(
        ImportFixtures.Named("System", "Action`2"), [ImportFixtures.Text, ImportFixtures.Integer]);

    private static readonly MethodDefinitionModel Invoke = ImportFixtures.Method(2, "Invoke", MethodSignatureModel.Create(
        ImportFixtures.Nothing,
        CliTypeIdentity.GenericParameter(false, 0),
        CliTypeIdentity.GenericParameter(false, 1)), false);

    private readonly NamedTypes _types = new();
    private readonly Definitions _definitions = new(_ => ImportFixtures.Type(5, "System", "Action`2", ImportFixtures.Key(2)));
    private readonly Recorded _objects = new();
    private readonly Recorded _arrays = new();
    private readonly ReachabilityRequirements _into = new();

    [Fact]
    public void ADelegateParameterIsCalledBackThrough()
    {
        var method = ImportFixtures.Method(7, "On", MethodSignatureModel.Create(
            ImportFixtures.Nothing, ImportFixtures.Integer, Handler));

        Reader().Read(method, _into);

        var callback = Assert.Single(_into.HostCallbacks);
        Assert.Equal(method.Key, callback.ImportMethod);
        Assert.Equal(1, callback.ParameterIndex);
        Assert.Equal("netwasm.callback.00000007.1", callback.ExportName);
        Assert.Equal([ImportFixtures.Text, ImportFixtures.Integer], callback.Invoke.Signature.ParameterSignatureTypes);
        Assert.Equal(Handler, callback.Invoke.DeclaringType);
        Assert.Equal([ImportFixtures.Key(5), ImportFixtures.Key(2001)], _into.Types);
        Assert.Equal(["System.String"], _types.Asked);
        Assert.Equal(ManagedExceptionKind.OutOfMemory, Assert.Single(_into.Exceptions).Kind);
        Assert.Equal([ImportFixtures.Text, ImportFixtures.Integer], _objects.Types);
        Assert.Equal([ImportFixtures.Text, ImportFixtures.Integer], _arrays.Types);
    }

    [Fact]
    public void ADelegateThatIsNoInstantiationKeepsItsSignature()
    {
        var plain = ImportFixtures.Named("System", "Action");

        Reader(plain).Read(ImportFixtures.Method(7, "On", MethodSignatureModel.Create(ImportFixtures.Nothing, plain)), _into);

        Assert.Equal(plain, Assert.Single(_into.HostCallbacks).Invoke.DeclaringType);
        Assert.Equal(0, Assert.Single(_into.HostCallbacks).ParameterIndex);
    }

    [Fact]
    public void OtherParametersAskNothing()
    {
        Reader().Read(ImportFixtures.Method(7, "On", MethodSignatureModel.Create(
            ImportFixtures.Nothing, ImportFixtures.Integer)), _into);

        Assert.Empty(_into.HostCallbacks);
        Assert.Empty(_definitions.Asked);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        var delegates = new Delegates();
        var methods = new Methods(Invoke);
        Assert.Equal("delegateTypes", Assert.Throws<ArgumentNullException>(() =>
            new HostCallbackReader(null!, _definitions, methods, _types, _objects, _arrays)).ParamName);
        Assert.Equal("typeDefinitions", Assert.Throws<ArgumentNullException>(() =>
            new HostCallbackReader(delegates, null!, methods, _types, _objects, _arrays)).ParamName);
        Assert.Equal("methods", Assert.Throws<ArgumentNullException>(() =>
            new HostCallbackReader(delegates, _definitions, null!, _types, _objects, _arrays)).ParamName);
        Assert.Equal("typeFinder", Assert.Throws<ArgumentNullException>(() =>
            new HostCallbackReader(delegates, _definitions, methods, null!, _objects, _arrays)).ParamName);
        Assert.Equal("objects", Assert.Throws<ArgumentNullException>(() =>
            new HostCallbackReader(delegates, _definitions, methods, _types, null!, _arrays)).ParamName);
        Assert.Equal("arrays", Assert.Throws<ArgumentNullException>(() =>
            new HostCallbackReader(delegates, _definitions, methods, _types, _objects, null!)).ParamName);
    }

    private HostCallbackReader Reader(CliTypeIdentity? recognized = null) => new(
        new Delegates(recognized ?? Handler), _definitions, new Methods(Invoke), _types, _objects, _arrays);

    private sealed class Delegates(CliTypeIdentity? recognized = null) : IDelegateTypeRecognizer
    {
        public bool Recognize(CliTypeIdentity type) => type.Equals(recognized);
    }

    private sealed class Recorded : IHostObjectReader, IHostArrayReader
    {
        public List<CliTypeIdentity> Types { get; } = [];
        public void Read(CliTypeIdentity type, ReachabilityRequirements into) => Types.Add(type);
    }
}
