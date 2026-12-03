// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.ComponentModel.Design;
using System.Reflection;

namespace System.ComponentModel
{
    // AttributeCollection.GetDefaultAttribute finds an attribute type's default by reflection: the value of its public
    // static Default field, or else an instance from its public parameterless constructor when IsDefaultAttribute
    // says the instance is the default, or else none. NetWasm reads no fields and runs no constructors by reflection,
    // so this gives the same answer for the attribute types of the core library, System.ObjectModel and
    // System.ComponentModel's Primitives and TypeConverter, and throws for any other type, whose members it cannot see.
    internal static class FrameworkAttributeDefaults
    {
        internal static Attribute? Find(Type attributeType)
        {
            // Primitives' Default fields.
            if (attributeType == typeof(BrowsableAttribute)) return BrowsableAttribute.Default;
            if (attributeType == typeof(DescriptionAttribute)) return DescriptionAttribute.Default;
            if (attributeType == typeof(DesignerCategoryAttribute)) return DesignerCategoryAttribute.Default;
            if (attributeType == typeof(DesignerSerializationVisibilityAttribute)) return DesignerSerializationVisibilityAttribute.Default;
            if (attributeType == typeof(DesignOnlyAttribute)) return DesignOnlyAttribute.Default;
            if (attributeType == typeof(DisplayNameAttribute)) return DisplayNameAttribute.Default;
            if (attributeType == typeof(ImmutableObjectAttribute)) return ImmutableObjectAttribute.Default;
            if (attributeType == typeof(LocalizableAttribute)) return LocalizableAttribute.Default;
            if (attributeType == typeof(MergablePropertyAttribute)) return MergablePropertyAttribute.Default;
            if (attributeType == typeof(NotifyParentPropertyAttribute)) return NotifyParentPropertyAttribute.Default;
            if (attributeType == typeof(ParenthesizePropertyNameAttribute)) return ParenthesizePropertyNameAttribute.Default;
            if (attributeType == typeof(ReadOnlyAttribute)) return ReadOnlyAttribute.Default;
            if (attributeType == typeof(RefreshPropertiesAttribute)) return RefreshPropertiesAttribute.Default;
            // System.ObjectModel's.
            if (attributeType == typeof(TypeConverterAttribute)) return TypeConverterAttribute.Default;
            // TypeConverter's.
            if (attributeType == typeof(BindableAttribute)) return BindableAttribute.Default;
            if (attributeType == typeof(ComplexBindingPropertiesAttribute)) return ComplexBindingPropertiesAttribute.Default;
            if (attributeType == typeof(DataObjectAttribute)) return DataObjectAttribute.Default;
            if (attributeType == typeof(DefaultBindingPropertyAttribute)) return DefaultBindingPropertyAttribute.Default;
            if (attributeType == typeof(DefaultEventAttribute)) return DefaultEventAttribute.Default;
            if (attributeType == typeof(DefaultPropertyAttribute)) return DefaultPropertyAttribute.Default;
            if (attributeType == typeof(DesignTimeVisibleAttribute)) return DesignTimeVisibleAttribute.Default;
            if (attributeType == typeof(HelpKeywordAttribute)) return HelpKeywordAttribute.Default;
            if (attributeType == typeof(InheritanceAttribute)) return InheritanceAttribute.Default;
            if (attributeType == typeof(LicenseProviderAttribute)) return LicenseProviderAttribute.Default;
            if (attributeType == typeof(ListBindableAttribute)) return ListBindableAttribute.Default;
            if (attributeType == typeof(LookupBindingPropertiesAttribute)) return LookupBindingPropertiesAttribute.Default;
            if (attributeType == typeof(PasswordPropertyTextAttribute)) return PasswordPropertyTextAttribute.Default;
#pragma warning disable CS0618 // RecommendedAsConfigurableAttribute is obsolete, and still has a default.
            if (attributeType == typeof(RecommendedAsConfigurableAttribute)) return RecommendedAsConfigurableAttribute.Default;
#pragma warning restore CS0618
            if (attributeType == typeof(RunInstallerAttribute)) return RunInstallerAttribute.Default;
            if (attributeType == typeof(ToolboxItemAttribute)) return ToolboxItemAttribute.Default;
            // The types with no Default field whose parameterless constructor makes their default. EditorAttribute's and
            // PropertyTabAttribute's do not (IsDefaultAttribute is false), so they have none, as the types below do.
            if (attributeType == typeof(CategoryAttribute)) return Constructed(new CategoryAttribute());
            if (attributeType == typeof(ExtenderProvidedPropertyAttribute)) return Constructed(new ExtenderProvidedPropertyAttribute());

            // No other attribute type of these assemblies has a Default field or a parameterless constructor that makes
            // its default.
            Assembly assembly = attributeType.Assembly;
            if (assembly == typeof(object).Assembly || assembly == typeof(TypeConverterAttribute).Assembly ||
                assembly == typeof(BrowsableAttribute).Assembly || assembly == typeof(AttributeCollection).Assembly)
            {
                return null;
            }

            throw new PlatformNotSupportedException(SR.PlatformNotSupported_DefaultAttribute);
        }

        private static Attribute? Constructed(Attribute attribute) => attribute.IsDefaultAttribute() ? attribute : null;
    }
}
