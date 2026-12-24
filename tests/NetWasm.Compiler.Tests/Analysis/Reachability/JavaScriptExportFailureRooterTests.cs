// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Interop;
using NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

namespace NetWasm.Compiler.Tests.Analysis.Reachability;

public sealed class JavaScriptExportFailureRooterTests
{
    private readonly ExpansionSession _closure = new();
    private readonly Conversions _conversions = new();

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void RootsNothingUntilTheProgramHasBothABoundaryAndAnError(bool boundary, bool error)
    {
        Root(boundary, error);

        Assert.Equal(0, _conversions.Resolutions);
        Assert.Empty(_closure.Ledger.JavaScriptConversions);
    }

    [Fact]
    public void RootsTheOfferOnce()
    {
        Root(boundary: true, error: true);
        Root(boundary: true, error: true);

        Assert.Equal([JavaScriptConversion.ExportFailure], _closure.Ledger.JavaScriptConversions.Keys);
        Assert.Equal([Conversions.Offer.CanonicalName], _closure.Ledger.GeneratedCallees);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new JavaScriptExportFailureRooter(null!));
        Assert.Throws<ArgumentNullException>(() => new JavaScriptExportFailureRooter(_conversions).Root(null!));
    }

    private void Root(bool boundary, bool error)
    {
        _closure.Ledger.HasJavaScriptExportBoundary = boundary;
        _closure.Ledger.ProducesJavaScriptErrors = error;
        new JavaScriptExportFailureRooter(_conversions).Root(_closure.Session);
    }

    private sealed class Conversions : IJavaScriptConversionResolver
    {
        public static readonly MethodInstanceModel Offer = ExpansionFixtures.Instance("OfferFailure",
            CliTypeIdentity.Named(ExpansionFixtures.Assembly, "Test", "Conversions", isValueType: false), 0x06000100);

        public int Resolutions { get; private set; }

        public MethodInstanceModel Resolve(string name)
        {
            Assert.Equal(JavaScriptConversion.ExportFailure, name);
            Resolutions++;
            return Offer;
        }
    }
}
