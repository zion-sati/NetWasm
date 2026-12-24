// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.ImportReading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Reachability.ImportReading;
using Xunit;

namespace NetWasm.Compiler.Tests.Analysis;

// Which readers the classifier asks for each kind of reached method.
public sealed class ReachabilityImportDispatchTests
{
    private readonly Readers _readers = new();

    [Fact]
    public void ANativeImportIsReadByItsReaderAlone()
    {
        var method = Plain() with
        {
            NativeImport = new("library", "entry", System.Reflection.MethodImportAttributes.CallingConventionCDecl,
                false, false, null),
        };

        Assert.Same(_readers.Native, Classify(method));
        Assert.Equal(["native"], _readers.Asked);
    }

    [Fact]
    public void AnIntrinsicIsLoweredFromItsRequirements()
    {
        _readers.Intrinsic = RuntimeIntrinsic.StringLength;
        _readers.Metadata = [new(null, EnumMetadataPayload.Values)];

        var analysis = Classify(Plain());

        Assert.True(analysis.IsHandled);
        Assert.Equal(_readers.Metadata, analysis.EnumMetadataRequirements);
        Assert.Equal(["async", "intrinsic"], _readers.Asked);
        Assert.Empty(analysis.ConstructedTypes);
    }

    [Fact]
    public void AJavaScriptImportKeepsItsDeclarationAndConversions()
    {
        var method = Plain() with { JSImport = new("fetch", "host") };

        var analysis = Classify(method);

        Assert.True(analysis.IsHandled);
        Assert.Same(method, analysis.JavaScriptImport);
        Assert.Null(analysis.WitImport);
        Assert.Equal(["ToObject"], analysis.Conversions.Keys);
        Assert.Equal(["async", "javascript"], _readers.Asked);
    }

    [Fact]
    public void AWitImportKeepsItsDeclaration()
    {
        var method = Plain() with { WitImport = new("wasi:clocks/monotonic-clock", "now") };

        var analysis = Classify(method);

        Assert.True(analysis.IsHandled);
        Assert.Same(method, analysis.WitImport);
        Assert.Null(analysis.JavaScriptImport);
        Assert.Equal(["async"], _readers.Asked);
    }

    [Fact]
    public void AMethodWithNoBodyAndNoDeclarationIsRejected()
    {
        var error = Assert.Throws<CompilerException>(() => Classify(Plain() with { RelativeVirtualAddress = 0 }));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, error.Diagnostic.Code);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void AManagedBodyIsAnExportBoundaryOnlyWhereItLeavesTheProgram(bool exported, bool outward)
    {
        var method = exported ? Plain() with { JSExport = new("run") } : Plain();

        var analysis = Classify(method, outward);

        var boundary = exported && outward;
        Assert.False(analysis.IsHandled);
        Assert.Equal(boundary, analysis.JavaScriptExportBoundary);
        Assert.Equal(boundary ? ["ToObject"] : [], analysis.Conversions.Keys);
        // What the export reader enqueues is part of the analysis.
        Assert.Equal(boundary ? 1 : 0, analysis.EnqueuedMethods.Length);
    }

    [Fact]
    public void AMethodOfAConstructedTypeConstructsIt()
    {
        var owner = CliTypeIdentity.GenericInstantiation(
            ImportFixtures.Named("Fixtures", "Owner`1"), [ImportFixtures.Integer]);
        var method = Plain();

        var analysis = Classifier().Classify(new(new MethodInstanceModel(method, owner, [], method.Signature)));

        Assert.Equal([owner], analysis.ConstructedTypes);
    }

    [Fact]
    public void CollaboratorsAreRequired()
    {
        var r = _readers;
        Assert.Equal("nativeImports", Missing(() => new ReachabilityImportClassifier(null!, r, r, r, r, r, r)));
        Assert.Equal("asyncBoundaries", Missing(() => new ReachabilityImportClassifier(r, null!, r, r, r, r, r)));
        Assert.Equal("intrinsics", Missing(() => new ReachabilityImportClassifier(r, r, null!, r, r, r, r)));
        Assert.Equal("intrinsicRequirements", Missing(() => new ReachabilityImportClassifier(r, r, r, null!, r, r, r)));
        Assert.Equal("javaScriptImports", Missing(() => new ReachabilityImportClassifier(r, r, r, r, null!, r, r)));
        Assert.Equal("exports", Missing(() => new ReachabilityImportClassifier(r, r, r, r, r, null!, r)));
        Assert.Equal("symbols", Missing(() => new ReachabilityImportClassifier(r, r, r, r, r, r, null!)));
        Assert.Throws<ArgumentNullException>(() => Classifier().Classify(null!));
        Assert.Equal("enumMetadataRequirements", Missing(() => new ReachabilityImportClassifierFactory(
            null!, new NetWasm.Compiler.Core.NativeInterop.NativeDeclarationValidator())));

        static string? Missing(Func<object> construct) => Assert.Throws<ArgumentNullException>(construct).ParamName;
    }

    private static MethodDefinitionModel Plain() =>
        ImportFixtures.Method(1, "Run", MethodSignatureModel.Create(CliValueKind.Void));

    private ReachabilityImportClassifier Classifier() =>
        new(_readers, _readers, _readers, _readers, _readers, _readers, _readers);

    private ReachabilityImportAnalysis Classify(MethodDefinitionModel method, bool outward = false) =>
        Classifier().Classify(ImportFixtures.Request(method, outward));

    private sealed class Readers : INativeImportReader, IAsyncBoundaryReader, IRuntimeIntrinsicRegistry,
        IIntrinsicRequirementReader, IJavaScriptImportReader, IExportConversionReader, ISymbolFormatter
    {
        private static readonly ImmutableDictionary<string, MethodInstanceModel> Converted =
            ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("ToObject", null!);

        public List<string> Asked { get; } = [];
        public RuntimeIntrinsic? Intrinsic { get; set; }
        public ImmutableArray<EnumMetadataRequirement> Metadata { get; set; } = [];
        public ReachabilityImportAnalysis Native { get; } =
            new(true, [], [], [], [], [], [], null, null, [], null);

        public ReachabilityImportAnalysis Read(ReachabilityImportRequest request)
        {
            Asked.Add("native");
            return Native;
        }

        JavaScriptAsyncMethodBinding? IAsyncBoundaryReader.Read(ReachabilityImportRequest request, ReachabilityRequirements into)
        {
            Asked.Add("async");
            return null;
        }

        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = Intrinsic.GetValueOrDefault();
            return Intrinsic is not null;
        }

        ImmutableArray<EnumMetadataRequirement> IIntrinsicRequirementReader.Read(
            MethodInstanceModel method, RuntimeIntrinsic intrinsic, ReachabilityRequirements into)
        {
            Asked.Add("intrinsic");
            return Metadata;
        }

        ImmutableDictionary<string, MethodInstanceModel> IJavaScriptImportReader.Read(
            MethodDefinitionModel method, JavaScriptAsyncMethodBinding? asyncBinding, ReachabilityRequirements into)
        {
            Asked.Add("javascript");
            return Converted;
        }

        ImmutableDictionary<string, MethodInstanceModel> IExportConversionReader.Read(
            MethodDefinitionModel method, JavaScriptAsyncMethodBinding? asyncBinding, ReachabilityRequirements into)
        {
            into.EnqueuedMethods.Add(ImportFixtures.Instance(method));
            return Converted;
        }

        public string Format(EntityKey key) => key.ToString();
        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
