// Copyright (c) hippieZhou. All rights reserved.

using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace Lumio.WinUI.Helpers;

public partial class EnumToIntConverter : IValueConverter
{
    public EnumToIntConverter()
    {
    }

    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is Enum)
        {
            return System.Convert.ToInt32(value);
        }

        if (value is int intVal)
        {
            return intVal;
        }

        return 0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        var enumType = targetType.IsEnum ? targetType : typeof(ElementTheme);

        if (value is int intValue)
        {
            if (intValue >= 0 && Enum.IsDefined(enumType, intValue))
            {
                return Enum.ToObject(enumType, intValue);
            }
        }
        else if (value is string strValue && !string.IsNullOrWhiteSpace(strValue))
        {
            if (Enum.TryParse(enumType, strValue, ignoreCase: true, out var parsed))
            {
                return parsed;
            }
        }
        else if (parameter is string enumString && !string.IsNullOrWhiteSpace(enumString))
        {
            if (Enum.TryParse(enumType, enumString, ignoreCase: true, out var parsed))
            {
                return parsed;
            }
        }

        return Enum.ToObject(enumType, 0);
    }
}
