public static class ObisValidator
{
    private static readonly Dictionary<string, string> ObisOperationMap = new()
    {
        { "1.2.1.2.1", "get" },
        { "2.11.11", "post" },
        { "3.1.2.1", "ping" }
    };
    
    public static (bool IsValid, string Error) Validate(string obis, string operation)
    {
        if (string.IsNullOrWhiteSpace(obis))
            return (false, "ObisCode is required.");

        if (!ObisOperationMap.ContainsKey(obis))
            return (false, $"ObisCode '{obis}' is not recognized.");

        if (!string.Equals(ObisOperationMap[obis], operation, StringComparison.OrdinalIgnoreCase))
            return (false, $"Operation '{operation}' is not allowed for ObisCode '{obis}' (expected: '{ObisOperationMap[obis]}').");

        return (true, null);
    }
}
