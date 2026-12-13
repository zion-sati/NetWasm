// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace NetWasm.UpstreamTests;

/// <summary>
/// Writes a TUnit test for every xUnit test method in a suite's upstream files, so the files compile unchanged and run
/// under NetWasm's closed-world TUnit catalog on both NetWasm and desktop .NET.
/// </summary>
/// <remarks>
/// <para>
/// Each upstream test method becomes one TUnit test in a class named <c>Upstream</c> + the upstream class, in the
/// upstream namespace and under the upstream file's usings. The test runs every row (each <c>[InlineData]</c>, each
/// row of each <c>[MemberData]</c>) and fails with the rows that failed. Rows are data, not code: an inline row is one
/// <c>Add</c> call with an object array, and the method is called from one place in a loop, with each argument
/// converted to the parameter's type. NetWasm's compiler cost grows with the number of awaits and closures in one
/// method, so the test keeps both to a constant.
/// </para>
/// <para>
/// xUnit's attributes map as follows. <c>Skip</c> on a test or row, an unconditional <c>[ActiveIssue]</c>, and the
/// manifest's skips skip; <c>[ConditionalFact]</c>/<c>[ConditionalTheory]</c> conditions, <c>[ActiveIssue]</c>,
/// <c>[SkipOnTargetFramework]</c>, <c>[SkipOnCoreClr]</c> and <c>[PlatformSpecific]</c> with arguments are evaluated
/// when the test runs; <c>[OuterLoop]</c> tests run only when <c>NETWASM_UPSTREAM_OUTERLOOP</c> is 1, as upstream runs
/// them only in its outer loop. Generic test methods are skipped with that reason.
/// </para>
/// </remarks>
internal static class TUnitTestWriter
{
    public const string GeneratedDirectory = "generated";

    private static readonly HashSet<string> s_testAttributes = ["Fact", "Theory", "ConditionalFact", "ConditionalTheory"];

    /// <summary>Generated files, keyed by their path under <c>generated/</c>, for upstream files that hold tests.</summary>
    public static SortedDictionary<string, string> Write(
        IReadOnlyDictionary<string, string> upstreamFiles,
        IReadOnlyList<UpstreamSkip> skips,
        IReadOnlyList<UpstreamExpectedFailure>? expectedFailures = null)
    {
        var trees = upstreamFiles.OrderBy(f => f.Key, StringComparer.Ordinal)
            .Select(f => CSharpSyntaxTree.ParseText(f.Value, path: f.Key))
            .ToList();
        var index = new TypeIndex(trees);
        // The manifest's skips and expected failures, as the statements that start each test.
        var directives = skips.Select(s => (s.Test, Statement: $"__run.SkipOn({Literal(s.Platform)}, {Literal(s.Reason)});"))
            .Concat((expectedFailures ?? []).Select(e => (e.Test, Statement:
                $"__run.ExpectFailures({Literal(e.Platform)}, {RowList(e.Rows)}, {Literal(e.Reason)});")))
            .GroupBy(d => d.Test, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(d => d.Statement).ToList(), StringComparer.Ordinal);
        var unused = new HashSet<string>(directives.Keys, StringComparer.Ordinal);
        // Upstream splits some test classes into partial parts across files; the generated class is partial the same way.
        var testNames = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        var output = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (SyntaxTree tree in trees)
        {
            var file = new StringBuilder();
            int tests = 0;
            foreach (ClassDeclarationSyntax cls in tree.GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (cls.Modifiers.Any(SyntaxKind.AbstractKeyword) || cls.TypeParameterList is not null || cls.Parent is TypeDeclarationSyntax)
                {
                    continue;
                }

                var methods = cls.Members.OfType<MethodDeclarationSyntax>()
                    .Where(m => m.Modifiers.Any(SyntaxKind.PublicKeyword) && Attributes(m).Any(a => s_testAttributes.Contains(Name(a))))
                    .ToList();
                if (methods.Count == 0)
                {
                    continue;
                }

                WriteClass(file, cls, methods, index, directives, unused, testNames);
                tests += methods.Count;
            }

            if (tests > 0)
            {
                output[Path.ChangeExtension(tree.FilePath, ".g.cs")] = (Header(tree) + file).Replace("\r\n", "\n");
            }
        }

        if (unused.Count > 0)
        {
            throw new InvalidDataException($"The manifest names tests that no upstream file has: {string.Join(", ", unused.Order(StringComparer.Ordinal))}.");
        }

        return output;
    }

    private static string Header(SyntaxTree tree)
    {
        var header = new StringBuilder();
        header.AppendLine("// <auto-generated/>");
        header.AppendLine($"// TUnit tests for upstream/{tree.FilePath}, written by tools/NetWasm.UpstreamTests. Regenerate, don't edit.");
        header.AppendLine("#nullable enable annotations");
        header.AppendLine("#pragma warning disable CS0618, CS0612, SYSLIB0013, SYSLIB0050, SYSLIB0051, SYSLIB0052");
        return header.ToString();
    }

    private static void WriteClass(
        StringBuilder file,
        ClassDeclarationSyntax cls,
        List<MethodDeclarationSyntax> methods,
        TypeIndex index,
        Dictionary<string, List<string>> directives,
        HashSet<string> unused,
        Dictionary<string, Dictionary<string, int>> testNames)
    {
        string? ns = cls.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().FirstOrDefault()?.Name.ToString();
        file.AppendLine();
        file.AppendLine(ns is null ? "namespace NetWasm.UpstreamTests" : $"namespace {ns}");
        file.AppendLine("{");
        foreach (UsingDirectiveSyntax usingDirective in Usings(cls))
        {
            file.AppendLine($"    {usingDirective.WithoutTrivia().ToFullString()}");
        }

        file.AppendLine();
        string fullName = TypeIndex.FullName(cls);
        bool firstPart = !testNames.TryGetValue(fullName, out Dictionary<string, int>? names);
        if (firstPart)
        {
            testNames[fullName] = names = new Dictionary<string, int>(StringComparer.Ordinal);
            file.AppendLine("    [global::TUnit.Core.NotInParallel]");
        }

        file.AppendLine($"    public sealed partial class Upstream{cls.Identifier.Text}");
        file.AppendLine("    {");

        bool first = true;
        foreach (MethodDeclarationSyntax method in methods)
        {
            if (!first)
            {
                file.AppendLine();
            }

            first = false;
            string id = $"{cls.Identifier.Text}.{method.Identifier.Text}";
            names![method.Identifier.Text] = names.GetValueOrDefault(method.Identifier.Text) + 1;
            string testName = names[method.Identifier.Text] == 1 ? method.Identifier.Text : $"{method.Identifier.Text}_{names[method.Identifier.Text]}";
            unused.Remove(id);
            WriteMethod(file, cls, method, id, testName, directives.GetValueOrDefault(id) ?? [], index);
        }

        file.AppendLine("    }");
        file.AppendLine("}");
    }

    private static IEnumerable<UsingDirectiveSyntax> Usings(ClassDeclarationSyntax cls)
    {
        var compilationUnit = (CompilationUnitSyntax)cls.SyntaxTree.GetRoot();
        IEnumerable<UsingDirectiveSyntax> usings = compilationUnit.Usings;
        foreach (BaseNamespaceDeclarationSyntax ns in cls.Ancestors().OfType<BaseNamespaceDeclarationSyntax>().Reverse())
        {
            usings = usings.Concat(ns.Usings);
        }

        return usings;
    }

    private static void WriteMethod(
        StringBuilder file,
        ClassDeclarationSyntax cls,
        MethodDeclarationSyntax method,
        string id,
        string testName,
        List<string> directives,
        TypeIndex index)
    {
        const string Body = "            ";
        var attributes = Attributes(method).ToList();
        string owner = TypeIndex.FullName(cls);

        file.AppendLine("        [global::TUnit.Core.Test]");
        file.AppendLine($"        public async global::System.Threading.Tasks.Task {testName}()");
        file.AppendLine("        {");
        file.AppendLine($"{Body}var __run = new global::Xunit.Upstream.UpstreamTestRun({Literal(id)});");

        foreach (string directive in directives)
        {
            file.AppendLine($"{Body}{directive}");
        }

        if (method.TypeParameterList is not null)
        {
            file.AppendLine($"{Body}__run.Skip(\"generic test methods are not generated\");");
        }

        foreach (AttributeSyntax attribute in attributes)
        {
            string name = Name(attribute);
            var arguments = attribute.ArgumentList?.Arguments.ToList() ?? [];
            switch (name)
            {
                case "Fact" or "Theory" or "ConditionalFact" or "ConditionalTheory" when Named(arguments, "Skip") is { } skip:
                    file.AppendLine($"{Body}__run.Skip({skip.Expression});");
                    break;
                case "ActiveIssue" when arguments.Count == 1:
                    file.AppendLine($"{Body}__run.Skip(\"ActiveIssue \" + {arguments[0].Expression});");
                    break;
                case "ActiveIssue":
                    file.AppendLine($"{Body}__run.SkipWhen(global::Xunit.Upstream.UpstreamPlatform.Matches({Positional(arguments)[1].Expression}), \"ActiveIssue \" + {arguments[0].Expression});");
                    break;
                case "SkipOnTargetFramework":
                    file.AppendLine($"{Body}__run.SkipWhen(global::Xunit.Upstream.UpstreamPlatform.Matches({arguments[0].Expression}), \"SkipOnTargetFramework\");");
                    break;
                case "SkipOnCoreClr":
                    string mode = arguments.Count > 1 ? arguments[1].Expression.ToString() : "global::Xunit.RuntimeConfiguration.Any";
                    file.AppendLine($"{Body}__run.SkipWhen(global::Xunit.Upstream.UpstreamPlatform.IsCoreClr && global::Xunit.Upstream.UpstreamPlatform.Matches({mode}), \"SkipOnCoreClr \" + {arguments[0].Expression});");
                    break;
                case "PlatformSpecific":
                    file.AppendLine($"{Body}__run.SkipWhen(!global::Xunit.Upstream.UpstreamPlatform.Matches({arguments[0].Expression}), \"PlatformSpecific\");");
                    break;
                case "OuterLoop":
                    file.AppendLine($"{Body}__run.SkipWhen(!global::Xunit.Upstream.UpstreamTestRun.OuterLoop, \"OuterLoop (set NETWASM_UPSTREAM_OUTERLOOP=1)\");");
                    break;
                case "ConditionalFact" or "ConditionalTheory":
                    foreach (string condition in Conditions(cls, arguments, index))
                    {
                        file.AppendLine($"{Body}__run.SkipWhen(!({condition}), {Literal("condition " + condition)});");
                    }

                    break;
            }
        }

        var parameters = method.ParameterList.Parameters.ToList();
        bool isTheory = attributes.Any(a => Name(a) is "Theory" or "ConditionalTheory");
        if (!isTheory)
        {
            file.AppendLine($"{Body}__run.Add(global::System.Array.Empty<object>());");
        }

        foreach (AttributeSyntax attribute in attributes)
        {
            var arguments = attribute.ArgumentList?.Arguments.ToList() ?? [];
            switch (Name(attribute))
            {
                case "InlineData":
                    var values = Positional(arguments).Select(a => a.Expression.ToString());
                    string? rowSkip = Named(arguments, "Skip")?.Expression.ToString();
                    file.AppendLine($"{Body}__run.Add(new object[] {{ {string.Join(", ", values)} }}{(rowSkip is null ? "" : ", skip: " + rowSkip)});");
                    break;
                case "MemberData":
                    file.AppendLine($"{Body}__run.AddRows({Literal(MemberName(arguments[0].Expression))}, () => {MemberSource(cls, arguments, index)});");
                    break;
            }
        }

        bool isStatic = method.Modifiers.Any(SyntaxKind.StaticKeyword) || cls.Modifiers.Any(SyntaxKind.StaticKeyword);
        bool isAsync = method.ReturnType.ToString() is "Task" or "ValueTask" or "System.Threading.Tasks.Task" or "System.Threading.Tasks.ValueTask";
        var nested = cls.Members.OfType<BaseTypeDeclarationSyntax>().Select(t => t.Identifier.Text).ToHashSet(StringComparer.Ordinal);
        string call = $"{(isStatic ? owner : "__instance")}.{method.Identifier.Text}{method.TypeParameterList?.ToString() ?? ""}({string.Join(", ", parameters.Select((p, i) => Argument(p, i, nested, owner)))})";
        string invoke = isAsync ? $"await {call};" : $"{call};";

        file.AppendLine($"{Body}foreach (object[] __row in __run.Rows())");
        file.AppendLine($"{Body}{{");
        file.AppendLine($"{Body}    try");
        file.AppendLine($"{Body}    {{");
        if (isStatic)
        {
            file.AppendLine($"{Body}        {invoke}");
        }
        else
        {
            file.AppendLine($"{Body}        var __instance = new {owner}();");
            file.AppendLine($"{Body}        try {{ {invoke} }} finally {{ (__instance as global::System.IDisposable)?.Dispose(); }}");
        }

        file.AppendLine($"{Body}        __run.Passed();");
        file.AppendLine($"{Body}    }}");
        file.AppendLine($"{Body}    catch (global::System.Exception __exception)");
        file.AppendLine($"{Body}    {{");
        file.AppendLine($"{Body}        __run.Failed(__exception);");
        file.AppendLine($"{Body}    }}");
        file.AppendLine($"{Body}}}");
        file.AppendLine();
        file.AppendLine($"{Body}await __run.CompleteAsync();");
        file.AppendLine("        }");
    }

    private static string Argument(ParameterSyntax parameter, int position, HashSet<string> nested, string owner)
    {
        string type = Qualify(parameter.Type!, nested, owner);
        if (parameter.Modifiers.Any(SyntaxKind.ParamsKeyword))
        {
            return $"__run.Params<{type[..^2]}>(__row, {position})";
        }

        return parameter.Default is { } fallback
            ? $"__run.Arg<{type}>(__row, {position}, ({type})({fallback.Value}))"
            : $"__run.Arg<{type}>(__row, {position})";
    }

    /// <summary>A parameter type that names a type nested in the test class, as seen from the generated class.</summary>
    private static string Qualify(TypeSyntax type, HashSet<string> nested, string owner)
    {
        TypeSyntax rewritten = type.ReplaceNodes(
            type.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>().Where(n => nested.Contains(n.Identifier.Text) && n.Parent is not QualifiedNameSyntax),
            (original, _) => SyntaxFactory.ParseTypeName($"{owner}.{original.Identifier.Text}"));
        return rewritten.ToString();
    }

    private static IEnumerable<string> Conditions(ClassDeclarationSyntax cls, List<AttributeArgumentSyntax> arguments, TypeIndex index)
    {
        string owner = TypeIndex.FullName(cls);
        TypeDeclarationSyntax? ownerType = cls;
        var positional = Positional(arguments);
        if (positional.Count > 0 && positional[0].Expression is TypeOfExpressionSyntax typeOf)
        {
            (owner, ownerType) = index.Resolve(typeOf.Type.ToString());
            positional = positional.Skip(1).ToList();
        }

        foreach (AttributeArgumentSyntax argument in positional)
        {
            string member = MemberName(argument.Expression);
            // A private condition member can't be read from the generated class; an expression-bodied one is read
            // through its expression instead.
            if (ownerType is not null && index.Find(ownerType, member) is PropertyDeclarationSyntax { ExpressionBody: { } body } property
                && !property.Modifiers.Any(m => m.IsKind(SyntaxKind.PublicKeyword) || m.IsKind(SyntaxKind.InternalKeyword)))
            {
                yield return body.Expression.ToString();
            }
            else
            {
                yield return $"{owner}.{member}";
            }
        }
    }

    private static string MemberSource(ClassDeclarationSyntax cls, List<AttributeArgumentSyntax> arguments, TypeIndex index)
    {
        string member = MemberName(arguments[0].Expression);
        string owner = TypeIndex.FullName(cls);
        TypeDeclarationSyntax? ownerType = cls;
        if (Named(arguments, "MemberType")?.Expression is TypeOfExpressionSyntax typeOf)
        {
            (owner, ownerType) = index.Resolve(typeOf.Type.ToString());
        }

        var extra = Positional(arguments).Skip(1).Select(a => a.Expression.ToString()).ToList();
        MemberDeclarationSyntax? declaration = ownerType is null ? null : index.Find(ownerType, member);
        return declaration is MethodDeclarationSyntax || extra.Count > 0
            ? $"{owner}.{member}({string.Join(", ", extra)})"
            : $"{owner}.{member}";
    }

    private static List<AttributeArgumentSyntax> Positional(List<AttributeArgumentSyntax> arguments) =>
        arguments.Where(a => a.NameEquals is null && a.NameColon is null).ToList();

    private static AttributeArgumentSyntax? Named(List<AttributeArgumentSyntax> arguments, string name) =>
        arguments.FirstOrDefault(a => a.NameEquals?.Name.Identifier.Text == name);

    private static IEnumerable<AttributeSyntax> Attributes(MemberDeclarationSyntax member) =>
        member.AttributeLists.SelectMany(list => list.Attributes);

    private static string Name(AttributeSyntax attribute)
    {
        string name = attribute.Name.ToString().Split('.')[^1];
        return name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name;
    }

    private static string MemberName(ExpressionSyntax expression) => expression switch
    {
        InvocationExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "nameof" } } nameOf =>
            nameOf.ArgumentList.Arguments[0].Expression.ToString().Split('.')[^1],
        LiteralExpressionSyntax literal => literal.Token.ValueText,
        _ => throw new InvalidDataException($"A member name must be nameof(...) or a string: {expression}"),
    };

    private static string RowList(IReadOnlyList<int>? rows) =>
        rows is null || rows.Count == 0 ? "global::System.Array.Empty<int>()" : $"new int[] {{ {string.Join(", ", rows)} }}";

    private static string Literal(string value) => SymbolDisplay.FormatLiteral(value, quote: true);

    /// <summary>The upstream files' types by simple name, for <c>typeof(...)</c> in conditions and member data.</summary>
    private sealed class TypeIndex(IEnumerable<SyntaxTree> trees)
    {
        private readonly Dictionary<string, List<TypeDeclarationSyntax>> _types = trees
            .SelectMany(t => t.GetRoot().DescendantNodes().OfType<TypeDeclarationSyntax>())
            .GroupBy(t => t.Identifier.Text, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        public (string Name, TypeDeclarationSyntax? Declaration) Resolve(string typeName)
        {
            string simple = typeName.Split('.')[^1];
            return _types.TryGetValue(simple, out var declarations)
                ? (FullName(declarations[0]), declarations[0])
                : (typeName.Contains('.') || typeName.StartsWith("global::", StringComparison.Ordinal) ? typeName : "global::" + KnownType(typeName), null);
        }

        public MemberDeclarationSyntax? Find(TypeDeclarationSyntax type, string member) =>
            _types.GetValueOrDefault(type.Identifier.Text, [type])
                .SelectMany(t => t.Members)
                .FirstOrDefault(m => m switch
                {
                    MethodDeclarationSyntax method => method.Identifier.Text == member,
                    PropertyDeclarationSyntax property => property.Identifier.Text == member,
                    FieldDeclarationSyntax field => field.Declaration.Variables.Any(v => v.Identifier.Text == member),
                    _ => false,
                });

        /// <summary>Test-utility types upstream names without a namespace in conditions.</summary>
        private static string KnownType(string simpleName) => simpleName switch
        {
            "PlatformDetection" => "System.PlatformDetection",
            "RemoteExecutor" => "Microsoft.DotNet.RemoteExecutor.RemoteExecutor",
            _ => simpleName,
        };

        public static string FullName(TypeDeclarationSyntax type)
        {
            var parts = new List<string> { type.Identifier.Text };
            for (SyntaxNode? parent = type.Parent; parent is not null; parent = parent.Parent)
            {
                if (parent is TypeDeclarationSyntax outer)
                {
                    parts.Insert(0, outer.Identifier.Text);
                }
                else if (parent is BaseNamespaceDeclarationSyntax ns)
                {
                    parts.Insert(0, ns.Name.ToString());
                }
            }

            return "global::" + string.Join(".", parts);
        }
    }
}
