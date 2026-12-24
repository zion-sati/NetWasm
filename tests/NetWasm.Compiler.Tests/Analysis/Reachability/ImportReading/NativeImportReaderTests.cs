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
using NetWasm.Compiler.Core.NativeInterop;
using System.Reflection;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;

public sealed class NativeImportReaderTests
{
    private readonly Validator _validator = new();
    private readonly Definitions _definitions = new();

    [Fact]
    public void ValueTypesOfTheSignatureEnterTheLayoutsOnce()
    {
        var point = ImportFixtures.Named("Fixtures", "Point", true);
        var pair = CliTypeIdentity.GenericInstantiation(ImportFixtures.Named("Fixtures", "Pair`1", true), [ImportFixtures.Integer]);
        var method = Native(MethodSignatureModel.Create(point, pair, point, ImportFixtures.Integer, ImportFixtures.Text), false);
        var definitions = new Definitions(type => ImportFixtures.Type(type.Shape == CliTypeShape.Named ? 1 : 2, "Fixtures", "Point"));

        var analysis = Reader(definitions).Read(ImportFixtures.Request(method));

        Assert.True(analysis.IsHandled);
        Assert.Equal([pair], analysis.ConstructedTypes);
        Assert.Equal([ImportFixtures.Key(1), ImportFixtures.Key(2)], analysis.Types);
        Assert.Equal([point, pair], definitions.Asked);
        Assert.Empty(analysis.Exceptions);
        Assert.Equal(method.Key, Assert.Single(_validator.Validated).Definition.Key);
    }

    [Fact]
    public void AHostSuppliedImportCanRaiseTheHostsException()
    {
        var analysis = Reader(_definitions).Read(ImportFixtures.Request(Native(MethodSignatureModel.Create(CliValueKind.Void), true)));

        Assert.Equal(ManagedExceptionKind.JSException, Assert.Single(analysis.Exceptions).Kind);
        Assert.Empty(analysis.Types);
        Assert.Empty(analysis.EnqueuedMethods);
        Assert.Null(analysis.JavaScriptImport);
    }

    [Fact]
    public void NothingIsReadFromADeclarationThatFailsValidation()
    {
        _validator.Failure = new InvalidOperationException("declaration");
        var method = Native(MethodSignatureModel.Create(ImportFixtures.Named("Fixtures", "Point", true)), false);

        Assert.Same(_validator.Failure, Assert.Throws<InvalidOperationException>(
            () => Reader(_definitions).Read(ImportFixtures.Request(method))));
        Assert.Empty(_definitions.Asked);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        Assert.Equal("nativeDeclarations",
            Assert.Throws<ArgumentNullException>(() => new NativeImportReader(null!, _definitions)).ParamName);
        Assert.Equal("typeDefinitions",
            Assert.Throws<ArgumentNullException>(() => new NativeImportReader(_validator, null!)).ParamName);
    }

    private NativeImportReader Reader(Definitions definitions) => new NativeImportReader(_validator, definitions);

    private static MethodDefinitionModel Native(MethodSignatureModel signature, bool hostSupplied) =>
        ImportFixtures.Method(1, "Native", signature) with
        {
            NativeImport = new NativeImportDeclaration("library", "entry", MethodImportAttributes.CallingConventionCDecl,
                false, false, null)
            { HasWasmImportLinkage = hostSupplied },
        };

    private sealed class Validator : INativeDeclarationValidator
    {
        public List<MethodInstanceModel> Validated { get; } = [];
        public Exception? Failure { get; set; }

        public void Validate(MethodInstanceModel method)
        {
            Validated.Add(method);
            if (Failure is not null) throw Failure;
        }
    }
}
