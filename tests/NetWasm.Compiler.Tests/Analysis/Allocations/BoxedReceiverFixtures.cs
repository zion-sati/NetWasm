// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

// The value type, the interface and the virtual method the boxed receiver tests share, and bodies that box the value to
// call the method on the box.
internal static class BoxedReceiverFixtures
{
    public static readonly AssemblyIdentity Assembly = new("BoxedReceiverFixture");
    public static readonly EntityKey ValueKey = new(Assembly, 0x02000001);
    public static readonly EntityKey ShapeKey = new(Assembly, 0x02000002);
    public static readonly CliTypeIdentity Value = CliTypeIdentity.Named(Assembly, "Fixture", "Value", true);
    public static readonly CliTypeIdentity Shape = CliTypeIdentity.Named(Assembly, "Fixture", "IShape", false);
    public static readonly MethodSignatureModel AreaSignature = MethodSignatureModel.Create(CliValueKind.I4, CliValueKind.I4);
    public static readonly MethodDefinitionModel Declaration =
        new(new(Assembly, 0x06000001), ShapeKey, "Area", false, AreaSignature, 0) { IsVirtual = true, IsAbstract = true };
    public static readonly MethodDefinitionModel Implementation =
        new(new(Assembly, 0x06000002), ValueKey, "Area", false, AreaSignature, 1) { IsVirtual = true };
    public static readonly CilOperand Area = new CilOperand.MethodInstance(new(Declaration, Shape, [], AreaSignature));

    public static CilInstruction I(int offset, CilOperation operation, CilOperand? operand = null) =>
        new(offset, offset + 1, operation, operand ?? new CilOperand.None());

    public static CilMethodBody Body(params CilInstruction[] instructions) =>
        new(Implementation, 4, [CliValueKind.I4], [.. instructions]);

    // `Value` boxed, cast to `IShape`, given an argument plus 2, and `Area` called on the box.
    public static CilMethodBody ReceiverBody() => Body(
        I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(1, CilOperation.Box, new CilOperand.TypeIdentity(Value)),
        I(2, CilOperation.CastClass, new CilOperand.TypeIdentity(Shape)),
        I(3, CilOperation.LoadArgument, new CilOperand.Index(1)),
        I(4, CilOperation.LoadInt32, new CilOperand.ConstantI4(2)),
        I(5, CilOperation.Add),
        I(6, CilOperation.CallVirtual, Area),
        I(7, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)),
        I(8, CilOperation.Return),
        I(9, CilOperation.Return));

    // What the finder and the rule resolve their questions with: a value type that is, or is not, an enum, a method
    // implementation, and whether a cast of the value to the interface can fail.
    internal sealed class Environment(MethodDefinitionModel? implementation = null, bool assignable = true, bool isEnum = false,
        bool handsOut = false) :
        ITypeDefinitionResolver, IMethodRepository, ICalledMethodResolver, IReceiverReferenceClassifier, IConstrainedCallTargetResolver
    {
        internal TestTypeRelationshipClassifier Relationships { get; } = new(assignable);

        internal List<MethodInstanceModel> Asked { get; } = [];

        internal BoxedReceiverSiteFinder Finder() =>
            new(this, this, new NullableTypeResolver(), Relationships, new StackEffectResolver(this), new NonFallthroughEntryFinder());

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) =>
            new(ValueKey, "Fixture", "Value", true, [], [Implementation.Key]) { IsEnum = isEnum };

        public bool HandsOut(MethodInstanceModel method)
        {
            Asked.Add(method);
            return handsOut;
        }

        public MethodDefinitionModel GetMethod(EntityKey key) => Declaration;

        public MethodInstanceModel? Resolve(CilInstruction instruction) => instruction.Operand switch
        {
            CilOperand.MethodInstance call => call.Value,
            CilOperand.Entity => new(Declaration, Shape, [], AreaSignature),
            _ => null,
        };

        public MethodDefinitionModel Resolve(ConstrainedCallTargetRequest request)
        {
            Assert.Equal(Value, request.ConstrainedType);
            Assert.Same(Declaration, request.Declaration);
            Assert.Equal(AreaSignature, request.CallSignature);
            return implementation ?? Implementation;
        }
    }
}
