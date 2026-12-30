using System.Linq;
using Microsoft.CodeAnalysis;

namespace Testably.Guardrails.Reliability;

internal static class CultureDependency
{
	/// <summary>
	///     Whether the text of a value depends on the current culture. Unknown types count as independent.
	/// </summary>
	/// <param name="type">The type of the value.</param>
	/// <param name="ignoresSign">Whether the sign of a negative integer does not matter.</param>
	/// <param name="format">The format of the value.</param>
	public static bool Exists(ITypeSymbol type, bool ignoresSign, string? format)
	{
		if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T, } nullable)
		{
			type = nullable.TypeArguments[0];
		}

		switch (type.SpecialType)
		{
			case SpecialType.System_Single:
			case SpecialType.System_Double:
			case SpecialType.System_Decimal:
				return true;
			case SpecialType.System_DateTime:
				return !IsInvariantDateFormat(format);
			case SpecialType.System_SByte:
			case SpecialType.System_Int16:
			case SpecialType.System_Int32:
			case SpecialType.System_Int64:
			case SpecialType.System_IntPtr:
				return DependsOnCultureAsInteger(ignoresSign, format);
			case SpecialType.System_Byte:
			case SpecialType.System_UInt16:
			case SpecialType.System_UInt32:
			case SpecialType.System_UInt64:
			case SpecialType.System_UIntPtr:
				return !IsInvariantFormatOfPositiveInteger(format);
			default:
				return type.TypeKind is TypeKind.Struct && DependsOnCulture(type, ignoresSign, format);
		}
	}

	private static bool DependsOnCulture(ITypeSymbol type, bool ignoresSign, string? format)
		=> type.ToDisplayString() switch
		{
			"System.Half" => true,
			"System.DateTimeOffset" or "System.DateOnly" or "System.TimeOnly" => !IsInvariantDateFormat(format),
			"System.TimeSpan" => format is "g" or "G",
			"System.Int128" or "System.Numerics.BigInteger" => DependsOnCultureAsInteger(ignoresSign, format),
			"System.UInt128" => !IsInvariantFormatOfPositiveInteger(format),
			_ => false,
		};

	/// <remarks>
	///     The culture decides about the sign of a negative number.
	/// </remarks>
	private static bool DependsOnCultureAsInteger(bool ignoresSign, string? format)
		=> ignoresSign
			? !IsInvariantFormatOfPositiveInteger(format)
			: !IsBitFormat(format);

	private static bool IsInvariantDateFormat(string? format)
		=> format is "o" or "O" or "r" or "R" or "s" or "u";

	private static bool IsInvariantFormatOfPositiveInteger(string? format)
		=> string.IsNullOrEmpty(format) || IsBitFormat(format) ||
		   (format![0] is 'D' or 'd' or 'G' or 'g' && HasOnlyDigitsAfterFirst(format)) ||
		   format.All(character => character is '0' or '#');

	/// <summary>
	///     The hexadecimal and binary formats write a negative number without a sign.
	/// </summary>
	private static bool IsBitFormat(string? format)
		=> format is { Length: > 0, } && format[0] is 'X' or 'x' or 'B' or 'b' && HasOnlyDigitsAfterFirst(format);

	private static bool HasOnlyDigitsAfterFirst(string format)
		=> format.Skip(1).All(char.IsDigit);
}
