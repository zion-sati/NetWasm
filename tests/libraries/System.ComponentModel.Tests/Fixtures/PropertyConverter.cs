// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// PropertyDescriptor.Converter and ConverterFromRegisteredType of a descriptor a library writes itself, as System.Data's
// schema writer reads them. On desktop .NET 11 it builds with DESKTOP_ORACLE defined.
#nullable disable
#pragma warning disable
using System;
using System.ComponentModel;
using System.Globalization;
namespace PropertyConverterFixture;

public sealed class Property : PropertyDescriptor
{
    private readonly Type _type;
    public Property(string name, Type type, Attribute[] attributes) : base(name, attributes) { _type = type; }
    public override Type ComponentType => typeof(object);
    public override Type PropertyType => _type;
    public override bool IsReadOnly => false;
    public override bool CanResetValue(object component) => false;
    public override object GetValue(object component) => null;
    public override void ResetValue(object component) { }
    public override void SetValue(object component, object value) { }
    public override bool ShouldSerializeValue(object component) => false;
}
public sealed class Doubling : TypeConverter
{
    public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType) =>
        destinationType == typeof(string) ? ((int)value * 2).ToString(CultureInfo.InvariantCulture) : base.ConvertTo(context, culture, value, destinationType);
}
public static class EntryPoint
{
    public static int Run(int input)
    {
        var count = new Property("Count", typeof(int), null);
        var converter = count.Converter;
        if (converter is not Int32Converter || !ReferenceEquals(converter, count.Converter)) return 1;
        if (converter.ConvertToString(null, CultureInfo.InvariantCulture, 10) != "10") return 2;
        var day = new Property("Day", typeof(DayOfWeek), new Attribute[] { new DescriptionAttribute("weekday") });
        if (day.Converter is not EnumConverter || day.Converter.ConvertToString(DayOfWeek.Monday) != "Monday") return 3;
        if (new Property("Key", typeof(Guid), null).Converter is not GuidConverter) return 4;
        if (new Property("Text", typeof(string), null).Converter is not StringConverter) return 5;
        // Converter and ConverterFromRegisteredType share one cached converter.
        var registered = new Property("Count", typeof(int), null);
        if (registered.ConverterFromRegisteredType is not Int32Converter || !ReferenceEquals(registered.ConverterFromRegisteredType, registered.Converter)) return 6;
        // An empty name in [TypeConverter] is no converter, so the property type's is used.
        if (new Property("Plain", typeof(int), new Attribute[] { new TypeConverterAttribute() }).Converter is not Int32Converter) return 7;
        var named = new Property("Named", typeof(int), new Attribute[] { new TypeConverterAttribute(typeof(Doubling)) });
#if DESKTOP_ORACLE
        if (named.Converter is not Doubling || named.Converter.ConvertToString(21) != "42") return 8;
#else
        // Creating the converter a [TypeConverter] names needs its type by name, which NetWasm does not keep.
        try { _ = named.Converter; return 8; } catch (PlatformNotSupportedException) { }
#endif
        return input + 1;
    }
}
