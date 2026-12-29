// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DelegateTargets;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.DelegateTargets;

// static int Run(Func f, Func g), with three object locals and an int local, whose delegates are known where a test says so, and
// the fields of System.Delegate and of a program's own Delegate.
internal static class DelegateTargetTestKit
{
    internal static readonly AssemblyIdentity CoreLib = new(CoreLibrary.Name);
    internal static readonly AssemblyIdentity Program = new("fixture");
    internal static readonly EntityKey Target = new(CoreLib, 0x04000001);
    internal static readonly EntityKey Other = new(CoreLib, 0x04000002);
    internal static readonly EntityKey OwnTarget = new(Program, 0x04000003);
    internal static readonly CliTypeIdentity Func = CliTypeIdentity.Named(CoreLib, "System", "Func", false);
    private static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);

    // A lambda of a class or a struct, or a static method.
    internal static KnownDelegateObject Delegate(bool isStatic = false, bool isValueType = false)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
        return new(Func, new(new(new(Program, 0x06000009), new(Program, 0x02000009), "Lambda", isStatic, signature, 1),
            CliTypeIdentity.Named(Program, "Fixture", "Closure", isValueType), [], signature));
    }

    internal static CilMethodBody Body(Func<CilBuilder, CilBuilder> write, params KnownArgument[] known) =>
        Body(write, known.Length == 0 ? null : KnownArgumentSet.Of(known));

    internal static CilMethodBody Body(Func<CilBuilder, CilBuilder> write, KnownArgumentSet? known, ImmutableHashSet<int>? pinned = null)
    {
        var signature = new MethodSignatureModel(CliTypeIdentity.FromStackKind(CliValueKind.Void), [Func, Func]);
        var method = new MethodDefinitionModel(new(Program, 0x06000001), new(Program, 0x02000001), "Run", true, signature, 1);
        return new(method, 8, [CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4],
            write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [Object, Object, Object, Int32],
            PinnedLocals = pinned ?? [],
            MethodInstance = new MethodInstanceModel(method, CliTypeIdentity.Named(Program, "Fixture", "Owner", false), [], signature)
            {
                KnownArguments = known,
            },
        };
    }

    internal static CilBuilder Load(this CilBuilder code, int argument, int local, EntityKey? field = null) => code
        .Local(CilOperation.LoadArgument, argument).Op(CilOperation.LoadField, new CilOperand.Entity(field ?? Target))
        .Local(CilOperation.StoreLocal, local);

    // The target loaded, and three instructions that check the number after it on the stack and throw where it is not zero.
    internal static CilBuilder LoadPastACheck(this CilBuilder code, int argument, int local, string label) => code
        .Local(CilOperation.LoadArgument, argument).Op(CilOperation.LoadField, new CilOperand.Entity(Target))
        .Local(CilOperation.LoadLocal, 3).Branch(CilOperation.BranchIfFalse, label).Op(CilOperation.LoadNull).Op(CilOperation.Throw).Label(label)
        .Local(CilOperation.StoreLocal, local);

    internal static DelegateTargetLoadFinder Finder() =>
        new(new Repository(), new Repository(), new BranchTargetFinder(), Graphs, Stacks(new Repository()));

    internal static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();

    internal static ITypedStackValidator Stacks(Repository program) =>
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program);

    internal static string Render(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}>{target}",
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        _ => $"{instruction.Operation}",
    }));

    internal sealed class Repository : ITypeRepository, IFieldRepository, IMethodRepository
    {
        private static readonly EntityKey Delegates = new(CoreLib, 0x02000001);
        private static readonly EntityKey OwnDelegates = new(Program, 0x02000002);

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "System", "Delegate", false, [], []);

        public FieldDefinitionModel GetField(EntityKey key) => new(key, key == OwnTarget ? OwnDelegates : Delegates,
            key == Other ? "_method" : "_target", CliValueKind.ManagedReference, false);

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new InvalidOperationException();
    }
}
