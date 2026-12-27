// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.FastEdits.Tests.Diagnostics;

internal static class TestAnalyzers
{
    // Most report on the types whose names start with "T".
    public const string Source = """
        using System; using System.Collections.Immutable; using System.Linq; using Microsoft.CodeAnalysis; using Microsoft.CodeAnalysis.CSharp.Syntax; using Microsoft.CodeAnalysis.Diagnostics;
        static class D { public static DiagnosticDescriptor Make(string id, DiagnosticSeverity severity, bool isOn = true, params string[] tags) => new(id, id, id + " on {0}", "Test", severity, isOn, customTags: tags); }
        public abstract class OnTypes(DiagnosticDescriptor descriptor, string start = "T") : DiagnosticAnalyzer
        {
            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [descriptor];
            public override void Initialize(AnalysisContext context)
            {
                context.EnableConcurrentExecution(); context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                context.RegisterSymbolAction(found => { if (found.Symbol.Name.StartsWith(start)) found.ReportDiagnostic(Diagnostic.Create(descriptor, found.Symbol.Locations[0], found.Symbol.Name)); }, SymbolKind.NamedType);
            }
        }
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class W() : OnTypes(D.Make("XW", DiagnosticSeverity.Warning));
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class E() : OnTypes(D.Make("XE", DiagnosticSeverity.Error));
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class I() : OnTypes(D.Make("XI", DiagnosticSeverity.Info));
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class O() : OnTypes(D.Make("XO", DiagnosticSeverity.Warning, false));
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class N() : OnTypes(D.Make("XN", DiagnosticSeverity.Error, true, WellKnownDiagnosticTags.NotConfigurable), "Never");
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class C : DiagnosticAnalyzer
        {
            static readonly DiagnosticDescriptor Descriptor = D.Make("XC", DiagnosticSeverity.Warning, true, WellKnownDiagnosticTags.CompilationEnd);
            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Descriptor];
            public override void Initialize(AnalysisContext context)
            {
                context.EnableConcurrentExecution(); context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                context.RegisterCompilationAction(end => end.ReportDiagnostic(Diagnostic.Create(Descriptor, Location.None, end.Compilation.AssemblyName)));
            }
        }
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class Throws : DiagnosticAnalyzer
        {
            static readonly DiagnosticDescriptor Descriptor = D.Make("XT", DiagnosticSeverity.Warning);
            public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Descriptor];
            public override void Initialize(AnalysisContext context)
            {
                context.EnableConcurrentExecution(); context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
                context.RegisterSymbolAction(found => { if (found.Symbol.Name == "TThrow") throw new InvalidOperationException("on purpose"); }, SymbolKind.NamedType);
            }
        }
        // Takes back CS0169, a field that is never used, and XW in types whose names end with "Quiet".
        [DiagnosticAnalyzer(LanguageNames.CSharp)] public sealed class Quiet : DiagnosticSuppressor
        {
            static readonly SuppressionDescriptor Field = new("SPA", "CS0169", "quiet"), Type = new("SPB", "XW", "quiet");
            public override ImmutableArray<SuppressionDescriptor> SupportedSuppressions => [Field, Type];
            public override void ReportSuppressions(SuppressionAnalysisContext context)
            {
                foreach (var found in context.ReportedDiagnostics)
                    if (found.Location.SourceTree!.GetRoot().FindNode(found.Location.SourceSpan).AncestorsAndSelf().OfType<ClassDeclarationSyntax>().Any(type => type.Identifier.Text.EndsWith("Quiet")))
                        context.ReportSuppression(Suppression.Create(found.Id == "XW" ? Type : Field, found));
            }
        }
        """;
}
