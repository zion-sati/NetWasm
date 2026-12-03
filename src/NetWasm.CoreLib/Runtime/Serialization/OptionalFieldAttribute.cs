// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// Copied from dotnet/runtime deae2e32bf0e018e09d64597b7c59b62b73bb3ce src/libraries/System.Private.CoreLib/src/System/Runtime/Serialization/OptionalFieldAttribute.cs

namespace System.Runtime.Serialization
{
    [AttributeUsage(AttributeTargets.Field, Inherited = false)]
    public sealed class OptionalFieldAttribute : Attribute
    {
        private int _versionAdded = 1;

        public int VersionAdded
        {
            get => _versionAdded;
            set
            {
                if (value < 1)
                {
                    throw new ArgumentException(SR.Serialization_OptionalFieldVersionValue);
                }
                _versionAdded = value;
            }
        }
    }
}
