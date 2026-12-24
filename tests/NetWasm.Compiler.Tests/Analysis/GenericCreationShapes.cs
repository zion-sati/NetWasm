// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis;

using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

// A RuntimeType.CreateInstanceForAnotherGenericParameter call over constant types, the definitions its constructor
// resolution reads and the fakes that stand for them.
internal static class GenericCreationShapes
{
    public static readonly AssemblyIdentity CoreLib = new("System.Private.CoreLib");
    public static readonly EntityKey RuntimeTypeKey = new(CoreLib, 0x02000020);
    public static readonly EntityKey HelperKey = new(CoreLib, 0x02000030);
    public static readonly EntityKey ConstructorKey = new(CoreLib, 0x06000300);
    public static readonly EntityKey OtherConstructorKey = new(CoreLib, 0x06000301);
    public static readonly CliTypeIdentity RuntimeType = CliTypeIdentity.Named(CoreLib, "System", "RuntimeType", false);
    public static readonly CliTypeIdentity Helper = CliTypeIdentity.Named(CoreLib, "System.Collections.Generic", "GenericArraySortHelper`1", false);
    public static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(CoreLib, "Fixture", "Pair`2", false);
    public static readonly CliTypeIdentity Int32 = CliTypeIdentity.Named(CoreLib, "System", "Int32", true);
    public static readonly CliTypeIdentity Text = CliTypeIdentity.Named(CoreLib, "System", "String", false);

    // GenericArraySortHelper`1, or Pair`2 for two arguments.
    public static TypeDefinitionModel Definition(int arity) =>
        new(HelperKey, arity == 2 ? "Fixture" : "System.Collections.Generic", arity == 2 ? "Pair`2" : "GenericArraySortHelper`1",
            false, [], [OtherConstructorKey, ConstructorKey])
        {
            GenericArity = arity,
        };

    public static MethodDefinitionModel Constructor() =>
        new(ConstructorKey, HelperKey, ".ctor", false, MethodSignatureModel.Create(CliValueKind.Void), 0) { IsPublic = true };

    public static MethodInstanceModel Creation(string name = "CreateInstanceForAnotherGenericParameter", bool isStatic = true,
        EntityKey? declaringType = null, int parameters = 3)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference,
            [.. Enumerable.Repeat(CliValueKind.ManagedReference, parameters)]);
        return new(new(new(CoreLib, 0x06000200), declaringType ?? RuntimeTypeKey, name, isStatic, signature, parameters),
            RuntimeType, [], signature);
    }

    public static CilMethodBody CreationBody(CliTypeIdentity generic, CliTypeIdentity first, CliTypeIdentity? second, CilInstruction? call = null)
    {
        var instructions = new List<CilInstruction>
        {
            Instruction(0, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(generic)),
            Instruction(1, CilOperation.MaterializeType),
            Instruction(2, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(first)),
            Instruction(3, CilOperation.MaterializeType),
        };
        if (second is null)
        {
            instructions.Add(Instruction(4, CilOperation.LoadNull));
        }
        else
        {
            instructions.Add(Instruction(4, CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(second)));
            instructions.Add(Instruction(5, CilOperation.MaterializeType));
        }
        var offset = instructions.Count;
        instructions.Add((call ?? Instruction(offset, CilOperation.Call, new CilOperand.MethodInstance(Creation()))) with
        {
            Offset = offset,
            NextOffset = offset + 1,
        });
        instructions.Add(Instruction(offset + 1, CilOperation.Return));
        return Body([.. instructions]);
    }

    public sealed class Symbols : ISymbolFormatter
    {
        public string Format(EntityKey key) => key == RuntimeTypeKey ? "System.RuntimeType" : "System.Collections.Generic.Helper";

        public string Format(MethodDefinitionModel method) => method.Name;
    }

    public sealed class Definitions(TypeDefinitionModel definition) : ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => definition;
    }

    // The definition's other method is a static constructor; its instance constructor is the one given.
    public sealed class Methods(MethodDefinitionModel constructor) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => key == ConstructorKey
            ? constructor
            : constructor with { Key = key, Name = ".cctor", IsStatic = true };
    }

    public sealed class Instances : IMethodInstanceResolver
    {
        public int Token { get; private set; }

        public CliGenericContext? Context { get; private set; }

        public MethodInstanceModel ResolveMethodInstance(
            AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
        {
            Token = metadataToken;
            Context = genericContext;
            var signature = MethodSignatureModel.Create(CliValueKind.Void);
            return new(new(new(source, metadataToken), HelperKey, ".ctor", false, signature, 0), Helper, [], signature);
        }
    }

    public sealed class Constraints(bool satisfied) : IClosedGenericConstraintClassifier
    {
        public bool Satisfies(CliTypeIdentity type) => satisfied;
    }

    public sealed class UnbuiltGraph : NetWasm.Compiler.ControlFlow.IControlFlowGraphBuilder
    {
        public NetWasm.Compiler.ControlFlow.ControlFlowGraph Build(CilMethodBody body) => throw new InvalidOperationException("built");
    }
}
