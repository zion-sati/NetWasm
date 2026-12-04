// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Diagnostics/DebuggerTypeProxyAttribute.cs
// NetWasm: assembly-qualified type names are not available; the Type-taking members throw PlatformNotSupportedException.

using System.Diagnostics.CodeAnalysis;

namespace System.Diagnostics
{
    [AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class | AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class DebuggerTypeProxyAttribute : Attribute
    {
        private Type? _target;

        public DebuggerTypeProxyAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type type)
        {
            ArgumentNullException.ThrowIfNull(type);

#if NETWASM
            // NetWasm: assembly-qualified type names are not available, so a Type argument fails closed without
            // changing the attribute.
            throw new PlatformNotSupportedException("Debugger assembly-qualified type names are not supported.");
#else
            ProxyTypeName = type.AssemblyQualifiedName!;
#endif
        }

        public DebuggerTypeProxyAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] string typeName)
        {
            ProxyTypeName = typeName;
        }

        // The Proxy is only invoked by the debugger, so it needs to have its
        // members preserved
        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public string ProxyTypeName { get; }

        public Type? Target
        {
            get => _target;
            set
            {
                ArgumentNullException.ThrowIfNull(value);

#if NETWASM
                // NetWasm: assembly-qualified type names are not available, so a Type argument fails closed without
                // changing the attribute.
                throw new PlatformNotSupportedException("Debugger assembly-qualified type names are not supported.");
#else
                TargetTypeName = value.AssemblyQualifiedName;
                _target = value;
#endif
            }
        }

        public string? TargetTypeName { get; set; }
    }
}
