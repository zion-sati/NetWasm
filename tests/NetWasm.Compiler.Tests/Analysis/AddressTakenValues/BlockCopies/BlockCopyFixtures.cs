// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.AddressTakenValues.BlockCopies;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues.BlockCopies;

internal sealed record CopySite(CopyScan Scan, int Copy, int Consumer, int StackLength);

// Bodies with one block copy, in the shapes the block copy folder and its parts are tested against, and what they are
// read through.
internal static class BlockCopyFixtures
{
    internal static readonly AssemblyIdentity Assembly = new("fixture");
    internal static readonly CliTypeIdentity Int32Local = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity Int64Local = CliTypeIdentity.Primitive("i8", CliValueKind.I8);
    internal static readonly CliTypeIdentity Float64Local = CliTypeIdentity.Primitive("r8", CliValueKind.F8);
    internal static readonly CliTypeIdentity Big = CliTypeIdentity.Named(Assembly, "Fixture", "Big", isValueType: true);
    internal static readonly CliTypeIdentity Sized = CliTypeIdentity.Named(Assembly, "Fixture", "Sized", isValueType: true);
    internal static readonly CliTypeIdentity Fielded = CliTypeIdentity.Named(Assembly, "Fixture", "Fielded", isValueType: true);
    internal static readonly CliTypeIdentity Pair = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "Fixture", "Pair`1", isValueType: true), [Int32Local]);
    internal static readonly CliTypeIdentity UnsafeType =
        CliTypeIdentity.Named(new AssemblyIdentity(CoreLibrary.Name), "System.Runtime.CompilerServices", "Unsafe", isValueType: false);
    internal static readonly EntityKey SizedKey = new(Assembly, 0x02000010);
    internal static readonly EntityKey FieldedKey = new(Assembly, 0x02000011);

    // Local 1 is the destination, local 0 the source and local 2 an int temporary.
    internal static CilMethodBody Copy(string shape) => shape switch
    {
        "sizeof through converted addresses" => Body([Big, Big, Int32Local], code => code
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.ConvertNativeUInt)
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.ConvertNativeUInt)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock).Return()),
        "constant through a conversion" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.ConvertNativeUInt).Op(CilOperation.CopyBlock).Return()),
        "constant through an unchecked conversion" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.ConvertNumeric, new CilOperand.NumericConversion(32, true, false, false, false))
            .Op(CilOperation.CopyBlock).Return()),
        "volatile copy" => Body([Big, Big, Int32Local], code => code
            .Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.Volatile).Op(CilOperation.CopyBlock).Return()),
        // The destination (local 1) is a long, whose eight bytes the length covers; the source a double.
        "copy between two types" => Body([Float64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.CopyBlock).Return()),
        "constant shorter than the local" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 4).Op(CilOperation.CopyBlock).Return()),
        "destination from either branch" => Body([Big, Big, Int32Local], code => Either(code,
                arm => arm.Local(CilOperation.LoadLocalAddress, 1))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big))
            .Op(CilOperation.CopyBlock).Return()),
        "converted destination from either branch" => Body([Big, Big, Int32Local], code => Either(code,
                arm => arm.Local(CilOperation.LoadLocalAddress, 1))
            .Op(CilOperation.ConvertNativeUInt).Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock).Return()),
        "viewed destination from either branch" => Body([Big, Big, Int32Local], code => Either(code,
                arm => arm.Local(CilOperation.LoadLocalAddress, 1))
            .Op(CilOperation.Call, Method(UnsafeType, "AsRef", 1, [Big])).Local(CilOperation.LoadLocalAddress, 0)
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock).Return()),
        "length from either branch" => Body([Int64Local, Int64Local, Int32Local], code => Either(Addresses(code),
                arm => arm.Op(CilOperation.LoadInt32, 8))
            .Op(CilOperation.CopyBlock).Return()),
        "converted length from either branch" => Body([Int64Local, Int64Local, Int32Local], code => Either(Addresses(code),
                arm => arm.Op(CilOperation.LoadInt32, 8))
            .Op(CilOperation.ConvertNativeUInt).Op(CilOperation.CopyBlock).Return()),
        "addresses through AsRef" => Body([Big, Big, Int32Local], code => code
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Call, Method(UnsafeType, "AsRef", 1, [Big]))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Call, Method(UnsafeType, "AsRef", 1, [Big]))
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock).Return()),
        "addresses through AsPointer" => Body([Big, Big, Int32Local], code => code
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Call, Method(UnsafeType, "AsPointer", 1, [Big]))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Call, Method(UnsafeType, "AsPointer", 1, [Big]))
            .Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big)).Op(CilOperation.CopyBlock).Return()),
        // A length that is an address localloc returns is no size the folder knows.
        "length a localloc's address" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.LocalAllocate).Op(CilOperation.CopyBlock).Return()),
        "length a converted localloc address" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.LocalAllocate).Op(CilOperation.ConvertNativeUInt)
            .Op(CilOperation.CopyBlock).Return()),
        "address through a one-type As" => Body([Big, Big, Int32Local], code => code
            .Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Call, Method(UnsafeType, "As", 1, [Big]))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big))
            .Op(CilOperation.CopyBlock).Return()),
        "address through another method" => Body([Big, Big, Int32Local], code => code
            .Local(CilOperation.LoadLocalAddress, 1)
            .Op(CilOperation.Call, Method(CliTypeIdentity.Named(Assembly, "Fixture", "Views", isValueType: false), "AsRef", 1, [Big]))
            .Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.SizeOf, new CilOperand.TypeIdentity(Big))
            .Op(CilOperation.CopyBlock).Return()),
        "Unsafe.SizeOf" => Body([Big, Big, Int32Local], code => Addresses(code)
            .Op(CilOperation.Call, SizeOf([Big])).Op(CilOperation.CopyBlock).Return()),
        "Unsafe.SizeOf without its type" => Body([Big, Big, Int32Local], code => Addresses(code)
            .Op(CilOperation.Call, SizeOf([])).Op(CilOperation.CopyBlock).Return()),
        // A length duplicated to keep a copy is a dup's lower value, which the walk back does not take as found.
        "length duplicated" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.Duplicate).Local(CilOperation.StoreLocal, 2)
            .Op(CilOperation.CopyBlock).Return()),
        "length through a temporary" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code
                .Op(CilOperation.LoadInt32, 8).Local(CilOperation.StoreLocal, 2))
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock).Return()),
        "temporary stored twice" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code
                .Op(CilOperation.LoadInt32, 8).Local(CilOperation.StoreLocal, 2)
                .Op(CilOperation.LoadInt32, 8).Local(CilOperation.StoreLocal, 2))
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock).Return()),
        "temporary read twice" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code
                .Op(CilOperation.LoadInt32, 8).Local(CilOperation.StoreLocal, 2).Local(CilOperation.LoadLocal, 2)
                .Op(CilOperation.Pop))
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock).Return()),
        "temporary whose address is taken" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code
                .Op(CilOperation.LoadInt32, 8).Local(CilOperation.StoreLocal, 2).Local(CilOperation.LoadLocalAddress, 2)
                .Op(CilOperation.Pop))
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock).Return()),
        "temporary read before its store" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code)
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock)
            .Op(CilOperation.LoadInt32, 8).Local(CilOperation.StoreLocal, 2).Return()),
        "branch target between the temporary's store and load" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(code
                .Op(CilOperation.LoadInt32, 8).Local(CilOperation.StoreLocal, 2)
                .Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "copy").Label("copy"))
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock).Return()),
        "temporary stored from either branch" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(Either(code,
                    arm => arm.Op(CilOperation.LoadInt32, 8))
                .Local(CilOperation.StoreLocal, 2))
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock).Return()),
        // The temporary is stored in one block, but what it converts arrives from either branch.
        "temporary converted from either branch" => Body([Int64Local, Int64Local, Int32Local], code => Addresses(Either(code,
                    arm => arm.Op(CilOperation.LoadInt32, 8))
                .Op(CilOperation.ConvertNativeUInt).Local(CilOperation.StoreLocal, 2))
            .Local(CilOperation.LoadLocal, 2).Op(CilOperation.CopyBlock).Return()),
        "constant for an instantiation" => Body([Pair, Pair, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 8).Op(CilOperation.CopyBlock).Return()),
        "constant of a field-less struct's declared size" => Body([Sized, Sized, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 16).Op(CilOperation.CopyBlock).Return()),
        "constant of a struct with an instance field" => Body([Fielded, Fielded, Int32Local], code => Addresses(code)
            .Op(CilOperation.LoadInt32, 16).Op(CilOperation.CopyBlock).Return()),
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    // The destination's address, then the source's.
    internal static CilBuilder Addresses(CilBuilder code) =>
        code.Local(CilOperation.LoadLocalAddress, 1).Local(CilOperation.LoadLocalAddress, 0);

    // if (argument 0) { arm } else { arm }: one value that two paths produce.
    internal static CilBuilder Either(CilBuilder code, Func<CilBuilder, CilBuilder> arm) =>
        arm(arm(code.Op(CilOperation.LoadArgument, new CilOperand.Index(0)).Branch(CilOperation.BranchIfTrue, "second"))
            .Branch(CilOperation.Branch, "joined").Label("second"))
            .Label("joined");

    internal static CilOperand.MethodInstance Method(CliTypeIdentity owner, string name, int arity, ImmutableArray<CliTypeIdentity> arguments)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedAddress, CliValueKind.ManagedAddress);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000010), new(Assembly, 0x02000020), name, true, signature, 1)
        {
            GenericArity = arity,
        };
        return new(new MethodInstanceModel(definition, owner, arguments, signature));
    }

    internal static CilOperand.MethodInstance SizeOf(ImmutableArray<CliTypeIdentity> arguments)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.I4);
        var definition = new MethodDefinitionModel(new(Assembly, 0x06000011), new(Assembly, 0x02000020), "SizeOf", true, signature, 1)
        {
            GenericArity = 1,
        };
        return new(new MethodInstanceModel(definition, UnsafeType, arguments, signature));
    }

    internal static WholeLocalBlockCopyFolder Folder()
    {
        var program = new Program();
        return WholeLocalBlockCopyFolderFactory.Create(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(program, program, program),
            new OperandCalledMethodResolver(), program, program, enabled: true);
    }

    // The scan of a body with one block copy, the copy's index, the instruction its operands are read from and the length of its stack.
    internal static CopySite Site(CilMethodBody body)
    {
        var program = new Program();
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var entryStacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator())
            .Create(program, program, program).Validate(graph).InstructionEntryStacks;
        var instructions = body.Instructions;
        var copy = instructions.ToList().FindIndex(static instruction => instruction.Operation == CilOperation.CopyBlock);
        var consumer = copy > 0 && instructions[copy - 1].Operation is CilOperation.Unaligned or CilOperation.Volatile ? copy - 1 : copy;
        return new(new CopyScan(new StackSlotProducers(body, entryStacks), instructions, new SlotAccessCounter().Count(instructions)),
            copy, consumer, entryStacks[instructions[copy].Offset].Length);
    }

    internal static CilMethodBody Body(CliTypeIdentity[] locals, Func<CilBuilder, CilBuilder> write)
    {
        var method = new MethodDefinitionModel(new(Assembly, 0x06000001), new(Assembly, 0x02000100), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4), 1);
        return new(method, 8, [.. locals.Select(static local => local.StackKind)], write(new CilBuilder()).Build())
        {
            LocalSignatureTypes = [.. locals],
        };
    }

    internal sealed class OperandCalledMethodResolver : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) =>
            instruction.Operand is CilOperand.MethodInstance method ? method.Value : null;
    }

    // Sized declares 16 bytes and has only a static and a literal field (the literal
    // read as not static, so its own test decides); Fielded declares 16 bytes and has
    // an instance field.
    internal sealed class Program : ITypeDefinitionResolver, IFieldRepository, ITypeRepository, IMethodRepository
    {
        private static readonly EntityKey StaticField = new(Assembly, 0x04000001);
        private static readonly EntityKey LiteralField = new(Assembly, 0x04000002);
        private static readonly EntityKey InstanceField = new(Assembly, 0x04000003);

        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => identity.Equals(Sized)
            ? new(SizedKey, "Fixture", "Sized", true, [StaticField, LiteralField], []) { DeclaredSize = 16 }
            : new(FieldedKey, "Fixture", "Fielded", true, [InstanceField], []) { DeclaredSize = 16 };

        public FieldDefinitionModel GetField(EntityKey key) => key == StaticField
            ? new(key, SizedKey, "Shared", CliValueKind.I4, true)
            : key == LiteralField
                ? new(key, SizedKey, "Limit", CliValueKind.I4, false) { IsLiteral = true }
                : new(key, FieldedKey, "Value", CliValueKind.I4, false);

        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => throw new NotSupportedException();

        public MethodDefinitionModel GetMethod(EntityKey key) => throw new NotSupportedException();
    }
}
