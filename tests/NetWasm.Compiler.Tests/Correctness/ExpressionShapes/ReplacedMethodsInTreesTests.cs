// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness.ExpressionShapes;

// The compiler's own list of the methods it replaces at their calls says what the corpus must run in a tree, so a method
// added to that list needs a case here, or a reason why it has none.
public sealed partial class ReplacedMethodsInTreesTests
{
    private const int VisibilityMask = 7;
    private const int Public = 1;

    // Desktop has no answer to compare with: these types work in a JavaScript or component host only, desktop has no such
    // instructions, or a vector's length is the machine's.
    private static readonly HashSet<string> WithoutDesktopAnswer =
    [
        "System.Numerics.Vector",
        "System.Numerics.Vector`1",
        "System.Runtime.InteropServices.JavaScript.JSObject",
        "System.Runtime.InteropServices.JavaScript.JSSubscription",
        "System.Runtime.InteropServices.WebAssembly.CanonicalAbi",
        "System.Runtime.Intrinsics.Wasm.PackedSimd",
    ];

    // A tree runs hundreds of these the same way and only passes other values, so one case for each signature is enough.
    // The kind of a vector's lanes doesn't count: the vector is the same 16 bytes.
    private static readonly HashSet<string> OneCaseForEachSignature =
    [
        "System.Runtime.Intrinsics.Vector64",
        "System.Runtime.Intrinsics.Vector128",
        "System.Runtime.Intrinsics.Vector128`1",
    ];

    [Fact]
    public void EveryReplacedMethodATreeCanNameHasACase()
    {
        using var assets = TestAssets.Create();
        var program = assets.CompileOptimizedSource("ReplacedMethodsInTrees", $$"""
            using System;
            using System.Linq.Expressions;
            using System.Runtime.CompilerServices;
            using System.Runtime.Intrinsics;

            public static class Cases
            {
            {{ExpressionReplacedMethodsCorpusTests.Cases}}
            }
            """);
        using var metadata = MetadataCompilationTestFactory.Load(program, [assets.CoreLib]);
        var snapshot = metadata.Snapshot;
        var symbols = MetadataCompilationTestActors.Symbols(snapshot);
        var types = MetadataCompilationTestActors.Types(snapshot);
        var definitions = MetadataCompilationTestActors.TypeDefinitions(snapshot);
        var bodies = MetadataCompilationTestActors.MethodBodies(snapshot);
        var replaced = new RuntimeIntrinsicRegistry(symbols, snapshot.Methods);

        var named = snapshot.Methods
            .Where(method => symbols.Format(method.DeclaringType).StartsWith("Cases", StringComparison.Ordinal) && method.RelativeVirtualAddress != 0)
            .SelectMany(method => bodies.ReadMethodBody(method).Instructions)
            .Where(instruction => instruction.Operation == CilOperation.LoadMethodToken)
            .Select(instruction => Assert.IsType<CilOperand.MethodInstance>(instruction.Operand).Value.Definition)
            .Select(Case)
            .ToHashSet();
        var replacedMethods = snapshot.Methods.Where(method => replaced.TryGetIntrinsic(method.Key, out _) && CanBeNamed(method)).ToArray();

        var missing = replacedMethods
            .Where(method => !WithoutDesktopAnswer.Contains(symbols.Format(method.DeclaringType)))
            .Select(Case).Distinct().Where(name => !named.Contains(name)).Order(StringComparer.Ordinal);
        Assert.True(!missing.Any(), "No case runs these in a tree:\n" + string.Join("\n", missing));
        Assert.Equal([], WithoutDesktopAnswer.Concat(OneCaseForEachSignature).Except(replacedMethods.Select(method => symbols.Format(method.DeclaringType))));

        string Case(MethodDefinitionModel method)
        {
            var type = symbols.Format(method.DeclaringType);
            var signature = $"({string.Join(", ", method.Signature.ParameterSignatureTypes.Select(parameter => parameter.CanonicalName))})";
            return OneCaseForEachSignature.Contains(type)
                ? $"{type}: {Lanes().Replace(signature + " " + method.Signature.ReturnSignatureType.CanonicalName, "")}"
                : $"{type}.{method.Name}{signature}";
        }

        // C# names the method a class declared first, never the override.
        bool CanBeNamed(MethodDefinitionModel method) => method.IsPublic && (!method.IsVirtual || method.IsNewSlot) &&
            (types.GetTypeDefinition(method.DeclaringType).Attributes & VisibilityMask) == Public &&
            method.Signature.ParameterSignatureTypes.Append(method.Signature.ReturnSignatureType).All(IsATreeValue);

        // A tree holds no address, pointer or by-reference-like value, on desktop as here.
        bool IsATreeValue(CliTypeIdentity type) =>
            type.Shape is not (CliTypeShape.ManagedByReference or CliTypeShape.UnmanagedPointer or CliTypeShape.FunctionPointer) &&
            (type.StackKind != CliValueKind.ValueType || type.Shape is not (CliTypeShape.Named or CliTypeShape.GenericInstantiation) ||
                !definitions.ResolveTypeIdentity(type).IsByRefLike);
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Lanes();
}
