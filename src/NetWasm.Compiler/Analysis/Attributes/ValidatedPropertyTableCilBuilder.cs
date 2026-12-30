// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;

namespace NetWasm.Compiler.Analysis.Attributes;

// The members of DataAnnotations' table that the answers build and throw through.
internal sealed record ValidatedPropertyTableMembers(
    MethodInstanceModel TypeConstructor,
    MethodInstanceModel PropertyConstructor,
    MethodInstanceModel UnsupportedConstructor,
    CliTypeIdentity AttributeType,
    CliTypeIdentity PropertyType);

// The ValidatedPropertyTable call a fragment answers.
internal enum ValidatedPropertyTableCall
{
    // ValidatedPropertyTable.Of(Type): consumes the Type and leaves the type's ValidatedType, or null.
    Of,

    // ValidatedPropertyTable.GetValue(Type, object, int): consumes the three and leaves the property's value, boxed, for a
    // property with a getter (one that carries a ValidationAttribute), or null.
    GetValue,

    // ValidatedPropertyTable.UnattributedOf(Type): consumes the Type and leaves the type's unattributed properties, each
    // with no attributes, or null.
    UnattributedOf,
}

internal interface IValidatedPropertyTableCilBuilder
{
    // The fragment that answers one call of the table. The arguments' types are the call's parameter types, which type
    // the locals that hold them.
    AttributeCilFragment Build(ValidatedPropertyTableCall call, ImmutableArray<ValidatedTypePlan> cases,
        ImmutableArray<CliTypeIdentity> arguments, int firstLocal);
}

// Builder: each answer stores its arguments in locals and compares the Type with each case's static Type object in turn
// (typeof, which neither allocates nor throws), as a run-time Type attribute query does (RuntimeTypeAttributeDispatchBuilder).
// A matching case builds the type's entry or its unattributed properties, or reads the property whose index matches by
// calling its getter on the instance (cast to the case's type, or unboxed for a struct); a case whose attributes could
// not be planned throws PlatformNotSupportedException with the reason. No match answers null. GetValue and
// UnattributedOf compare only the types with something to answer: Validator reads a value only where a property carries a
// ValidationAttribute, and asks for the unattributed properties only of a type Of described, which a failed case never
// does.
internal sealed class ValidatedPropertyTableCilBuilder(
    IAttributeConstructionCilBuilder constructions,
    ValidatedPropertyTableMembers members) : IValidatedPropertyTableCilBuilder
{
    private readonly IAttributeConstructionCilBuilder _constructions = constructions ??
        throw new ArgumentNullException(nameof(constructions));
    private readonly ValidatedPropertyTableMembers _members = members ?? throw new ArgumentNullException(nameof(members));

    public AttributeCilFragment Build(ValidatedPropertyTableCall call, ImmutableArray<ValidatedTypePlan> cases,
        ImmutableArray<CliTypeIdentity> arguments, int firstLocal) =>
        call == ValidatedPropertyTableCall.Of ? BuildTable(cases, arguments, firstLocal)
        : call == ValidatedPropertyTableCall.GetValue ? BuildValue(cases, arguments, firstLocal)
        : BuildUnattributed(cases, arguments, firstLocal);

    private AttributeCilFragment BuildTable(ImmutableArray<ValidatedTypePlan> cases, ImmutableArray<CliTypeIdentity> arguments,
        int firstLocal)
    {
        var fragment = new Fragment(firstLocal, _constructions, Arguments(arguments, 1));
        var type = fragment.Local(arguments[0]);
        fragment.Emit(CilOperation.StoreLocal, new CilOperand.Index(type), 1, 0);
        fragment.Dispatch(cases, type, plan =>
        {
            fragment.Attributes(plan.Attributes, _members.AttributeType);
            Properties(fragment, [.. plan.Properties.Select(property => (property.Name, property.PropertyType))],
                index => fragment.Attributes(plan.Properties[index].Attributes, _members.AttributeType));
            fragment.Emit(CilOperation.NewObject, new CilOperand.MethodInstance(_members.TypeConstructor), 2, 1);
        }, _members.UnsupportedConstructor);
        return fragment.Build();
    }

    private AttributeCilFragment BuildUnattributed(ImmutableArray<ValidatedTypePlan> cases,
        ImmutableArray<CliTypeIdentity> arguments, int firstLocal)
    {
        var fragment = new Fragment(firstLocal, _constructions, Arguments(arguments, 1));
        var type = fragment.Local(arguments[0]);
        fragment.Emit(CilOperation.StoreLocal, new CilOperand.Index(type), 1, 0);
        fragment.Dispatch([.. cases.Where(plan => plan.Failure is null && !plan.Unattributed.IsEmpty)], type, plan =>
        {
            // One empty Attribute[] serves every property of the type.
            var none = fragment.Local(CliTypeIdentity.SzArray(_members.AttributeType));
            fragment.Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(0), 0, 1);
            fragment.Emit(CilOperation.NewArray, new CilOperand.TypeIdentity(_members.AttributeType), 1, 1);
            fragment.Emit(CilOperation.StoreLocal, new CilOperand.Index(none), 1, 0);
            Properties(fragment, [.. plan.Unattributed.Select(property => (property.Name, property.PropertyType))],
                _ => fragment.Emit(CilOperation.LoadLocal, new CilOperand.Index(none), 0, 1));
        }, _members.UnsupportedConstructor);
        return fragment.Build();
    }

    // A new ValidatedProperty[] holding each property, its attributes left by attributes(index), left on the stack.
    private void Properties(Fragment fragment, ImmutableArray<(string Name, CliTypeIdentity Type)> properties,
        Action<int> attributes)
    {
        var array = fragment.Local(CliTypeIdentity.SzArray(_members.PropertyType));
        fragment.Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(properties.Length), 0, 1);
        fragment.Emit(CilOperation.NewArray, new CilOperand.TypeIdentity(_members.PropertyType), 1, 1);
        fragment.Emit(CilOperation.StoreLocal, new CilOperand.Index(array), 1, 0);
        for (var index = 0; index < properties.Length; index++)
        {
            fragment.Emit(CilOperation.LoadLocal, new CilOperand.Index(array), 0, 1);
            fragment.Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(index), 0, 1);
            fragment.Emit(CilOperation.LoadString, new CilOperand.UserString(properties[index].Name), 0, 1);
            fragment.TypeObject(properties[index].Type);
            attributes(index);
            fragment.Emit(CilOperation.NewObject, new CilOperand.MethodInstance(_members.PropertyConstructor), 3, 1);
            fragment.Emit(CilOperation.StoreArrayElementReference, new CilOperand.None(), 3, 0);
        }
        fragment.Emit(CilOperation.LoadLocal, new CilOperand.Index(array), 0, 1);
    }

    private AttributeCilFragment BuildValue(ImmutableArray<ValidatedTypePlan> cases, ImmutableArray<CliTypeIdentity> arguments,
        int firstLocal)
    {
        var fragment = new Fragment(firstLocal, _constructions, Arguments(arguments, 3));
        var type = fragment.Local(arguments[0]);
        var instance = fragment.Local(arguments[1]);
        var index = fragment.Local(arguments[2]);
        fragment.Emit(CilOperation.StoreLocal, new CilOperand.Index(index), 1, 0);
        fragment.Emit(CilOperation.StoreLocal, new CilOperand.Index(instance), 1, 0);
        fragment.Emit(CilOperation.StoreLocal, new CilOperand.Index(type), 1, 0);
        // The index stays the property's position in the entry (Of(type).Properties).
        fragment.Dispatch([.. cases.Where(plan => plan.Failure is null &&
            plan.Properties.Any(property => property.Getter is not null))], type, plan =>
        {
            var toEnd = new List<int>();
            for (var position = 0; position < plan.Properties.Length; position++)
            {
                if (plan.Properties[position].Getter is not { } getter)
                {
                    continue;
                }
                var property = plan.Properties[position];
                fragment.Emit(CilOperation.LoadLocal, new CilOperand.Index(index), 0, 1);
                fragment.Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(position), 0, 1);
                var toNext = fragment.Emit(CilOperation.BranchIfNotEqual, new CilOperand.BranchTarget(0), 2, 0);
                fragment.Emit(CilOperation.LoadLocal, new CilOperand.Index(instance), 0, 1);
                if (plan.Type.IsValueType)
                {
                    fragment.Emit(CilOperation.Unbox, new CilOperand.TypeIdentity(plan.Type), 1, 1);
                    fragment.Emit(CilOperation.Call, new CilOperand.MethodInstance(getter), 1, 1);
                }
                else
                {
                    fragment.Emit(CilOperation.CastClass, new CilOperand.TypeIdentity(plan.Type), 1, 1);
                    fragment.Emit(CilOperation.CallVirtual, new CilOperand.MethodInstance(getter), 1, 1);
                }
                if (property.PropertyType.IsValueType)
                {
                    fragment.Emit(CilOperation.Box, new CilOperand.TypeIdentity(property.PropertyType), 1, 1);
                }
                toEnd.Add(fragment.Emit(CilOperation.Branch, new CilOperand.BranchTarget(0), 1, 0));
                fragment.Target(toNext);
            }
            fragment.Emit(CilOperation.LoadNull, new CilOperand.None(), 0, 1);
            foreach (var branch in toEnd)
            {
                fragment.Target(branch);
            }
        }, _members.UnsupportedConstructor);
        return fragment.Build();
    }

    private static int Arguments(ImmutableArray<CliTypeIdentity> arguments, int count)
    {
        if (arguments.IsDefault || arguments.Length != count)
        {
            throw new ArgumentException($"The call takes {count} arguments.", nameof(arguments));
        }
        return count;
    }

    // The instructions and locals of one answer, with the evaluation stack depth tracked for MaxStack: it starts with the
    // call's arguments on the stack.
    private sealed class Fragment(int firstLocal, IAttributeConstructionCilBuilder constructions, int arguments)
    {
        private readonly ImmutableArray<CilInstruction>.Builder _instructions = ImmutableArray.CreateBuilder<CilInstruction>();
        private readonly ImmutableArray<CliTypeIdentity>.Builder _locals = ImmutableArray.CreateBuilder<CliTypeIdentity>();
        private readonly ImmutableArray<AskedMember>.Builder _asked = ImmutableArray.CreateBuilder<AskedMember>();
        private int _stack = arguments;
        private int _maxStack = arguments;

        internal AttributeCilFragment Build() =>
            new(_instructions.ToImmutable(), _locals.ToImmutable(), _maxStack) { AskedMembers = _asked.ToImmutable() };

        internal int Local(CliTypeIdentity type)
        {
            _locals.Add(type);
            return firstLocal + _locals.Count - 1;
        }

        // Compares the Type in the local with each case's type; a match runs answer, which leaves one value, and no
        // match leaves null.
        internal void Dispatch(ImmutableArray<ValidatedTypePlan> cases, int type, Action<ValidatedTypePlan> answer,
            MethodInstanceModel unsupported)
        {
            _stack = 0;
            var toEnd = new List<int>();
            foreach (var plan in cases)
            {
                Emit(CilOperation.LoadLocal, new CilOperand.Index(type), 0, 1);
                TypeObject(plan.Type);
                Emit(CilOperation.CompareEqual, new CilOperand.None(), 2, 1);
                var toNext = Emit(CilOperation.BranchIfFalse, new CilOperand.BranchTarget(0), 1, 0);
                if (plan.Failure is { } failure)
                {
                    Emit(CilOperation.LoadString, new CilOperand.UserString(
                        $"Validating '{plan.Type.FullName ?? plan.Type.CanonicalName}' needs attributes the compiler could not build: {failure}"), 0, 1);
                    Emit(CilOperation.NewObject, new CilOperand.MethodInstance(unsupported), 1, 1);
                    Emit(CilOperation.Throw, new CilOperand.None(), 1, 0);
                }
                else
                {
                    answer(plan);
                    toEnd.Add(Emit(CilOperation.Branch, new CilOperand.BranchTarget(0), 1, 0));
                }
                Target(toNext);
            }
            Emit(CilOperation.LoadNull, new CilOperand.None(), 0, 1);
            foreach (var branch in toEnd)
            {
                Target(branch);
            }
            Emit(CilOperation.Nop, new CilOperand.None(), 0, 0);
        }

        // typeof(type): its token made a Type object.
        internal void TypeObject(CliTypeIdentity type)
        {
            Emit(CilOperation.LoadTypeToken, new CilOperand.TypeIdentity(type), 0, 1);
            Emit(CilOperation.MaterializeType, new CilOperand.TypeIdentity(type), 1, 1);
        }

        // A new Attribute[] holding each attribute, built as an attribute query builds it.
        internal void Attributes(ImmutableArray<AttributeConstructionPlan> attributes, CliTypeIdentity attributeType)
        {
            var array = Local(CliTypeIdentity.SzArray(attributeType));
            Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(attributes.Length), 0, 1);
            Emit(CilOperation.NewArray, new CilOperand.TypeIdentity(attributeType), 1, 1);
            Emit(CilOperation.StoreLocal, new CilOperand.Index(array), 1, 0);
            for (var index = 0; index < attributes.Length; index++)
            {
                Emit(CilOperation.LoadLocal, new CilOperand.Index(array), 0, 1);
                Emit(CilOperation.LoadInt32, new CilOperand.ConstantI4(index), 0, 1);
                var construction = constructions.Build(attributes[index], firstLocal + _locals.Count);
                var start = _instructions.Count;
                foreach (var instruction in construction.Instructions)
                {
                    // A construction has no branches (as AttributeQueryCilBuilder places it), so only its offsets move.
                    _instructions.Add(instruction with
                    {
                        Offset = start + instruction.Offset,
                        NextOffset = start + instruction.NextOffset,
                    });
                }
                _locals.AddRange(construction.LocalTypes);
                _asked.AddRange(construction.AskedMembers);
                _maxStack = Math.Max(_maxStack, _stack + construction.MaxStack);
                _stack++;
                Emit(CilOperation.StoreArrayElementReference, new CilOperand.None(), 3, 0);
            }
            Emit(CilOperation.LoadLocal, new CilOperand.Index(array), 0, 1);
        }

        internal int Emit(CilOperation operation, CilOperand operand, int consumed, int produced)
        {
            var offset = _instructions.Count;
            _instructions.Add(new(offset, offset + 1, operation, operand));
            _stack += produced - consumed;
            _maxStack = Math.Max(_maxStack, _stack);
            return offset;
        }

        internal void Target(int branch) => _instructions[branch] =
            _instructions[branch] with { Operand = new CilOperand.BranchTarget(_instructions.Count) };
    }
}
