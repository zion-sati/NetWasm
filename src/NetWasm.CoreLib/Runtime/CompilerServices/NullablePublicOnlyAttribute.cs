// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/NullablePublicOnlyAttribute.cs

using System.ComponentModel;

namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Reserved for use by a compiler for tracking metadata.
    /// This attribute should not be used by developers in source code.
    /// </summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    [AttributeUsage(AttributeTargets.Module, Inherited = false)]
    public sealed class NullablePublicOnlyAttribute : Attribute
    {
        /// <summary>Indicates whether metadata for internal members is included.</summary>
        public readonly bool IncludesInternals;

        /// <summary>Initializes the attribute.</summary>
        /// <param name="value">Indicates whether metadata for internal members is included.</param>
        public NullablePublicOnlyAttribute(bool value)
        {
            IncludesInternals = value;
        }
    }
}
