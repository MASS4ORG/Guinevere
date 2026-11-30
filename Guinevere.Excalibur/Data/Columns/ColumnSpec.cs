namespace Guinevere;

/// <summary>What column geometry needs to know about one column: how its width is decided, its limits and its pin.</summary>
/// <param name="Length">How the width is decided.</param>
/// <param name="MinWidth">The narrowest the column may be.</param>
/// <param name="MaxWidth">The widest the column may be; a value below the minimum means the minimum.</param>
/// <param name="Pin">Which edge the column is pinned to, if any.</param>
readonly record struct ColumnSpec(TableLength Length, float MinWidth, float MaxWidth, TablePin Pin);
