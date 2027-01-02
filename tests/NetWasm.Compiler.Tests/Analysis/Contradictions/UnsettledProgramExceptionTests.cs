// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Contradictions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Contradictions;

public sealed class UnsettledProgramExceptionTests
{
    [Fact]
    public void ItSaysWhatTheDiagnosticSays()
    {
        var diagnostic = new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "a constant");
        var made = CliTypeIdentity.Named(new("Library"), "", "Color", isValueType: true);
        var unsettled = new UnsettledProgramException(diagnostic, [made]);
        Assert.Same(diagnostic, unsettled.Diagnostic);
        Assert.Equal("a constant", unsettled.Message);
        Assert.Equal([made], unsettled.MadeTypes);
        Assert.Throws<ArgumentNullException>("diagnostic", () => new UnsettledProgramException(null!, []));
    }
}
