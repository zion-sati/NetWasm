// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Tests.Analysis.Attributes;

// Runs each answer: what it leaves for a Type, an instance and an index.
public sealed class ValidatedPropertyTableCilBuilderTests
{
    private const int FirstLocal = 3;
    private static readonly AssemblyIdentity Assembly = new("ValidatedPropertyTableTests");
    private static readonly CliTypeIdentity TypeObject = Type("RuntimeType");
    private static readonly CliTypeIdentity Object = Type("Object");
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity Model = Type("Model");
    private static readonly CliTypeIdentity Other = Type("Other");
    private static readonly CliTypeIdentity Structure = Type("Structure", isValueType: true);
    private static readonly ValidatedPropertyTableMembers Members =
        new(Method(".ctor", 1, 2), Method(".ctor", 2, 3), Method(".ctor", 3, 1), Type("Attribute"), Type("ValidatedProperty"));
    private static readonly ValidatedPropertyPlan Count = new("Count", Int32, Method("get_Count", 4), [Attribute("Range")]);
    private static readonly ValidatedPropertyPlan Shown = new("Shown", Object, null, [Attribute("Display")]);
    private static readonly ValidatedPropertyPlan Name =
        new("Name", Object, Method("get_Name", 5), [Attribute("Required"), Attribute("Display")]);

    [Fact]
    public void DescribesTheTypeItIsAskedFor()
    {
        var fragment = Build(ValidatedPropertyTableCall.Of,
            Plan(Other), Plan(Model, Count, Shown) with { Attributes = [Attribute("Custom")] });

        var entry = Assert.IsType<Made>(Run(fragment, Model));
        Assert.Same(Members.TypeConstructor, entry.Constructor);
        Assert.Equal(["Custom"], Assert.IsType<object?[]>(entry.Arguments[0]));
        var properties = Assert.IsType<object?[]>(entry.Arguments[1]).Cast<Made>().ToArray();
        Assert.All(properties, property => Assert.Same(Members.PropertyConstructor, property.Constructor));
        Assert.Equal(["Count", "Shown"], properties.Select(property => property.Arguments[0]));
        Assert.Equal([Int32, Object], properties.Select(property => property.Arguments[1]));
        Assert.Equal(["Range"], Assert.IsType<object?[]>(properties[0].Arguments[2]));
        Assert.Equal(["Display"], Assert.IsType<object?[]>(properties[1].Arguments[2]));
        Assert.Empty(Assert.IsType<object?[]>(Assert.IsType<Made>(Run(fragment, Other)).Arguments[1]));
        Assert.Null(Run(fragment, Structure));
        Assert.Equal([new(MemberLookupKind.Property, "Custom"), new(MemberLookupKind.Property, "Range"), new(MemberLookupKind.Property, "Display")], fragment.AskedMembers);
    }

    [Fact]
    public void ThrowsForATypeWhoseAttributesHaveNoPlan()
    {
        var array = CliTypeIdentity.SzArray(Model);
        var fragment = Build(ValidatedPropertyTableCall.Of,
            Plan(Model) with { Failure = "no constructor" }, Plan(array) with { Failure = "no type" }, Plan(Other));

        Assert.Equal("Validating 'Test.Model' needs attributes the compiler could not build: no constructor", Failure(fragment, Model));
        Assert.Equal($"Validating '{array.FullName ?? array.CanonicalName}' needs attributes the compiler could not build: no type",
            Failure(fragment, array));
        Assert.IsType<Made>(Run(fragment, Other));
    }

    [Fact]
    public void ReadsTheValueOfThePropertyAtTheIndex()
    {
        var fragment = Build(ValidatedPropertyTableCall.GetValue, Plan(Model, Count, Shown, Name));

        Assert.Equal(new Boxed(Int32, new Read(CilOperation.CallVirtual, Count.Getter!, new Cast(Model, "instance"))),
            Run(fragment, Model, "instance", 0));
        Assert.Equal(new Read(CilOperation.CallVirtual, Name.Getter!, new Cast(Model, "instance")),
            Run(fragment, Model, "instance", 2));
        // A property with no ValidationAttribute has no getter to call, and no other index is a property.
        Assert.Null(Run(fragment, Model, "instance", 1));
        Assert.Null(Run(fragment, Model, "instance", 3));
        Assert.Null(Run(fragment, Other, "instance", 0));
    }

    [Fact]
    public void ReadsAStructuresValueFromItsBox()
    {
        var fragment = Build(ValidatedPropertyTableCall.GetValue, Plan(Structure, Name));

        Assert.Equal(new Read(CilOperation.Call, Name.Getter!, new Unboxed(Structure, "instance")),
            Run(fragment, Structure, "instance", 0));
    }

    [Fact]
    public void ReadsNoValueOfATypeWithoutOne()
    {
        var fragment = Build(ValidatedPropertyTableCall.GetValue,
            Plan(Model, Shown), Plan(Other, Name) with { Failure = "no constructor" });

        Assert.Null(Run(fragment, Model, "instance", 0));
        Assert.Null(Run(fragment, Other, "instance", 0));
        Assert.Empty(Compared(fragment));
    }

    [Fact]
    public void ListsTheUnattributedPropertiesWithOneSharedEmptyArray()
    {
        var fragment = Build(ValidatedPropertyTableCall.UnattributedOf,
            Plan(Model) with { Unattributed = [new("First", Int32), new("Second", Object)] },
            Plan(Other), Plan(Structure) with { Unattributed = [new("Third", Object)], Failure = "no constructor" });

        var properties = Assert.IsType<object?[]>(Run(fragment, Model)).Cast<Made>().ToArray();
        Assert.Equal(["First", "Second"], properties.Select(property => property.Arguments[0]));
        Assert.Equal([Int32, Object], properties.Select(property => property.Arguments[1]));
        Assert.Empty(Assert.IsType<object?[]>(properties[0].Arguments[2]));
        Assert.Same(properties[0].Arguments[2], properties[1].Arguments[2]);
        Assert.Null(Run(fragment, Other));
        Assert.Null(Run(fragment, Structure));
        Assert.Equal([Model], Compared(fragment));
    }

    [Fact]
    public void TypesTheLocalsThatHoldTheArguments()
    {
        Assert.Equal([TypeObject, Object, Int32], Build(ValidatedPropertyTableCall.GetValue).LocalTypes);
        Assert.Equal([TypeObject], Build(ValidatedPropertyTableCall.Of).LocalTypes);
        Assert.Equal(3, Build(ValidatedPropertyTableCall.GetValue).MaxStack);
        // new ValidatedProperty(name, type, attributes) stored in the array under construction, below it the type's
        // attributes, the deepest point being an attribute stored in its own array.
        Assert.Equal(8, Build(ValidatedPropertyTableCall.Of, Plan(Model, Count)).MaxStack);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 1)]
    [InlineData(2, 3)]
    public void RejectsAnotherCallsArguments(int call, int count)
    {
        var builder = new ValidatedPropertyTableCilBuilder(new Constructions(), Members);
        ImmutableArray<CliTypeIdentity> arguments = [.. Enumerable.Repeat(Object, count)];

        Assert.Throws<ArgumentException>(() => builder.Build((ValidatedPropertyTableCall)call, [], arguments, 0));
        Assert.Throws<ArgumentException>(() => builder.Build((ValidatedPropertyTableCall)call, [], default, 0));
    }

    private static CliTypeIdentity Type(string name, bool isValueType = false) =>
        CliTypeIdentity.Named(Assembly, "Test", name, isValueType);

    private static MethodInstanceModel Method(string name, int token, int parameters = 0)
    {
        var signature = new MethodSignatureModel(CliValueKind.Void, [.. Enumerable.Repeat(CliValueKind.ManagedReference, parameters)]);
        return new(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000000 + token), new EntityKey(Assembly, 0x02000001), name, false,
            signature, 1), Type("Owner"), [], signature);
    }

    private static AttributeConstructionPlan Attribute(string name) => new(Type(name), Members.TypeConstructor, [], []);

    private static ValidatedTypePlan Plan(CliTypeIdentity type, params ValidatedPropertyPlan[] properties) =>
        new(type, [], [.. properties], []);

    private static AttributeCilFragment Build(ValidatedPropertyTableCall call, params ValidatedTypePlan[] cases) =>
        new ValidatedPropertyTableCilBuilder(new Constructions(), Members).Build(call, [.. cases],
            call == ValidatedPropertyTableCall.GetValue ? [TypeObject, Object, Int32] : [TypeObject], FirstLocal);

    private static IEnumerable<object?> Compared(AttributeCilFragment fragment) =>
        fragment.Instructions.Zip(fragment.Instructions.Skip(2))
            .Where(pair => pair.Second.Operation == CilOperation.CompareEqual)
            .Select(pair => ((CilOperand.TypeIdentity)pair.First.Operand).Value);

    private static object? Failure(AttributeCilFragment fragment, CliTypeIdentity type)
    {
        var thrown = Assert.IsType<Made>(Assert.Throws<Thrown>(() => Run(fragment, type)).Value);
        Assert.Same(Members.UnsupportedConstructor, thrown.Constructor);
        return Assert.Single(thrown.Arguments);
    }

    private static object? Run(AttributeCilFragment fragment, params object?[] arguments)
    {
        var stack = new Stack<object?>(arguments);
        var locals = new object?[FirstLocal + fragment.LocalTypes.Length];
        for (var position = 0; position < fragment.Instructions.Length;)
        {
            var instruction = fragment.Instructions[position];
            Assert.Equal((position, position + 1), (instruction.Offset, instruction.NextOffset));
            position = Step(instruction, stack, locals);
            Assert.InRange(stack.Count, 0, fragment.MaxStack);
        }
        return Assert.Single(stack);
    }

    // Runs one instruction and gives the next one's offset.
    private static int Step(CilInstruction instruction, Stack<object?> stack, object?[] locals)
    {
        switch (instruction.Operation, instruction.Operand)
        {
            case (CilOperation.StoreLocal, CilOperand.Index local):
                Assert.InRange(local.Value, FirstLocal, locals.Length - 1);
                locals[local.Value] = stack.Pop();
                break;
            case (CilOperation.LoadLocal, CilOperand.Index local):
                stack.Push(locals[local.Value]);
                break;
            case (CilOperation.LoadTypeToken, CilOperand.TypeIdentity type):
                stack.Push(type.Value);
                break;
            case (CilOperation.MaterializeType, CilOperand.TypeIdentity type):
                Assert.Equal(type.Value, stack.Peek());
                break;
            case (CilOperation.CompareEqual, _):
                stack.Push(Equals(stack.Pop(), stack.Pop()));
                break;
            case (CilOperation.BranchIfFalse, CilOperand.BranchTarget target):
                if (!(bool)stack.Pop()!) return target.Offset;
                break;
            case (CilOperation.BranchIfNotEqual, CilOperand.BranchTarget target):
                if (!Equals(stack.Pop(), stack.Pop())) return target.Offset;
                break;
            case (CilOperation.Branch, CilOperand.BranchTarget target):
                return target.Offset;
            case (CilOperation.LoadString, CilOperand.UserString text):
                stack.Push(text.Value);
                break;
            case (CilOperation.LoadInt32, CilOperand.ConstantI4 number):
                stack.Push(number.Value);
                break;
            case (CilOperation.LoadNull, _):
                stack.Push(null);
                break;
            case (CilOperation.NewArray, _):
                stack.Push(new object?[(int)stack.Pop()!]);
                break;
            case (CilOperation.StoreArrayElementReference, _):
                var element = stack.Pop();
                var index = (int)stack.Pop()!;
                ((object?[])stack.Pop()!)[index] = element;
                break;
            case (CilOperation.NewObject, CilOperand.MethodInstance constructor):
                var arguments = constructor.Value.Signature.ParameterTypes.Select(_ => stack.Pop()).Reverse().ToArray();
                stack.Push(new Made(constructor.Value, arguments));
                break;
            case (CilOperation.Throw, _):
                throw new Thrown(stack.Pop());
            case (CilOperation.CastClass, CilOperand.TypeIdentity type):
                stack.Push(new Cast(type.Value, stack.Pop()));
                break;
            case (CilOperation.Unbox, CilOperand.TypeIdentity type):
                stack.Push(new Unboxed(type.Value, stack.Pop()));
                break;
            case (CilOperation.Box, CilOperand.TypeIdentity type):
                stack.Push(new Boxed(type.Value, stack.Pop()));
                break;
            case (CilOperation.Call or CilOperation.CallVirtual, CilOperand.MethodInstance getter):
                stack.Push(new Read(instruction.Operation, getter.Value, stack.Pop()));
                break;
            default:
                Assert.Equal(CilOperation.Nop, instruction.Operation);
                break;
        }
        return instruction.NextOffset;
    }

    private sealed record Made(MethodInstanceModel Constructor, object?[] Arguments);

    private sealed record Cast(CliTypeIdentity Type, object? Value);

    private sealed record Unboxed(CliTypeIdentity Type, object? Value);

    private sealed record Boxed(CliTypeIdentity Type, object? Value);

    private sealed record Read(CilOperation Operation, MethodInstanceModel Getter, object? Receiver);

    private sealed class Thrown(object? value) : Exception
    {
        public object? Value { get; } = value;
    }

    // An attribute is its type's name, kept in a local of its own on the way.
    private sealed class Constructions : IAttributeConstructionCilBuilder
    {
        public AttributeCilFragment Build(AttributeConstructionPlan attribute, int firstLocal) => new(
        [
            new CilInstruction(0, 1, CilOperation.LoadString, new CilOperand.UserString(attribute.AttributeType.FullName!.Split('.')[^1])),
            new CilInstruction(1, 2, CilOperation.StoreLocal, new CilOperand.Index(firstLocal)),
            new CilInstruction(2, 3, CilOperation.LoadLocal, new CilOperand.Index(firstLocal)),
        ], [attribute.AttributeType], 1)
        { AskedMembers = [new(MemberLookupKind.Property, attribute.AttributeType.FullName!.Split('.')[^1])] };
    }
}
