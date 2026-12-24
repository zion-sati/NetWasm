// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NetWasm.Compiler.Tests;

public sealed partial class CompilerArchitectureTests
{
    // An instruction made with a call key (CilInstruction.CallSite) is made with the methods it was inlined through
    // (CilInstruction.InlinedFrom) too: a copy that dropped them would let the inliner inline a recursive call into
    // itself again. Only the decoder makes fresh keys, for a body nothing has been inlined into yet.
    [Fact]
    public void InstructionsMadeWithACallKeyCarryTheInlineChain()
    {
        var copies = 0;
        var violations = new List<string>();
        foreach (var sourceFile in EnumerateCompilerSourceFiles())
        {
            if (Path.GetFileName(sourceFile) == "CilDecoder.cs")
            {
                continue;
            }

            var root = CSharpSyntaxTree.ParseText(File.ReadAllText(sourceFile), cancellationToken: TestContext.Current.CancellationToken)
                .GetRoot(TestContext.Current.CancellationToken);
            foreach (var creation in root.DescendantNodes().OfType<BaseObjectCreationExpressionSyntax>())
            {
                if (creation is ObjectCreationExpressionSyntax { Type: var type } &&
                    type.ToString().Split('.').Last() != "CilInstruction" ||
                    creation.Initializer is not { } initializer)
                {
                    continue;
                }
                var assignments = initializer.Expressions.OfType<AssignmentExpressionSyntax>()
                    .Select(assignment => assignment.Left.ToString()).ToHashSet(StringComparer.Ordinal);
                if (!assignments.Contains("CallSite"))
                {
                    continue;
                }
                copies++;
                if (!assignments.Contains("InlinedFrom"))
                {
                    var line = creation.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                    violations.Add($"{sourceFile}:{line}");
                }
            }
        }

        Assert.True(copies >= 15, $"only {copies} copies found: the scan no longer sees them");
        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }
}
