// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.RepeatedTests;

// static void Run(int, object), with two int locals, a long one and a double one.
internal static class RepeatedTestKit
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Int64 = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    private static readonly CliTypeIdentity Double = CliTypeIdentity.Primitive("r8", CliValueKind.F8);

    internal static IControlFlowGraphBuilder Graphs { get; } = new ControlFlowGraphBuilderFactory().Create();

    internal static ITypedStackValidator Stacks { get; } =
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Program(), new Program(), new Program());

    internal static CilMethodBody Body(Func<CilBuilder, CilBuilder> write)
    {
        var signature = MethodSignatureModel.Create(CliTypeIdentity.FromStackKind(CliValueKind.Void), Int32,
            CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference));
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000001), "Run", true, signature, 1);
        return new(method, 8, [CliValueKind.I4, CliValueKind.I4, CliValueKind.I8, CliValueKind.F8], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Int32, Int32, Int64, Double],
        };
    }

    internal static CilBuilder Get(this CilBuilder code, int local) => code.Local(CilOperation.LoadLocal, local);

    internal static CilBuilder Set(this CilBuilder code, int local) => code.Local(CilOperation.StoreLocal, local);

    internal static CilBuilder Argument(this CilBuilder code, int argument) => code.Local(CilOperation.LoadArgument, argument);

    internal static string Render(IEnumerable<CilInstruction> code) => string.Join(" ", code.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.ConstantI4 { Value: var value } => $"{instruction.Operation}:{value}",
        CilOperand.ConstantI8 { Value: var value } => $"{instruction.Operation}:{value}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}>{target}",
        _ => $"{instruction.Operation}",
    }));

    private sealed class Program : ITypeRepository, IFieldRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new KeyNotFoundException(key.ToString());

        public FieldDefinitionModel GetField(EntityKey key) => throw new KeyNotFoundException(key.ToString());

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new KeyNotFoundException(key.ToString());
    }
}
