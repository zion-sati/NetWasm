// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Diagnostics/DebuggerVisualizerAttribute.cs
// NetWasm: assembly-qualified type names are not available; the Type-taking members throw PlatformNotSupportedException.

using System.Diagnostics.CodeAnalysis;

namespace System.Diagnostics
{
    /// <summary>
    /// Signifies that the attributed type has a visualizer which is pointed
    /// to by the parameter type name strings.
    /// </summary>
    [AttributeUsage(AttributeTargets.Struct | AttributeTargets.Class | AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class DebuggerVisualizerAttribute : Attribute
    {
        private Type? _target;

        public DebuggerVisualizerAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] string visualizerTypeName)
        {
            VisualizerTypeName = visualizerTypeName;
        }

        public DebuggerVisualizerAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] string visualizerTypeName,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] string? visualizerObjectSourceTypeName)
        {
            VisualizerTypeName = visualizerTypeName;
            VisualizerObjectSourceTypeName = visualizerObjectSourceTypeName;
        }

        public DebuggerVisualizerAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] string visualizerTypeName,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type visualizerObjectSource)
        {
            ArgumentNullException.ThrowIfNull(visualizerObjectSource);

#if NETWASM
            // NetWasm: assembly-qualified type names are not available, so a Type argument fails closed without
            // changing the attribute.
            throw new PlatformNotSupportedException("Debugger assembly-qualified type names are not supported.");
#else
            VisualizerTypeName = visualizerTypeName;
            VisualizerObjectSourceTypeName = visualizerObjectSource.AssemblyQualifiedName;
#endif
        }

        public DebuggerVisualizerAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type visualizer)
        {
            ArgumentNullException.ThrowIfNull(visualizer);

#if NETWASM
            // NetWasm: assembly-qualified type names are not available, so a Type argument fails closed without
            // changing the attribute.
            throw new PlatformNotSupportedException("Debugger assembly-qualified type names are not supported.");
#else
            VisualizerTypeName = visualizer.AssemblyQualifiedName!;
#endif
        }

        public DebuggerVisualizerAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type visualizer,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type visualizerObjectSource)
        {
            ArgumentNullException.ThrowIfNull(visualizer);
            ArgumentNullException.ThrowIfNull(visualizerObjectSource);

#if NETWASM
            // NetWasm: assembly-qualified type names are not available, so a Type argument fails closed without
            // changing the attribute.
            throw new PlatformNotSupportedException("Debugger assembly-qualified type names are not supported.");
#else
            VisualizerTypeName = visualizer.AssemblyQualifiedName!;
            VisualizerObjectSourceTypeName = visualizerObjectSource.AssemblyQualifiedName;
#endif
        }

        public DebuggerVisualizerAttribute(
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type visualizer,
            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] string? visualizerObjectSourceTypeName)
        {
            ArgumentNullException.ThrowIfNull(visualizer);

#if NETWASM
            // NetWasm: assembly-qualified type names are not available, so a Type argument fails closed without
            // changing the attribute.
            throw new PlatformNotSupportedException("Debugger assembly-qualified type names are not supported.");
#else
            VisualizerTypeName = visualizer.AssemblyQualifiedName!;
            VisualizerObjectSourceTypeName = visualizerObjectSourceTypeName;
#endif
        }

        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public string? VisualizerObjectSourceTypeName { get; }

        [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
        public string VisualizerTypeName { get; }

        public string? Description { get; set; }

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
