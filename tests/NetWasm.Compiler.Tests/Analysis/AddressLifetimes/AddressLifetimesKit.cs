// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.CalleeAnswers;
using NetWasm.Compiler.Analysis.FieldLoadReuse;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests.Analysis.AddressLifetimes;

// struct Cell { int value; nint number; }, ref struct View { ref int first; int length; } and
// ref struct Pair { View left; int count; }; methods over them, whose bodies have the locals ref int, View, nint, int and Pair.
internal static class AddressLifetimesKit
{
    private static readonly AssemblyIdentity Assembly = new("fixture");
    private static readonly Dictionary<EntityKey, FieldDefinitionModel> Declared = [];

    internal const int AddressLocal = 0;
    internal const int ViewLocal = 1;
    internal const int NativeLocal = 2;
    internal const int IntLocal = 3;
    internal const int PairLocal = 4;

    internal static readonly CliTypeIdentity Void = CliTypeIdentity.FromStackKind(CliValueKind.Void);
    internal static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Native = CliTypeIdentity.FromStackKind(CliValueKind.NativeInt);
    internal static readonly CliTypeIdentity Object = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference);
    internal static readonly CliTypeIdentity Cell = CliTypeIdentity.Named(Assembly, "Fixture", "Cell", true);
    internal static readonly CliTypeIdentity View = CliTypeIdentity.Named(Assembly, "Fixture", "View", true);
    internal static readonly CliTypeIdentity Pair = CliTypeIdentity.Named(Assembly, "Fixture", "Pair", true);
    internal static readonly CliTypeIdentity Owner = CliTypeIdentity.Named(Assembly, "Fixture", "Owner", false);

    internal static readonly CilOperand Value = Field(1, 1, "value", Int32);
    internal static readonly CilOperand Number = Field(2, 1, "number", Native);
    internal static readonly CilOperand First = Field(3, 2, "first", To(Int32));
    internal static readonly CilOperand Length = Field(4, 2, "length", Int32);
    internal static readonly CilOperand Left = Field(5, 3, "left", View);
    internal static readonly CilOperand Count = Field(6, 3, "count", Int32);

    internal static Facts Types { get; } = new();

    internal static AddressCarrierClassifier Carriers { get; } = new(Types);

    internal static AccessedFieldReader Fields { get; } = new(Types);

    internal static Calls Called { get; } = new();

    internal static ArgumentTypeReader ArgumentTypes { get; } = new();

    internal static PartAccessDecider Parts { get; } = new(Fields, Types, Called, ArgumentTypes);

    internal static GivenArgumentTypeReader Given { get; } = new(ArgumentTypes);

    internal static IControlFlowGraphBuilder Graphs { get; } = new ControlFlowGraphBuilderFactory().Create();

    internal static ITypedStackValidator Stacks { get; } =
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(Types, Types, Types);

    internal static RetypedCarrierFinder Retyped { get; } =
        new(Carriers, ArgumentTypes, new StructFieldUseReader(Graphs, new StackEffectResolver(Called), Called, Fields, Parts, new ReversePostorderPlacer()), Fields, Called);

    internal static CliTypeIdentity To(CliTypeIdentity type) => CliTypeIdentity.ManagedByReference(type);

    // A static method, or one of the struct or class declaring it.
    internal static MethodInstanceModel Method(
        int token, CliTypeIdentity result, CliTypeIdentity[] parameters, CliTypeIdentity? declaring = null, bool external = false, string? name = null)
    {
        var signature = MethodSignatureModel.Create(result, parameters);
        return new(new(new(Assembly, 0x06000000 + token), Key(declaring ?? Owner), name ?? $"M{token}", declaring is null, signature, external ? 0 : 1),
            declaring ?? Owner, [], signature);
    }

    internal static MethodInstanceModel Constructor(int token, params CliTypeIdentity[] parameters) => Method(token, Void, parameters, View, name: ".ctor");

    internal static CilMethodBody BodyOf(MethodInstanceModel method, Func<CilBuilder, CilBuilder> write) => new(method.Definition, 8,
        [CliValueKind.ManagedAddress, CliValueKind.ValueType, CliValueKind.NativeInt, CliValueKind.I4, CliValueKind.ValueType],
        write(new CilBuilder()).Build())
    {
        LocalSignatureTypes = [To(Int32), View, Native, Int32, Pair],
        MethodInstance = method,
    };

    // The method's body as its one block.
    internal static AddressedCode Code(MethodInstanceModel method, Func<CilBuilder, CilBuilder> write, bool constructed = false)
    {
        var body = BodyOf(method, write);
        return new(new(method, constructed), new(body, Stacks.Validate(Graphs.Build(body)).InstructionEntryStacks), 0, body.Instructions);
    }

    // The instructions of the method the detector stops at.
    internal static string Detected(IAddressEscapeDetector detector, AddressedCode code) => string.Join(" ",
        Enumerable.Range(0, code.Block.Length).Where(index => detector.Detect(code, index)).Select(index => code.Block[index].Operation));

    internal static CilBuilder Argument(this CilBuilder code, int argument) => code.Local(CilOperation.LoadArgument, argument);

    internal static CilBuilder Get(this CilBuilder code, int local) => code.Local(CilOperation.LoadLocal, local);

    internal static CilBuilder Set(this CilBuilder code, int local) => code.Local(CilOperation.StoreLocal, local);

    internal static CilBuilder Of(this CilBuilder code, int local) => code.Local(CilOperation.LoadLocalAddress, local);

    internal static CilBuilder Int(this CilBuilder code, int value) => code.Op(CilOperation.LoadInt32, value);

    internal static CilBuilder Drop(this CilBuilder code) => code.Op(CilOperation.Pop);

    internal static CilBuilder Typed(this CilBuilder code, CilOperation operation, CliTypeIdentity type) =>
        code.Op(operation, new CilOperand.TypeIdentity(type));

    internal static CilBuilder Call(this CilBuilder code, MethodInstanceModel method, CilOperation operation = CilOperation.Call) =>
        code.Op(operation, new CilOperand.MethodInstance(method));

    private static EntityKey Key(CliTypeIdentity type) => new(Assembly, 0x02000000 + (type == Cell ? 1 : type == View ? 2 : type == Pair ? 3 : 4));

    private static CilOperand.Entity Field(int token, int owner, string name, CliTypeIdentity type)
    {
        var key = new EntityKey(Assembly, 0x04000000 + token);
        Declared.Add(key, new(key, new(Assembly, 0x02000000 + owner), name, type.StackKind, false) { SignatureType = type });
        return new CilOperand.Entity(key);
    }

    internal sealed class Facts : ITypeRepository, IFieldRepository, IMethodRepository, ITypeDefinitionResolver
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) =>
            new(key, "Fixture", $"T{key.MetadataToken}", key.MetadataToken != 0x02000004, [], []) { IsByRefLike = key.MetadataToken is 0x02000002 or 0x02000003 };

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => GetTypeDefinition(Key(identity));

        public FieldDefinitionModel GetField(EntityKey key) => Declared[key];

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new KeyNotFoundException(key.ToString());
    }

    internal sealed class Calls : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;
    }

    internal sealed class Bodies(params CilMethodBody[] bodies) : ICalleeMethodBodyReader
    {
        public bool TryReadMethodBody(MethodDefinitionModel method, [NotNullWhen(true)] out CilMethodBody? body)
        {
            body = bodies.FirstOrDefault(candidate => candidate.Method.Key == method.Key);
            return body is not null;
        }

        public bool TryReadMethodBody(MethodInstanceModel method, [NotNullWhen(true)] out CilMethodBody? body) =>
            TryReadMethodBody(method.Definition, out body);
    }

    internal sealed class Answers<TQuestion>(params TQuestion[] affirmed) : ISpreadingAnswerReader<TQuestion>
        where TQuestion : IEquatable<TQuestion>
    {
        public bool Read(TQuestion question) => affirmed.Contains(question);
    }
}
