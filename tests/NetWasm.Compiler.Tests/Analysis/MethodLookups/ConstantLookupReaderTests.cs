// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class ConstantLookupReaderTests
{
    private const LookupArgument Name = LookupArgument.Name;
    private const LookupArgument Flags = LookupArgument.Flags;
    private const LookupArgument Null = LookupArgument.Null;
    private const LookupArgument ReturnType = LookupArgument.ReturnType;
    private const LookupArgument Types = LookupArgument.Types;

    private static readonly CliTypeIdentity Box = CliTypeIdentity.Named(LookupWorld.Assembly, "Test", "Box", isValueType: false);
    private static readonly EntityKey SystemType = new(LookupWorld.Assembly, 0x02000001);
    private static readonly EntityKey Other = new(LookupWorld.Assembly, 0x02000002);
    private static readonly EntityKey EmptyArray = new(LookupWorld.Assembly, 0x02000003);

    private readonly Symbols _symbols = new();

    [Fact]
    public void ReadsAMethodsNameFlagsAndParameterTypes()
    {
        var code = Receiver().Name("Run").Int(LookupFlags.Instance).Null().NewArray(2).Element(0, LookupWorld.Int)
            .Copy().Int(1).Type(LookupWorld.Text).Call(Method("MakeByRefType", SystemType), pops: 1).Store().Null();

        var read = Read(code, MemberLookupKind.Method, Name, Flags, Null, Types, Null)!;

        Assert.Equal(2, read.First);
        Assert.Equal((MemberLookupKind.Method, "Run", LookupFlags.Instance, null),
            (read.Lookup.Kind, read.Lookup.Name, read.Lookup.Flags, read.Lookup.ReturnType));
        Assert.Equal([LookupWorld.Int, CliTypeIdentity.ManagedByReference(LookupWorld.Text)], read.Lookup.Parameters);
    }

    [Fact]
    public void ANameAloneLooksForThePublicMembers()
    {
        var read = Read(Receiver().Name("Value"), MemberLookupKind.Field, Name)!;

        Assert.Equal((MemberLookupKind.Field, "Value", LookupFlags.Default, null),
            (read.Lookup.Kind, read.Lookup.Name, read.Lookup.Flags, read.Lookup.ReturnType));
        Assert.Empty(read.Lookup.Parameters);
    }

    [Fact]
    public void ReadsAReturnTypeOrNone()
    {
        Assert.Equal(LookupWorld.Int, Read(Receiver().Name("Value").Type(LookupWorld.Int), MemberLookupKind.Property, Name, ReturnType)!.Lookup.ReturnType);
        Assert.Null(Read(Receiver().Name("Value").Null(), MemberLookupKind.Property, Name, ReturnType)!.Lookup.ReturnType);
    }

    // Type.EmptyTypes, or Array.Empty<Type>() as a call or inlined to its field, however the body names the field.
    [Fact]
    public void AnEmptyParameterListIsReadHoweverItIsWritten()
    {
        CilOperand[] fields =
        [
            new CilOperand.Entity(_symbols.Field("EmptyTypes", SystemType)),
            new CilOperand.Entity(_symbols.Field("Value", EmptyArray)),
            new CilOperand.FieldInstance(new(_symbols.GetField(_symbols.Field("EmptyTypes", SystemType)), Box, Box)),
        ];
        foreach (var field in fields)
        {
            Assert.Empty(Read(Receiver().Name("Item").Add(CilOperation.LoadStaticField, field), MemberLookupKind.Property, Name, Types)!.Lookup.Parameters);
        }
        var empty = Receiver().Name("Item").Add(CilOperation.Call, new CilOperand.MethodInstance(Method("Empty", Other, Box)));
        Assert.Empty(Read(empty, MemberLookupKind.Property, Name, Types)!.Lookup.Parameters);
    }

    [Fact]
    public void AnArgumentThatIsNoConstantDeclines()
    {
        var code = Receiver;
        LookupCode Argument(LookupCode before) => before.Add(CilOperation.LoadArgument, new CilOperand.Index(0));
        Assert.Null(Read(Argument(code()), MemberLookupKind.Field, Name));
        Assert.Null(Read(Argument(code().Name("Value")), MemberLookupKind.Field, Name, Flags));
        Assert.Null(Read(code().Name("Value").Int(64), MemberLookupKind.Field, Name, Flags));
        Assert.Null(Read(Argument(code().Name("Value")), MemberLookupKind.Method, Name, Null));
        Assert.Null(Read(Argument(code().Name("Value")), MemberLookupKind.Property, Name, ReturnType));
        Assert.Null(Read(Argument(code().Name("Value")), MemberLookupKind.Property, Name, Types));
        // Something else between the arguments and the call.
        Assert.Null(Read(code().Name("Value").Add(CilOperation.Nop, pushes: 0), MemberLookupKind.Field, Name));
    }

    [Fact]
    public void AnArgumentAnotherPathEntersDeclines()
    {
        var code = Receiver().Name("Value").Int(LookupFlags.Public);
        var call = code.Count;
        code.Call(Method("GetField", SystemType), pops: 3).Add(CilOperation.Branch, new CilOperand.BranchTarget(call - 1), pops: 1, pushes: 0);

        Assert.Null(Reader().Read(code.Producers, call, 1, MemberLookupKind.Field, [Name, Flags]));
    }

    [Fact]
    public void AnEmptyListOfAnotherLibraryOrNameDeclines()
    {
        var foreign = new AssemblyIdentity("Program");
        MethodInstanceModel[] calls =
        [
            Method("Other", Other, Box), Method("Empty", Other), Method("Empty", new(foreign, 0x02000001), Box),
        ];
        foreach (var called in calls)
        {
            Assert.Null(Read(Receiver().Name("Item").Add(CilOperation.Call, new CilOperand.MethodInstance(called)), MemberLookupKind.Property, Name, Types));
        }
        Assert.Null(Read(Receiver().Name("Item").Add(CilOperation.Call), MemberLookupKind.Property, Name, Types));
        EntityKey[] fields =
        [
            _symbols.Field("EmptyTypes", new(foreign, 0x02000001)), _symbols.Field("Value", Other), _symbols.Field("Other", EmptyArray),
        ];
        foreach (var field in fields)
        {
            Assert.Null(Read(Receiver().Name("Item").Add(CilOperation.LoadStaticField, new CilOperand.Entity(field)), MemberLookupKind.Property, Name, Types));
        }
    }

    [Fact]
    public void AnArrayNotBuiltFromTypesInOrderDeclines()
    {
        LookupCode Start(int count = 1) => Receiver().Name("Item").NewArray(count);
        LookupCode Argument(LookupCode before, int pops = 0) => before.Add(CilOperation.LoadArgument, new CilOperand.Index(0), pops);
        LookupCode[] codes =
        [
            Receiver().Name("Item").NewArray(-1),
            Argument(Receiver().Name("Item").Int(1), pops: 1),
            Start(),
            Argument(Start()).Add(CilOperation.Pop, pops: 1, pushes: 0),
            Argument(Start().Copy()).Type(Box).Store(),
            Start().Element(1, Box),
            Argument(Start().Copy().Int(0)).Store(),
            Argument(Start().Copy().Int(0).Add(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(Box)), pops: 1).Store(),
            Start().Copy().Int(0).Type(Box).Add(CilOperation.StoreArrayElement, pops: 3, pushes: 0),
            // A call that is not Type.MakeByRefType leaves no element the reader knows.
            Start().Copy().Int(0).Type(Box).Call(Method("MakePointerType", SystemType), pops: 1).Store(),
            Start().Copy().Int(0).Type(Box).Call(Method("MakeByRefType", Other), pops: 1).Store(),
            Start().Copy().Int(0).Type(Box).Add(CilOperation.Call, pops: 1).Store(),
        ];
        foreach (var (index, code) in codes.Index())
        {
            Assert.True(Read(code, MemberLookupKind.Property, Name, Types) is null, $"array {index}");
        }
    }

    [Fact]
    public void RejectsMissingProducers() =>
        Assert.Throws<ArgumentNullException>(() => Reader().Read(null!, 0, 0, MemberLookupKind.Field, [Name]));

    private static LookupCode Receiver() => new LookupCode().Type(Box);

    // Reads the arguments of a call that follows the code, which leaves the receiver and the arguments on the stack.
    private ConstantLookup? Read(LookupCode code, MemberLookupKind kind, params LookupArgument[] arguments)
    {
        var call = code.Count;
        code.Call(Method("Lookup", SystemType), pops: arguments.Length + 1);
        return Reader().Read(code.Producers, call, code.Stacks[call].Length - arguments.Length, kind, [.. arguments]);
    }

    private ConstantLookupReader Reader() => new(_symbols, _symbols, _symbols, LookupWorld.Assembly);

    private static MethodInstanceModel Method(string name, EntityKey owner, params CliTypeIdentity[] arguments)
    {
        var signature = MethodSignatureModel.Create(CliValueKind.ManagedReference);
        return new(new(new(owner.Assembly, 0x06000001), owner, name, false, signature, 1), Box, [.. arguments], signature);
    }

    private sealed class Symbols : ICalledMethodResolver, IFieldRepository, ISymbolFormatter
    {
        private readonly System.Collections.Generic.List<FieldDefinitionModel> _fields = [];

        public EntityKey Field(string name, EntityKey owner)
        {
            var key = new EntityKey(owner.Assembly, 0x04000001 + _fields.Count);
            _fields.Add(new(key, owner, name, CliValueKind.ManagedReference, true));
            return key;
        }

        public FieldDefinitionModel GetField(EntityKey key) => _fields.Single(field => field.Key == key);

        public MethodInstanceModel? Resolve(CilInstruction instruction) => (instruction.Operand as CilOperand.MethodInstance)?.Value;

        public string Format(EntityKey key) => key == SystemType ? "System.Type" : key == EmptyArray ? "System.EmptyArray`1" : "Test.Other";

        public string Format(MethodDefinitionModel method) => method.Name;
    }
}
