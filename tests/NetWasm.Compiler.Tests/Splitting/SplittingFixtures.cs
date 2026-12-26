// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Splitting;

// The methods of one assembly, and a snapshot that holds them.
internal static class SplittingFixtures
{
    public static readonly AssemblyIdentity Assembly = new("Splitting");

    public static ISymbolFormatter Symbols { get; } = new Names();

    public static CompilationPreparation Preparation { get; } = EmissionFixtures.Preparation(ValidationTestData.Program());

    public static EntityKey Key(int row) => new(Assembly, 0x06000000 | row);

    public static MethodDefinitionModel Method(int row, string name, CliValueKind returns = CliValueKind.Void) =>
        new(Key(row), new EntityKey(Assembly, 0x02000001), name, true, MethodSignatureModel.Create(returns), 1);

    public static MethodInstanceModel Instance(MethodDefinitionModel method) =>
        new(method, CliTypeIdentity.Named(Assembly, "", "Owner", false), [], method.Signature);

    public static ManagedMethodBody Body(int row)
    {
        var method = Method(row, $"Method{row}");
        return ValidationTestData.ManagedMethodBody([new CilInstruction(0, 1, CilOperation.Return, new CilOperand.None())], method, Instance(method));
    }

    public static MetadataCompilationSnapshot Metadata(params MethodDefinitionModel[] methods) =>
        new([], Assembly, [], [.. methods], [.. methods]);

    private sealed class Names : ISymbolFormatter
    {
        public string Format(EntityKey key) => throw new NotSupportedException();

        public string Format(MethodDefinitionModel method) => $"Owner.{method.Name}";
    }
}
