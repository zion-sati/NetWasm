// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// NetWasm addition: upstream's expression factories find a type's operator methods by name through reflection, which
// NetWasm does not carry.

using System.Reflection;

namespace System.Linq.Expressions
{
    // An operator method the factories supply without looking it up: public, static and special-named as the operator is.
    internal abstract class DescribedOperatorMethod : SelfRunningMethod
    {
        private readonly string _name;
        private readonly Type _declaringType;
        private readonly Type _returnType;
        private readonly ParameterInfo[] _parameters;

        private protected DescribedOperatorMethod(
            string name, Type declaringType, Type returnType, params (Type Type, string Name)[] parameters)
        {
            _name = name;
            _declaringType = declaringType;
            _returnType = returnType;
            _parameters = new ParameterInfo[parameters.Length];
            for (var index = 0; index < parameters.Length; index++)
            {
                _parameters[index] = new OperatorParameter(this, index, parameters[index].Type, parameters[index].Name);
            }
        }

        public sealed override string Name => _name;

        public sealed override Type DeclaringType => _declaringType;

        public sealed override Type ReflectedType => _declaringType;

        public sealed override Type ReturnType => _returnType;

        public sealed override MethodAttributes Attributes =>
            MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig | MethodAttributes.SpecialName;

        public sealed override ParameterInfo[] GetParameters() => (ParameterInfo[])_parameters.Clone();

        public sealed override string ToString()
        {
            var text = _returnType.ToString() + " " + _name + "(";
            for (var index = 0; index < _parameters.Length; index++)
            {
                text += (index == 0 ? "" : ", ") + _parameters[index].ParameterType;
            }
            return text + ")";
        }

        private sealed class OperatorParameter : ParameterInfo
        {
            internal OperatorParameter(MemberInfo member, int position, Type type, string name)
            {
                ClassImpl = type;
                MemberImpl = member;
                PositionImpl = position;
                NameImpl = name;
            }
        }
    }
}
